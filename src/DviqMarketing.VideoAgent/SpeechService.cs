using DviqMarketing.Core.Ai;
using DviqMarketing.Core.Configuration;
using OpenAI.Audio;

namespace DviqMarketing.VideoAgent;

/// <summary>Text-to-speech through the speech deployment in your Foundry project (e.g. gpt-4o-mini-tts).</summary>
public sealed class SpeechService
{
    private readonly AudioClient? _client;
    private readonly SpeechModelSettings _settings;

    public SpeechService(AppSettings settings)
    {
        _settings = settings.Models.Speech;
        if (!string.IsNullOrWhiteSpace(_settings.Deployment))
        {
            _client = FoundryClients.CreateOpenAIClient(settings.Foundry).GetAudioClient(_settings.Deployment);
        }
    }

    public bool IsConfigured => _client is not null;

    /// <summary>Writes an MP3 voiceover and returns its path, or null when no speech model is configured.</summary>
    public async Task<string?> SynthesizeAsync(string script, string outputPath, CancellationToken ct)
    {
        if (_client is null) return null;

        var options = new SpeechGenerationOptions
        {
            ResponseFormat = GeneratedSpeechFormat.Mp3,
            SpeedRatio = _settings.Speed,
        };
        BinaryData audio = await _client.GenerateSpeechAsync(script, new GeneratedSpeechVoice(_settings.Voice), options, ct);
        await File.WriteAllBytesAsync(outputPath, audio.ToArray(), ct);
        return outputPath;
    }
}
