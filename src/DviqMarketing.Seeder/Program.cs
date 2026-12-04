using System.Globalization;
using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using DviqMarketing.Seeder;
using Npgsql;

// DVIQ sample data seeder
//   dotnet run --project src/DviqMarketing.Seeder                 create DB + tables, insert 15 cars, generate AI photos
//   dotnet run --project src/DviqMarketing.Seeder -- --placeholders   use labelled sample cards instead of the image model
//   options: --reset (wipe tables first), --skip-images, --regenerate (replace existing photos), --stock DV-1001 (one car)

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var options = SeederOptions.Parse(args);
if (options.ShowHelp)
{
    Console.WriteLine("""
        DVIQ Seeder
          --placeholders   draw labelled sample images with FFmpeg instead of calling the image model
          --skip-images    only create the database, tables and vehicle rows
          --regenerate     replace photos that already exist
          --reset          delete all rows before seeding
          --stock <id>     only generate photos for one stock number (repeatable)
        """);
    return 0;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
CancellationToken ct = cts.Token;

try
{
    AppSettings settings = AppSettings.Load();
    Ffmpeg.Configure(settings.Video.FfmpegPath);
    string connectionString = VehicleRepository.WithDefaultDatabase(settings.PostgresConnectionString);
    string database = new NpgsqlConnectionStringBuilder(connectionString).Database!;

    Console.WriteLine($"PostgreSQL: {new NpgsqlConnectionStringBuilder(connectionString) { Password = null }.Host}, database '{database}'");
    bool created = await VehicleRepository.EnsureDatabaseExistsAsync(connectionString, ct);
    Console.WriteLine(created ? $"  created database {database}" : $"  database {database} already exists");

    await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
    var repo = new VehicleRepository(dataSource);

    string schema = await File.ReadAllTextAsync(RepoPaths.Resolve("db/schema.sql"), ct);
    await repo.ApplySchemaAsync(schema, ct);
    Console.WriteLine("  schema applied (vehicles, vehicle_images)");

    if (options.Reset)
    {
        await repo.ResetAsync(ct);
        Console.WriteLine("  existing rows deleted");
    }

    foreach (Vehicle v in SampleInventory.Vehicles)
    {
        await repo.UpsertVehicleAsync(v, ct);
    }
    Console.WriteLine($"  {SampleInventory.Vehicles.Count} vehicles upserted");
    Console.WriteLine();

    foreach (Vehicle v in SampleInventory.Vehicles)
    {
        Console.WriteLine($"  {v.StockNumber}  {v.Vin}  {v.Title,-32} {v.ExteriorColor,-24} {v.PriceText,10}");
    }
    Console.WriteLine();

    if (options.SkipImages) return 0;

    // Work out which photos are missing.
    var jobs = new List<(Vehicle Vehicle, ShotTypes.Shot Shot)>();
    foreach (Vehicle v in SampleInventory.Vehicles)
    {
        if (options.Stocks.Count > 0 && !options.Stocks.Contains(v.StockNumber)) continue;
        HashSet<string> existing = options.Regenerate
            ? []
            : (await repo.GetImagesAsync(v.StockNumber, includeData: false, ct)).Select(i => i.ShotType).ToHashSet();
        jobs.AddRange(ShotTypes.All.Where(s => !existing.Contains(s.Key)).Select(s => (v, s)));
    }

    if (jobs.Count == 0)
    {
        Console.WriteLine("All photos already exist. Use --regenerate to replace them.");
        return 0;
    }

    string workDir = Path.Combine(Path.GetTempPath(), "dviq-seeder", Guid.NewGuid().ToString("N"));
    ICarPhotoGenerator generator = options.Placeholders
        ? new PlaceholderPhotoGenerator(workDir)
        : new FoundryPhotoGenerator(settings);
    int parallelism = options.Placeholders ? 4 : Math.Clamp(settings.Models.Image.Parallelism, 1, 8);

    Console.WriteLine($"Generating {jobs.Count} photos with {(options.Placeholders ? "FFmpeg placeholders" : $"image model '{settings.Models.Image.Deployment}'")} ({parallelism} at a time)...");
    int done = 0, failed = 0;

    await Parallel.ForEachAsync(jobs, new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = ct },
        async (job, token) =>
        {
            try
            {
                GeneratedPhoto photo = await generator.GenerateAsync(job.Vehicle, job.Shot, token);
                await repo.SaveImageAsync(new VehicleImage
                {
                    StockNumber = job.Vehicle.StockNumber,
                    ShotType = job.Shot.Key,
                    SortOrder = job.Shot.Order,
                    MimeType = photo.MimeType,
                    Width = photo.Width,
                    Height = photo.Height,
                    Data = photo.Data,
                    Source = photo.Source,
                    Prompt = photo.Prompt,
                }, token);
                int n = Interlocked.Increment(ref done);
                Console.WriteLine($"  [{n}/{jobs.Count}] {job.Vehicle.StockNumber} {job.Shot.Key,-9} {photo.Data.Length / 1024,6:N0} KB");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Interlocked.Increment(ref failed);
                Console.Error.WriteLine($"  FAILED {job.Vehicle.StockNumber} {job.Shot.Key}: {ex.Message}");
            }
        });

    try { Directory.Delete(workDir, recursive: true); } catch (IOException) { }

    Console.WriteLine();
    Console.WriteLine(failed == 0
        ? $"Done. {done} photos stored in vehicle_images.image_data."
        : $"Finished with {failed} failures ({done} stored). Run the seeder again to retry the missing photos.");
    return failed == 0 ? 0 : 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled.");
    return 2;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ERROR: {ex.Message}");
    return 1;
}

internal sealed record SeederOptions(bool Placeholders, bool SkipImages, bool Regenerate, bool Reset, bool ShowHelp, HashSet<string> Stocks)
{
    public static SeederOptions Parse(string[] args)
    {
        var stocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool placeholders = false, skip = false, regen = false, reset = false, help = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--placeholders": placeholders = true; break;
                case "--skip-images": skip = true; break;
                case "--regenerate": regen = true; break;
                case "--reset": reset = true; break;
                case "--stock" when i + 1 < args.Length: stocks.Add(args[++i].ToUpperInvariant()); break;
                case "-h" or "--help" or "/?": help = true; break;
                default: throw new ArgumentException($"Unknown option '{args[i]}'. Use --help.");
            }
        }
        return new SeederOptions(placeholders, skip, regen, reset, help, stocks);
    }
}
