using System.Text.RegularExpressions;
using Npgsql;

namespace DviqMarketing.Core.Data;

/// <summary>Plain Npgsql data access for the vehicles and vehicle_images tables.</summary>
public sealed partial class VehicleRepository(NpgsqlDataSource dataSource)
{
    private const string VehicleColumns =
        "stock_number, vin, model_year, make, model, trim_level, body_style, exterior_color, interior_color, " +
        "mileage, price, drivetrain, engine, transmission, fuel_type, features, condition, status";

    /// <summary>Creates the target database if it does not exist (connects to the 'postgres' maintenance database).</summary>
    public static async Task<bool> EnsureDatabaseExistsAsync(string connectionString, CancellationToken ct = default)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        string database = string.IsNullOrWhiteSpace(builder.Database) ? "dviq_marketing" : builder.Database;
        if (!SafeIdentifier().IsMatch(database))
        {
            throw new InvalidOperationException($"Database name '{database}' must be lowercase letters, digits and underscores.");
        }

        builder.Database = "postgres";
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(ct);

        await using (var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection))
        {
            exists.Parameters.AddWithValue("name", database);
            if (await exists.ExecuteScalarAsync(ct) is not null) return false;
        }

        // Identifiers cannot be parameterized; the name is validated above.
        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\" ENCODING 'UTF8'", connection);
        await create.ExecuteNonQueryAsync(ct);
        return true;
    }

    public static string WithDefaultDatabase(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.Database)) builder.Database = "dviq_marketing";
        return builder.ConnectionString;
    }

    public async Task ApplySchemaAsync(string sql, CancellationToken ct = default)
    {
        await using NpgsqlCommand command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task ResetAsync(CancellationToken ct = default)
    {
        await using NpgsqlCommand command = dataSource.CreateCommand("TRUNCATE vehicle_images, vehicles RESTART IDENTITY");
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task UpsertVehicleAsync(Vehicle v, CancellationToken ct = default)
    {
        const string sql = $"""
            INSERT INTO vehicles ({VehicleColumns})
            VALUES (@stock, @vin, @year, @make, @model, @trim, @body, @ext, @int, @miles, @price, @drive, @engine, @trans, @fuel, @features, @condition, @status)
            ON CONFLICT (stock_number) DO UPDATE SET
                vin = EXCLUDED.vin, model_year = EXCLUDED.model_year, make = EXCLUDED.make, model = EXCLUDED.model,
                trim_level = EXCLUDED.trim_level, body_style = EXCLUDED.body_style, exterior_color = EXCLUDED.exterior_color,
                interior_color = EXCLUDED.interior_color, mileage = EXCLUDED.mileage, price = EXCLUDED.price,
                drivetrain = EXCLUDED.drivetrain, engine = EXCLUDED.engine, transmission = EXCLUDED.transmission,
                fuel_type = EXCLUDED.fuel_type, features = EXCLUDED.features, condition = EXCLUDED.condition,
                status = EXCLUDED.status
            """;

        await using NpgsqlCommand cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("stock", v.StockNumber);
        cmd.Parameters.AddWithValue("vin", v.Vin);
        cmd.Parameters.AddWithValue("year", v.ModelYear);
        cmd.Parameters.AddWithValue("make", v.Make);
        cmd.Parameters.AddWithValue("model", v.Model);
        cmd.Parameters.AddWithValue("trim", (object?)v.Trim ?? DBNull.Value);
        cmd.Parameters.AddWithValue("body", (object?)v.BodyStyle ?? DBNull.Value);
        cmd.Parameters.AddWithValue("ext", v.ExteriorColor);
        cmd.Parameters.AddWithValue("int", (object?)v.InteriorColor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("miles", v.Mileage);
        cmd.Parameters.AddWithValue("price", v.Price);
        cmd.Parameters.AddWithValue("drive", (object?)v.Drivetrain ?? DBNull.Value);
        cmd.Parameters.AddWithValue("engine", (object?)v.Engine ?? DBNull.Value);
        cmd.Parameters.AddWithValue("trans", (object?)v.Transmission ?? DBNull.Value);
        cmd.Parameters.AddWithValue("fuel", (object?)v.FuelType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("features", v.Features);
        cmd.Parameters.AddWithValue("condition", v.Condition);
        cmd.Parameters.AddWithValue("status", v.Status);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<Vehicle>> ListVehiclesAsync(CancellationToken ct = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"SELECT {VehicleColumns} FROM vehicles ORDER BY stock_number");
        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<Vehicle>();
        while (await reader.ReadAsync(ct)) list.Add(ReadVehicle(reader));
        return list;
    }

    public async Task<Vehicle?> GetVehicleAsync(string stockNumber, CancellationToken ct = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"SELECT {VehicleColumns} FROM vehicles WHERE stock_number = @stock");
        cmd.Parameters.AddWithValue("stock", stockNumber.Trim().ToUpperInvariant());
        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadVehicle(reader) : null;
    }

    public async Task<IReadOnlyList<VehicleImage>> GetImagesAsync(string stockNumber, bool includeData, CancellationToken ct = default)
    {
        string dataColumn = includeData ? "image_data" : "NULL::bytea";
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"""
            SELECT image_id, stock_number, shot_type, sort_order, mime_type, width, height, {dataColumn}, source, prompt
            FROM vehicle_images WHERE stock_number = @stock ORDER BY sort_order, image_id
            """);
        cmd.Parameters.AddWithValue("stock", stockNumber.Trim().ToUpperInvariant());
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct);
        var list = new List<VehicleImage>();
        while (await r.ReadAsync(ct))
        {
            list.Add(new VehicleImage
            {
                ImageId = r.GetInt64(0),
                StockNumber = r.GetString(1),
                ShotType = r.GetString(2),
                SortOrder = r.GetInt32(3),
                MimeType = r.GetString(4),
                Width = r.IsDBNull(5) ? null : r.GetInt32(5),
                Height = r.IsDBNull(6) ? null : r.GetInt32(6),
                Data = r.IsDBNull(7) ? null : r.GetFieldValue<byte[]>(7),
                Source = r.GetString(8),
                Prompt = r.IsDBNull(9) ? null : r.GetString(9),
            });
        }
        return list;
    }

    public async Task<Dictionary<string, int>> CountImagesAsync(CancellationToken ct = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand(
            "SELECT stock_number, count(*)::int FROM vehicle_images GROUP BY stock_number");
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (await r.ReadAsync(ct)) counts[r.GetString(0)] = r.GetInt32(1);
        return counts;
    }

    public async Task SaveImageAsync(VehicleImage image, CancellationToken ct = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand("""
            INSERT INTO vehicle_images (stock_number, shot_type, sort_order, mime_type, width, height, image_data, source, prompt)
            VALUES (@stock, @shot, @order, @mime, @w, @h, @data, @source, @prompt)
            ON CONFLICT (stock_number, shot_type) DO UPDATE SET
                sort_order = EXCLUDED.sort_order, mime_type = EXCLUDED.mime_type, width = EXCLUDED.width,
                height = EXCLUDED.height, image_data = EXCLUDED.image_data, source = EXCLUDED.source,
                prompt = EXCLUDED.prompt, created_at = now()
            """);
        cmd.Parameters.AddWithValue("stock", image.StockNumber);
        cmd.Parameters.AddWithValue("shot", image.ShotType);
        cmd.Parameters.AddWithValue("order", image.SortOrder);
        cmd.Parameters.AddWithValue("mime", image.MimeType);
        cmd.Parameters.AddWithValue("w", (object?)image.Width ?? DBNull.Value);
        cmd.Parameters.AddWithValue("h", (object?)image.Height ?? DBNull.Value);
        cmd.Parameters.AddWithValue("data", image.Data ?? throw new ArgumentException("Image data is required."));
        cmd.Parameters.AddWithValue("source", image.Source);
        cmd.Parameters.AddWithValue("prompt", (object?)image.Prompt ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static Vehicle ReadVehicle(NpgsqlDataReader r) => new()
    {
        StockNumber = r.GetString(0),
        Vin = r.GetString(1),
        ModelYear = r.GetInt32(2),
        Make = r.GetString(3),
        Model = r.GetString(4),
        Trim = r.IsDBNull(5) ? null : r.GetString(5),
        BodyStyle = r.IsDBNull(6) ? null : r.GetString(6),
        ExteriorColor = r.GetString(7),
        InteriorColor = r.IsDBNull(8) ? null : r.GetString(8),
        Mileage = r.GetInt32(9),
        Price = r.GetDecimal(10),
        Drivetrain = r.IsDBNull(11) ? null : r.GetString(11),
        Engine = r.IsDBNull(12) ? null : r.GetString(12),
        Transmission = r.IsDBNull(13) ? null : r.GetString(13),
        FuelType = r.IsDBNull(14) ? null : r.GetString(14),
        Features = r.GetFieldValue<string[]>(15),
        Condition = r.GetString(16),
        Status = r.GetString(17),
    };

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex SafeIdentifier();
}
