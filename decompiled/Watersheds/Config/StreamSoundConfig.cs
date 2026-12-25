using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamSoundConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Stream sound settings.";

	[JsonPropertyName("MaxVolume")]
	public float MaxVolume { get; set; } = 0.2f;

	[JsonPropertyName("MaxVolume_Description")]
	public string MaxVolumeDescription { get; } = "Base volume of stream sounds when nearby. Distance falloff is handled by the game's positional audio.<br>0.0 is no sound, 1.0 is full volume.";

	[JsonPropertyName("EnableCustomStreamSound")]
	public bool EnableCustomStreamSound { get; set; } = true;

	[JsonPropertyName("EnableCustomStreamSound_Description")]
	public string EnableCustomStreamSoundDescription { get; } = "Whether to use the custom stream sound file instead of the vanilla creek sound";
}
