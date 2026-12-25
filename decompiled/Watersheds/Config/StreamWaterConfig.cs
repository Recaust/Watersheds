using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamWaterConfig
{
	public class RapidsAtStreamEdgesConfig
	{
		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Turns the spreading normal freshwater blocks near steep terrain(waterfalls) into rapid water blocks.";

		public float SteepnessThreshold { get; set; } = 0.3f;

		[JsonPropertyName("SteepnessThreshold_Description")]
		public string SteepnessThresholdDescription { get; } = "The minimum steepness of the terrain around spreading stream water for it to be turned into rapids.<br>Lower means more rapids, higher means less rapids.";

		public int SteepnessSearchRadius { get; set; } = 10;

		[JsonPropertyName("SteepnessSearchRadius_Description")]
		public string SteepnessSearchRadiusDescription { get; } = "The search radius around a stream area for checking the terrain steepness when deciding to turn spreading stream water into rapids.<br>Lower means rapids are placed closer to the steepest parts of a stream(the drop in a waterfall). Higher means rapids fill up a larger area within and around steep stream areas.";
	}

	public class StreamWaterPushConfig
	{
		public float PushMagnitude { get; set; } = 0.0008f;

		[JsonPropertyName("PushMagnitude_Description")]
		public string PushMagnitudeDescription { get; } = "The base magnitude of the push vector applied to entities in stream water.<br>This is scaled by the stream's width factor (wider streams push harder).";

		public int DownstreamSampleDistance { get; set; } = 5;

		[JsonPropertyName("DownstreamSampleDistance_Description")]
		public string DownstreamSampleDistanceDescription { get; } = "Number of curve points away downstream to use as the vector target sample when calculating flow direction.<br>The push vector aims from the upstream sample towards the downstream sample.<br>This direction causes entities to drift more towards the outer bank of bends instead of towards the center of the stream (when this is at 0).";

		public int UpstreamSampleDistance { get; set; } = 12;

		[JsonPropertyName("UpstreamSampleDistance_Description")]
		public string UpstreamSampleDistanceDescription { get; } = "Number of curve points away upstream to use as the vector origin sample for push direction calculation.<br>The push vector aims from the upstream sample towards the downstream sample.<br>This direction causes entities to drift more towards the outer bank of bends instead of towards the center of the stream (when this is at 0).";

		public float BankSpeedFactor { get; set; }

		[JsonPropertyName("BankSpeedFactor_Description")]
		public string BankSpeedFactorDescription { get; } = "How fast the push is near the stream banks compared to the center (0.0 to 1.0). Should be lower than PushMagnitude, the shallow water on the banks shouldn't push you downstream as much as the center of a flowing stream.";

		public bool Enabled { get; set; } = true;
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for this type of stream for where water is placed and how entitys are pushed downstream by the stream water.";

	public int WaterBelowStreamBed { get; set; } = 6;

	[JsonPropertyName("WaterBelowStreamBed_Description")]
	public string WaterBelowStreamBedDescription { get; } = "The distance in blocks below the center of the stream bed, that air blocks turns to water.<br>This fills in water when there are indents around the center of the stream. For example if one side of the river is deeper than the center.<br>If the center of the river is on a bump and to the side the bed is deeper, this needs to be large enough to make up the difference.";

	public int BankToWaterSurfaceGap { get; set; } = 1;

	[JsonPropertyName("BankToWaterSurfaceGap_Description")]
	public string BankToWaterSurfaceGapDescription { get; } = "Block gap between the stream bank height and the stream water surface.<br>This is pretty much what WaterAboveStreamBedMaximum used to be before I added bank sampling.";

	public float PercentOfStreamBedAsCoreArea { get; set; } = 0.925f;

	[JsonPropertyName("PercentOfStreamBedAsCoreArea_Description")]
	public string PercentOfStreamBedAsCoreAreaDescription { get; } = "Threshold for determining the core streambed area (a stream bed opacity above this is considered core).<br>Used to placing water blocks 1 high on the streambed center/core area even when there isn't enough bank height,<br>ensuring the water stream is continuous, even if the banks are busted up.<br>If you make this too low there will be water on the banks of streams.<br>If you make this too high streams with broken banks will also have a broken stream.";

	public float StreamBedWaterPlacementThreshold { get; set; } = 0.3f;

	[JsonPropertyName("StreamBedWaterPlacementThreshold_Description")]
	public string StreamBedWaterPlacementThresholdDescription { get; } = "Minimum stream bed opacity value required for water block placement.<br>With lower resolution stream maps where blockColumnsPerPixel is over 1, the bilerp blur<br>causes bed opacity to blur onto bank areas. This threshold filters out that blur.<br>This should be higher than StreamBedBlockPlacementThreshold.";

	public float StreamBedBlockPlacementThreshold { get; set; } = 0.2f;

	[JsonPropertyName("StreamBedBlockPlacementThreshold_Description")]
	public string StreamBedBlockPlacementThresholdDescription { get; } = "Minimum bedAlpha value required for streambed block placement (gravel, sand, clay, etc).<br>Set this lower than StreamBedWaterPlacementThreshold to place streambed blocks on<br>old/weak streambeds (like braided stream channels) without flooding them with water.<br>This allows dry gravel bars and exposed streambed areas in braided stream systems.";

	public int WaterForwardOffset { get; set; } = 3;

	[JsonPropertyName("WaterForwardOffset_Description")]
	public string WaterForwardOffsetDescription { get; } = "Forward offset for water placement along the stream curve.<br>Pushes water placement forward by this many curve points to help create the impression that the water is flowing downstream.<br>Higher values make water bulge out foward more, lower values keep it closer to the streambed.";

	public RapidsAtStreamEdgesConfig RapidsAtStreamEdges { get; set; } = new RapidsAtStreamEdgesConfig();

	[JsonPropertyName("RapidsAtStreamEdges_Description")]
	public string RapidsAtStreamEdgesDescription { get; } = "Configuration for rapids placement near steep stream terrain like waterfalls.";

	public StreamWaterPushConfig StreamWaterPush { get; set; } = new StreamWaterPushConfig();

	[JsonPropertyName("StreamWaterPush_Description")]
	public string StreamWaterPushDescription { get; } = "Configuration for stream water push mechanics that push entities (like players and animals) downstream.";
}
