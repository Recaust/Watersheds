using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class RiversCompatibilityConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for Watersheds compatability with the Rivers mod's rivers.";

	public float RiverConnectionDownstreamOffset { get; set; } = 15f;

	[JsonPropertyName("RiverConnectionDownstreamOffset_Description")]
	public string RiverConnectionDownstreamOffsetDescription { get; } = "How many blocks downstream along the river centerline the stream mouth connection point is moved.<br>This makes the connections streams that join rivers run downstream the river, not against it.";

	public float RiverDrainFadeOffset { get; set; } = 30f;

	[JsonPropertyName("RiverDrainFadeOffset_Description")]
	public string RiverDrainFadeOffsetDescription { get; } = "How far away the fade circle is from the stream mouth at river drain connections.<br>Uses a gradient circle to fade out the stream mouth into the river.";

	public float RiverDrainFadeRadius { get; set; } = 40f;

	[JsonPropertyName("RiverDrainFadeRadius_Description")]
	public string RiverDrainFadeRadiusDescription { get; } = "How big the fade circle is at river drain connections.<br>Uses a gradient circle to fade out the stream mouth into the river.>";

	public float MinRiverWidthForStreamDrain { get; set; } = 10f;

	[JsonPropertyName("MinRiverWidthForStreamDrain_Description")]
	public string MinRiverWidthForStreamDrainDescription { get; } = "Minimum river channel width in blocks at the connection point for a stream to drain into the river.<br>This makes sure big+wide streams dont flow into thin river sources.";
}
