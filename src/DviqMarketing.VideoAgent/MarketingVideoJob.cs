using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace DviqMarketing.VideoAgent;

/// <summary>Runs the Microsoft Agent Framework agent for one vehicle.</summary>
public sealed class MarketingVideoJob(AppSettings settings, VehicleRepository repository, IChatClient chatClient, SpeechService speech)
{
    public async Task<VideoResult?> RunAsync(string stockNumber, CancellationToken ct)
    {
        stockNumber = stockNumber.Trim().ToUpperInvariant();
        Vehicle vehicle = await repository.GetVehicleAsync(stockNumber, ct)
            ?? throw new InvalidOperationException($"No vehicle with stock number {stockNumber}.");
        IReadOnlyList<VehicleImage> images = await repository.GetImagesAsync(stockNumber, includeData: true, ct);
        if (images.Count == 0)
        {
            throw new InvalidOperationException($"{stockNumber} has no photos in vehicle_images. Run the seeder first.");
        }

        string workDir = Path.Combine(Path.GetTempPath(), "dviq-video", $"{stockNumber}_{Guid.NewGuid():N}");
        string outputDir = Path.Combine(RepoPaths.Resolve(settings.Video.OutputFolder), $"{stockNumber}_{DateTime.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(workDir);
        Directory.CreateDirectory(outputDir);

        try
        {
            // Pull the binary photos out of PostgreSQL into the job's work folder.
            var imageFiles = new Dictionary<long, string>();
            foreach (VehicleImage image in images)
            {
                string file = $"img_{image.ImageId}{image.FileExtension}";
                await File.WriteAllBytesAsync(Path.Combine(workDir, file), image.Data!, ct);
                imageFiles[image.ImageId] = file;
            }

            var tools = new VideoAgentTools(settings, repository, speech, stockNumber, imageFiles, workDir, outputDir);

            AIAgent agent = new ChatClientAgent(
                chatClient,
                instructions: AgentInstructions.System,
                name: AgentInstructions.Name,
                description: AgentInstructions.Description,
                tools: tools.AsAITools());

            ChatMessage request = await BuildRequestAsync(vehicle, images, imageFiles, workDir, ct);

            Console.WriteLine($"  agent '{AgentInstructions.Name}' is working on {stockNumber} ({vehicle.Title})...");
            AgentResponse response = await agent.RunAsync(request, cancellationToken: ct);

            Console.WriteLine();
            Console.WriteLine(response.Text.Trim());
            Console.WriteLine();

            if (tools.Result is null)
            {
                Console.Error.WriteLine($"  The agent finished without producing a video for {stockNumber}.");
            }
            return tools.Result;
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>The user turn: the task, plus small JPEG previews of the photos so a vision model can pick the order.</summary>
    private async Task<ChatMessage> BuildRequestAsync(
        Vehicle vehicle, IReadOnlyList<VehicleImage> images, Dictionary<long, string> files, string workDir, CancellationToken ct)
    {
        var contents = new List<AIContent>
        {
            new TextContent(
                $"Create the social media video for stock number {vehicle.StockNumber} ({vehicle.Title}). " +
                "Follow your workflow and call create_marketing_video."),
        };

        if (settings.Video.SendImagesToModel)
        {
            contents.Add(new TextContent("Photo previews for this vehicle (image_id and shot type before each photo):"));
            foreach (VehicleImage image in images)
            {
                string preview = $"preview_{image.ImageId}.jpg";
                await Ffmpeg.RunAsync(
                    ["-hide_banner", "-nostdin", "-y", "-loglevel", "error", "-i", files[image.ImageId], "-vf", "scale=512:-2", "-q:v", "5", preview],
                    workDir, ct);
                contents.Add(new TextContent($"image_id {image.ImageId} ({image.ShotType}):"));
                contents.Add(new DataContent(await File.ReadAllBytesAsync(Path.Combine(workDir, preview), ct), "image/jpeg"));
            }
        }

        return new ChatMessage(ChatRole.User, contents);
    }
}
