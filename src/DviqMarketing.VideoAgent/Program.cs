using System.Globalization;
using DviqMarketing.Core.Ai;
using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using DviqMarketing.VideoAgent;
using Microsoft.Extensions.AI;
using Npgsql;

// DVIQ video agent (Microsoft Agent Framework)
//   dotnet run --project src/DviqMarketing.VideoAgent -- DV-1001            one car
//   dotnet run --project src/DviqMarketing.VideoAgent -- DV-1001 DV-1004    several cars
//   dotnet run --project src/DviqMarketing.VideoAgent -- --all              every car in inventory
//   dotnet run --project src/DviqMarketing.VideoAgent -- --list             show inventory and photo counts
//   dotnet run --project src/DviqMarketing.VideoAgent -- --self-test        render a test video (FFmpeg only)
//   model overrides for comparing models: --provider OpenAI|Anthropic --model <deployment>   --no-vision

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
CancellationToken ct = cts.Token;

try
{
    var cli = AgentCli.Parse(args);
    if (cli.ShowHelp || (!cli.List && !cli.All && !cli.SelfTest && cli.Stocks.Count == 0))
    {
        Console.WriteLine("""
            DVIQ Video Agent
              <stock> [<stock>...]     create a video for each stock number (e.g. DV-1001)
              --all                    create a video for every vehicle
              --list                   list inventory and photo counts
              --self-test              render a test video from placeholder images (no database or models needed)
              --provider <name>        override Models:Chat:Provider (OpenAI or Anthropic)
              --model <deployment>     override Models:Chat:Deployment
              --no-vision              do not send photo previews to the model
            """);
        return 0;
    }

    AppSettings settings = AppSettings.Load();
    if (cli.Provider is not null) settings.Models.Chat.Provider = cli.Provider;
    if (cli.Model is not null) settings.Models.Chat.Deployment = cli.Model;
    if (cli.NoVision) settings.Video.SendImagesToModel = false;
    Ffmpeg.Configure(settings.Video.FfmpegPath);

    if (cli.SelfTest)
    {
        await RenderSelfTest.RunAsync(settings, ct);
        return 0;
    }

    string connectionString = VehicleRepository.WithDefaultDatabase(settings.PostgresConnectionString);
    await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
    var repo = new VehicleRepository(dataSource);

    if (cli.List)
    {
        Dictionary<string, int> counts = await repo.CountImagesAsync(ct);
        foreach (Vehicle v in await repo.ListVehiclesAsync(ct))
        {
            Console.WriteLine($"{v.StockNumber}  {v.Title,-32} {v.Trim,-24} {v.PriceText,10}  photos: {counts.GetValueOrDefault(v.StockNumber)}");
        }
        return 0;
    }

    List<string> stocks = cli.All
        ? (await repo.ListVehiclesAsync(ct)).Select(v => v.StockNumber).ToList()
        : cli.Stocks;

    using IChatClient chatClient = FoundryClients.CreateChatClient(settings);
    var speech = new SpeechService(settings);
    var job = new MarketingVideoJob(settings, repo, chatClient, speech);

    Console.WriteLine($"Model: {settings.Models.Chat.Provider} / {settings.Models.Chat.Deployment}" +
                      $"   speech: {settings.Models.Speech.Deployment ?? "(none)"}   vision: {settings.Video.SendImagesToModel}");

    int failures = 0;
    foreach (string stock in stocks)
    {
        Console.WriteLine();
        Console.WriteLine($"=== {stock} ===");
        try
        {
            VideoResult? result = await job.RunAsync(stock, ct);
            if (result is null) failures++;
            else Console.WriteLine($"  video:   {result.VideoPath} ({result.DurationSeconds:0.0}s)\n  caption: {result.CaptionPath}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            failures++;
            Console.Error.WriteLine($"  FAILED {stock}: {ex.Message}");
        }
    }

    return failures == 0 ? 0 : 1;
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

internal sealed class AgentCli
{
    public List<string> Stocks { get; } = [];
    public bool All { get; private set; }
    public bool List { get; private set; }
    public bool SelfTest { get; private set; }
    public bool NoVision { get; private set; }
    public bool ShowHelp { get; private set; }
    public string? Provider { get; private set; }
    public string? Model { get; private set; }

    public static AgentCli Parse(string[] args)
    {
        var cli = new AgentCli();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            switch (a.ToLowerInvariant())
            {
                case "--all": cli.All = true; break;
                case "--list": cli.List = true; break;
                case "--self-test": cli.SelfTest = true; break;
                case "--no-vision": cli.NoVision = true; break;
                case "--provider" when i + 1 < args.Length: cli.Provider = args[++i]; break;
                case "--model" when i + 1 < args.Length: cli.Model = args[++i]; break;
                case "-h" or "--help" or "/?": cli.ShowHelp = true; break;
                default:
                    if (a.StartsWith('-')) throw new ArgumentException($"Unknown option '{a}'. Use --help.");
                    cli.Stocks.Add(a.ToUpperInvariant());
                    break;
            }
        }
        return cli;
    }
}
