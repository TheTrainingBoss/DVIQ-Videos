using System.ComponentModel;

namespace DviqMarketing.VideoAgent;

/// <summary>The creative plan the agent hands to the create_marketing_video tool.</summary>
public sealed class Storyboard
{
    [Description("Scroll-stopping hook shown at the top of the first scene. Max 6 words, no emoji.")]
    public string Hook { get; set; } = "";

    [Description("3 or 4 scenes in play order. Each scene shows one photo.")]
    public List<StoryboardScene> Scenes { get; set; } = [];

    [Description("Narration read by the text-to-speech voice: 30 to 42 words, about 15 seconds spoken.")]
    public string VoiceoverScript { get; set; } = "";

    [Description("Short call to action for the end card, max 30 characters, e.g. 'Book a test drive today'.")]
    public string CallToAction { get; set; } = "";

    [Description("Post text for TikTok/Instagram/Facebook/LinkedIn: 1 to 3 sentences, no hashtags here.")]
    public string SocialCaption { get; set; } = "";

    [Description("5 to 8 hashtags without the # sign and without spaces, e.g. ToyotaRAV4.")]
    public List<string> Hashtags { get; set; } = [];
}

public sealed class StoryboardScene
{
    [Description("image_id from list_vehicle_images.")]
    public long ImageId { get; set; }

    [Description("Seconds on screen, 3 to 5.")]
    public double DurationSeconds { get; set; } = 4;

    [Description("Camera motion: zoom_in, zoom_out, pan_left, pan_right, pan_up or pan_down.")]
    public string Motion { get; set; } = "zoom_in";

    [Description("On-screen caption for this scene, max 40 characters, one fact from the vehicle record, no emoji.")]
    public string Caption { get; set; } = "";
}
