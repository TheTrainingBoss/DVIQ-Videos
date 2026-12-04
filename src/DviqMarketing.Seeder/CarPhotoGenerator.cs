using DviqMarketing.Core.Ai;
using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using OpenAI.Images;

namespace DviqMarketing.Seeder;

public sealed record GeneratedPhoto(byte[] Data, string MimeType, int Width, int Height, string Source, string? Prompt);

public interface ICarPhotoGenerator
{
    Task<GeneratedPhoto> GenerateAsync(Vehicle vehicle, ShotTypes.Shot shot, CancellationToken ct);
}

/// <summary>Photo-realistic car photos from the image model deployed in your Foundry project (e.g. gpt-image-1).</summary>
public sealed class FoundryPhotoGenerator : ICarPhotoGenerator
{
    private readonly ImageClient _client;
    private readonly GeneratedImageQuality _quality;

    public FoundryPhotoGenerator(AppSettings settings)
    {
        string deployment = settings.Models.Image.Deployment
            ?? throw new InvalidOperationException(
                "Models:Image:Deployment is not set. Add it with dotnet user-secrets, or run the seeder with --placeholders.");
        _client = FoundryClients.CreateOpenAIClient(settings.Foundry).GetImageClient(deployment);
        _quality = settings.Models.Image.Quality.Trim().ToLowerInvariant() switch
        {
            "low" => GeneratedImageQuality.LowQuality,
            "high" => GeneratedImageQuality.HighQuality,
            _ => GeneratedImageQuality.MediumQuality,
        };
    }

    public async Task<GeneratedPhoto> GenerateAsync(Vehicle vehicle, ShotTypes.Shot shot, CancellationToken ct)
    {
        string prompt = BuildPrompt(vehicle, shot.Key);
        var options = new ImageGenerationOptions
        {
            Size = GeneratedImageSize.W1024xH1536, // portrait: crops cleanly to 9:16 video
            Quality = _quality,
            OutputFileFormat = GeneratedImageFileFormat.Jpeg,
        };

        GeneratedImage image = await _client.GenerateImageAsync(prompt, options, ct);
        byte[] bytes = image.ImageBytes?.ToArray()
            ?? throw new InvalidOperationException("The image model returned no image bytes.");
        return new GeneratedPhoto(bytes, DetectMime(bytes), 1024, 1536, "ai", prompt);
    }

    public static string BuildPrompt(Vehicle v, string shotKey)
    {
        string car = $"{v.ModelYear} {v.Make} {v.Model} {v.Trim}".Trim();
        string common =
            "Professional automotive dealership photography, photo-realistic, natural lighting, sharp focus, high detail. " +
            "Vertical portrait composition. No people, no text, no watermarks, no dealer logos, blank license plate.";

        return shotKey switch
        {
            "front_3q" =>
                $"Front three-quarter view of a {car} in {v.ExteriorColor} paint, parked on a clean modern dealership lot at golden hour, " +
                $"the whole vehicle visible in the center of the frame with space above and below. {common}",
            "side" =>
                $"Clean side profile view of a {car} in {v.ExteriorColor} paint, parked in front of a modern glass dealership showroom, " +
                $"the whole vehicle visible in the center of the frame. {common}",
            "rear_3q" =>
                $"Rear three-quarter view of a {car} in {v.ExteriorColor} paint on a dealership lot under a soft evening sky, " +
                $"taillights glowing, the whole vehicle visible in the center of the frame. {common}",
            "interior" =>
                $"Interior photo of a {car}, shot from the open driver door, showing the dashboard, steering wheel, center screen " +
                $"and {v.InteriorColor ?? "premium"} seats, clean and detailed, soft daylight through the windows. {common}",
            _ => $"Photo of a {car} in {v.ExteriorColor} paint at a dealership. {common}",
        };
    }

    private static string DetectMime(byte[] bytes) =>
        bytes.Length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50 ? "image/png"
        : bytes.Length > 12 && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' ? "image/webp"
        : "image/jpeg";
}

/// <summary>Free, instant stand-in images (no image model needed).</summary>
public sealed class PlaceholderPhotoGenerator(string workDir) : ICarPhotoGenerator
{
    public async Task<GeneratedPhoto> GenerateAsync(Vehicle vehicle, ShotTypes.Shot shot, CancellationToken ct)
    {
        byte[] bytes = await PlaceholderImages.CreateAsync(vehicle, shot, workDir, ct);
        return new GeneratedPhoto(bytes, "image/jpeg", PlaceholderImages.Width, PlaceholderImages.Height, "placeholder", null);
    }
}
