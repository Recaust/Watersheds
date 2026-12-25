using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamPathingConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for how streams path through the watershed model's waterflow.";

	public float PathingAwayFromDrainScalar { get; set; } = 1.25f;

	[JsonPropertyName("PathingAwayFromDrainScalar_Description")]
	public string PathingAwayFromDrainScalarDescription { get; } = "The multiplier on the preference that streams have for pathing away from their drains.";

	public int PathingLookaheadDepth { get; set; } = 6;

	[JsonPropertyName("PathingLookaheadDepth_Description")]
	public string PathingLookaheadDepthDescription { get; } = "Number of chunks to look ahead when pathing streams. 0 means greedy pathing.<br>Search up lookahead pathing algorithm to find out what this is.";

	public int PathingLookaheadBeamWidth { get; set; } = 16;

	[JsonPropertyName("PathingLookaheadBeamWidth_Description")]
	public string PathingLookaheadBeamWidthDescription { get; } = "Maximum possible potential paths to explore at each lookahead depth.";

	public int StreamConflictChainDepth { get; set; } = 4;

	[JsonPropertyName("StreamConflictChainDepth_Description")]
	public string StreamConflictChainDepthDescription { get; } = "Maximum depth for resolving chains of conflicting streams.<br>This chain is when a stream gets overridden by a stronger stream that gets overridden by a stronger stream and so on.<br>Doesn't really happen much at low world heights and rough terrain.<br>Breaks determinism in the worst case, but its so rare that its better to just prevent the performance hit.<br>If you want full determinism just set this to 9999.";
}
