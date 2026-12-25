using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamDimensionsConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for the shapes and sizes for this type of streams.";

	public float StreamBedWidthAtAnchor { get; set; } = 15f;

	[JsonPropertyName("StreamBedWidthAtAnchor_Description")]
	public string StreamBedWidthAtAnchorDescription { get; } = "Width in blocks of the deepest part of the main stream at the position of the anchor.<br>Must be less than StreamBankWidthAtAnchor.";

	public float StreamBankWidthAtAnchor { get; set; } = 50f;

	[JsonPropertyName("StreamBankWidthAtAnchor_Description")]
	public string StreamBankWidthAtAnchorDescription { get; } = "Total width in blocks of the main stream banks at position of the anchor.<br>Must be less than ValleyWidthAtAnchor and greater than BedWidthAtAnchor.";

	public float StreamValleyWidthAtAnchor { get; set; } = 65f;

	[JsonPropertyName("StreamValleyWidthAtAnchor_Description")]
	public string StreamValleyWidthAtAnchorDescription { get; } = "Total width in blocks of the terrain guided towards a valley shape for main streams at the scaling anchor length.<br>Must be greater than BankWidthAtAnchor.<br>The valley used to be way more important than it is now, currently its almost ignored.";

	public float MinimumBedWidth { get; set; } = 1.5f;

	[JsonPropertyName("MinimumBedWidth_Description")]
	public string MinimumBedWidthDescription { get; } = "Minimum width in blocks of the main stream bed at its source (narrowest point).<br>Streams taper from StreamBedWidth at the mouth to this value at the source.";

	public float MinimumBankWidth { get; set; } = 4f;

	[JsonPropertyName("MinimumBankWidth_Description")]
	public string MinimumBankWidthDescription { get; } = "Minimum width in blocks of the main stream banks at the source (narrowest point).<br>Banks taper from StreamBankWidth at the mouth to this value at the source.";

	public float BedLowestDepth { get; set; } = 7f;

	[JsonPropertyName("BedLowestDepth_Description")]
	public string BedLowestDepthDescription { get; } = "Depth in blocks of the stream bed from the surrounding terrain level. Controls the maximum depth of the deepest part of streams (before the bend pooling).<br>Should be greater than BankLowestDepth for natural appearance.<br>If you make this too deep it will make the streams like ravines, cutting into the terrain.<br>If you make this too shallow you'll see a lot more broken streams on mountains/hills, with water spilling off the sides.<br>One day I might figure out a better solution to the spilling water, so you can make this shallow without worries.";

	public float BankLowestDepth { get; set; } = 1f;

	[JsonPropertyName("BankLowestDepth_Description")]
	public string BankLowestDepthDescription { get; } = "Depth in blocks of stream banks relative to surrounding terrain.<br>Creates a transition area between stream bed and valley.<br>Should be between BedLowestDepth and ValleyLowestDepth.";

	public float ValleyLowestDepth { get; set; } = -2f;

	[JsonPropertyName("ValleyLowestDepth_Description")]
	public string ValleyLowestDepthDescription { get; } = "Depth of the stream valley edges relative to surrounding terrain.<br>Should be less than BankLowestDepth for natural appearance.<br>Can also be negative, lifting up the area around streams to make the stream banks more defined.";
}
