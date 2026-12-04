using Microsoft.Extensions.Configuration;

namespace DviqMarketing.Core.Configuration;

/// <summary>
/// All settings for the solution. Non-secret defaults live in appsettings.json at the repo root;
/// secrets (connection string, Foundry endpoint/key, model deployment names) live in dotnet user-secrets.
/// Environment variables prefixed with DVIQ_ override both (e.g. DVIQ_Models__Chat__Deployment).
/// </summary>
public sealed class AppSettings
{
    public const string UserSecretsId = "dviq-marketing-videos";

    public required string PostgresConnectionString { get; init; }
    public FoundrySettings Foundry { get; init; } = new();
    public ModelsSettings Models { get; init; } = new();
    public DealerSettings Dealer { get; init; } = new();
    public VideoSettings Video { get; init; } = new();

    public static AppSettings Load()
    {
        IConfigurationRoot config = new ConfigurationBuilder()
            .SetBasePath(RepoPaths.Root)
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets(UserSecretsId, reloadOnChange: false)
            .AddEnvironmentVariables("DVIQ_")
            .Build();

        string connectionString = config.GetConnectionString("Postgres")
            ?? "Host=localhost;Port=5432;Username=postgres;Database=dviq_marketing";

        return new AppSettings
        {
            PostgresConnectionString = connectionString,
            Foundry = config.GetSection("Foundry").Get<FoundrySettings>() ?? new(),
            Models = config.GetSection("Models").Get<ModelsSettings>() ?? new(),
            Dealer = config.GetSection("Dealer").Get<DealerSettings>() ?? new(),
            Video = config.GetSection("Video").Get<VideoSettings>() ?? new(),
        };
    }
}

public sealed class FoundrySettings
{
    /// <summary>Foundry / Azure AI Services resource name (the subdomain). Used for Claude models and as the default OpenAI endpoint.</summary>
    public string? ResourceName { get; set; }

    /// <summary>OpenAI v1 endpoint, e.g. https://my-resource.openai.azure.com/openai/v1/. Optional when ResourceName is set.</summary>
    public string? OpenAIEndpoint { get; set; }

    /// <summary>Optional API key. When empty, Microsoft Entra ID (DefaultAzureCredential, e.g. az login) is used.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Token scope used with Entra ID for the OpenAI v1 endpoint.</summary>
    public string TokenScope { get; set; } = "https://ai.azure.com/.default";

    public Uri ResolveOpenAIEndpoint()
    {
        if (!string.IsNullOrWhiteSpace(OpenAIEndpoint))
        {
            string url = OpenAIEndpoint.Trim();
            if (!url.Contains("/openai/v1", StringComparison.OrdinalIgnoreCase))
            {
                url = url.TrimEnd('/') + "/openai/v1/";
            }
            if (!url.EndsWith('/')) url += "/";
            return new Uri(url);
        }

        if (!string.IsNullOrWhiteSpace(ResourceName))
        {
            return new Uri($"https://{ResourceName.Trim()}.openai.azure.com/openai/v1/");
        }

        throw new InvalidOperationException(
            "Set Foundry:OpenAIEndpoint or Foundry:ResourceName in user-secrets (see README.md).");
    }

    public string ResolveResourceName()
    {
        if (!string.IsNullOrWhiteSpace(ResourceName)) return ResourceName.Trim();
        if (!string.IsNullOrWhiteSpace(OpenAIEndpoint) && Uri.TryCreate(OpenAIEndpoint, UriKind.Absolute, out Uri? uri))
        {
            return uri.Host.Split('.')[0];
        }
        throw new InvalidOperationException("Set Foundry:ResourceName in user-secrets (needed for Claude models on Foundry).");
    }
}

public sealed class ModelsSettings
{
    public ChatModelSettings Chat { get; set; } = new();
    public ImageModelSettings Image { get; set; } = new();
    public SpeechModelSettings Speech { get; set; } = new();
}

public sealed class ChatModelSettings
{
    /// <summary>"OpenAI" for Azure OpenAI and other Foundry models served on the OpenAI v1 endpoint, "Anthropic" for Claude on Foundry.</summary>
    public string Provider { get; set; } = "OpenAI";
    public string? Deployment { get; set; }
    public int MaxOutputTokens { get; set; } = 16000;
}

public sealed class ImageModelSettings
{
    public string? Deployment { get; set; }
    /// <summary>low, medium or high.</summary>
    public string Quality { get; set; } = "medium";
    public int Parallelism { get; set; } = 3;
}

public sealed class SpeechModelSettings
{
    public string? Deployment { get; set; }
    public string Voice { get; set; } = "alloy";
    public float Speed { get; set; } = 1.05f;
}

public sealed class DealerSettings
{
    public string Name { get; set; } = "Lino MotorWays";
    public string Phone { get; set; } = "(555) 010-2026";
    public string Website { get; set; } = "linomotorways.com";
    public string City { get; set; } = "Orlando";
    public string Tagline { get; set; } = "Drive smarter.";
    /// <summary>FFmpeg color, e.g. 0xE63946.</summary>
    public string AccentColor { get; set; } = "0xE63946";
}

public sealed class VideoSettings
{
    public string OutputFolder { get; set; } = "output";
    public string MusicFolder { get; set; } = "assets/music";
    public double MusicVolume { get; set; } = 0.22;
    public double VoiceDelaySeconds { get; set; } = 0.6;
    public double EndCardSeconds { get; set; } = 3.0;
    public bool SendImagesToModel { get; set; } = true;
    /// <summary>Optional full path to ffmpeg.exe. When empty, PATH and the winget links folder are searched.</summary>
    public string? FfmpegPath { get; set; }
}
