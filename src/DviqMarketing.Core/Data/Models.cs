using System.Globalization;

namespace DviqMarketing.Core.Data;

public sealed record Vehicle
{
    public required string StockNumber { get; init; }
    public required string Vin { get; init; }
    public required int ModelYear { get; init; }
    public required string Make { get; init; }
    public required string Model { get; init; }
    public string? Trim { get; init; }
    public string? BodyStyle { get; init; }
    public required string ExteriorColor { get; init; }
    public string? InteriorColor { get; init; }
    public int Mileage { get; init; }
    public required decimal Price { get; init; }
    public string? Drivetrain { get; init; }
    public string? Engine { get; init; }
    public string? Transmission { get; init; }
    public string? FuelType { get; init; }
    public string[] Features { get; init; } = [];
    public string Condition { get; init; } = "Used";
    public string Status { get; init; } = "Available";

    public string Title => $"{ModelYear} {Make} {Model}";
    public string PriceText => Price.ToString("C0", CultureInfo.GetCultureInfo("en-US"));
    public string MileageText => Mileage.ToString("N0", CultureInfo.GetCultureInfo("en-US")) + " miles";
}

public sealed record VehicleImage
{
    public long ImageId { get; init; }
    public required string StockNumber { get; init; }
    public required string ShotType { get; init; }
    public int SortOrder { get; init; }
    public required string MimeType { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public byte[]? Data { get; init; }
    public string Source { get; init; } = "ai";
    public string? Prompt { get; init; }

    public string FileExtension => MimeType switch
    {
        "image/png" => ".png",
        "image/webp" => ".webp",
        _ => ".jpg",
    };
}

/// <summary>The four photos the seeder creates for every car.</summary>
public static class ShotTypes
{
    public sealed record Shot(string Key, string Label, int Order);

    public static readonly IReadOnlyList<Shot> All =
    [
        new("front_3q", "Front 3/4", 1),
        new("side", "Side profile", 2),
        new("rear_3q", "Rear 3/4", 3),
        new("interior", "Interior", 4),
    ];
}
