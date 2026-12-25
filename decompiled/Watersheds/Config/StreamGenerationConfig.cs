using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamGenerationConfig
{
	public class TributaryConfig
	{
		public float MergeDownstreamOffset { get; set; } = 15f;

		[JsonPropertyName("MergeDownstreamOffset_Description")]
		public string MergeDownstreamOffsetDescription { get; } = "Moves the tributaries' connection point downstream the parent stream by this many blocks.<br>IRL tributaries curve downstream a little, but not that much.";

		public float ParentProximityThreshold { get; set; } = 5f;

		[JsonPropertyName("ParentProximityThreshold_Description")]
		public string ParentProximityThresholdDescription { get; } = "Like the oxbow cutoff threshold, but for when tributaries get too close to the parent stream.<br>The tributary gets cut off and reattached if it gets closer than this threshold * bed width at the close streampath curve point.";

		public float MouthFadeOffset { get; set; } = 25f;

		[JsonPropertyName("MouthFadeOffset_Description")]
		public string MouthFadeOffsetDescription { get; } = "How far away the fade circle is from the stream mouth at the connection to the parent stream.<br>Just like with connections to drains and connections to the rivers mod's rivers, it uses a gradient circle to fade out the stream mouth into the parent stream.";

		public float MouthFadeRadius { get; set; } = 50f;

		[JsonPropertyName("MouthFadeRadius_Description")]
		public string MouthFadeRadiusDescription { get; } = "How wide the fade circle is.";
	}

	public class DrainFadeConfig
	{
		public float DrainFadeOffset { get; set; } = 110f;

		[JsonPropertyName("DrainFadeOffset_Description")]
		public string DrainFadeOffsetDescription { get; } = "How far away the fade circle is from the stream mouth.<br>Uses a gradient circle to fade out the stream mouth into the drain.<br>Basically a simple fadeout of the stream as it gets to the water.";

		public float DrainFadeRadius { get; set; } = 130f;

		[JsonPropertyName("DrainFadeRadius_Description")]
		public string DrainFadeRadiusDescription { get; } = "How big the fade circle is.<br>Uses a gradient circle to fade out the stream mouth into the drain.<br>Basically a simple fadeout of the stream as it gets to the water.";
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "General settings for various parts of stream generation.";

	public int MaxStreamLength { get; set; } = 8;

	[JsonPropertyName("MaxStreamLength_Description")]
	public string MaxStreamLengthDescription { get; } = "The primary setting for performance.<br><br>Maximum possible length for a stream in small (32x32), large (64x64), and massive (128x128) chunks.<br>This is locked in when you start your world, you can't change it on the same save.<br>A 10 chunk long stream would be 640 blocks long if it is a large scale stream, and 320 blocks long if it is small scale.<br>The size of the watershed model that generates around you increases exponentially with the max stream length.<br>A max length below 10 will have world generation speed at almost the same speed as basegame.<br>A max length above 20 will leave you waiting for chunks to generate.<br>This also has diminishing returns on what you get, as terrain that can support long rivers is rare unless you scale up the terrain in the basegame's world settings.<br>Large scale streams with a max stream length of 15 chunks will cover almost all stream-suitable slope paths you'll find. At that length on a good CPU & render distance you could continually travel without catching up to generating chunks.<br>If you want a max length above 15 make sure you have a good CPU or you're playing on a dedicated server.<br>Gets pretty crazy above stream length 21, later i'll make a preset for very long streams.";

	public bool MassiveStreamsEnabled { get; set; }

	[JsonPropertyName("MassiveStreamsEnabled_Description")]
	public string MassiveStreamsEnabledDescription { get; } = "Enable massive streams, which are streams at the 128x128 chunk scale.<br>Large are 64x64, and small are 32x32.<br>This will increase the watershed model's generation time roughly by a third, and then even more from the extra streams pathing out of the massive streams.<br>These massive streams are comparible to the river's mods rivers. If the terrain and max stream length is right they could even reach the same length. But with how terrain usually is, they're usually below half of river's length";

	public int MinStreamLength { get; set; } = 5;

	[JsonPropertyName("MinStreamLength_Description")]
	public string MinStreamLengthDescription { get; } = "Minimum stream length in small (32x32), large (64x64), and massive (128x128) chunks. Streams shorter than this are discarded.";

	public int StreamScalingAnchorLength { get; set; } = 26;

	[JsonPropertyName("StreamScalingAnchorLength_Description")]
	public string StreamScalingAnchorLengthDescription { get; } = "Reference stream length (in chunks) at which width/depth values are applied.<br>Streams scale proportionally relative to this.<br>For instance, if you set the StreamBedWidthAtAnchor config to 60, the stream bed will be 60 blocks wide on the 26th chunk downstream from the stream's source.<br>And if the MinimumBedWidth is 30, the stream bed will be 45 blocks wide on the 13th chunk downstream (halfway to the anchor) from the source.";

	public int StreamTerrainInfluenceRadius { get; set; } = 5;

	[JsonPropertyName("StreamTerrainInfluenceRadius_Description")]
	public string StreamTerrainInfluenceRadiusDescription { get; } = "Distance (in chunks) that streams affect surrounding terrain.<br>Must be large enough to cover the stream's full valley width, so increase this if you increase the width of streams a large amount.";

	public int OceanDrainDetectionRadius { get; set; } = 128;

	[JsonPropertyName("OceanDrainDetectionRadius_Description")]
	public string OceanDrainDetectionRadiusDescription { get; } = "If the stream's drain is within this block radius of any oceanmap opacity then the stream is classed as an ocean-draining stream.<br>At the time of writing this only affects braided stream mouths, which fan out if they drain into the ocean.";

	public TributaryConfig Tributary { get; set; } = new TributaryConfig();

	[JsonPropertyName("Tributary_Description")]
	public string CrossScaleBranchingDescription { get; } = "Configs for tributary streams. Tributaries are smaller scale child streams that branch off a larger scale parent stream.";

	public float CurvePointSpacing { get; set; } = 1f;

	[JsonPropertyName("CurvePointSpacing_Description")]
	public string CurvePointSpacingDescription { get; } = "Spacing between curve points along the stream path in blocks.<br>Basically defines the resolution of the line the streams follow (the stream path).<br>It used to be fully accurate to blocks when stream maps were 1 pixel to 1 block, but 1:1 ratio is now affected by large scale rivers and the stream map resolution (BlockColumnsPerPixel).<br>Lower means more points and a higher resolution. Higher means fewer points and a lower resolution.<br>Test any changes you make to this against the stream maps, don't change it blind.";

	public DrainFadeConfig DrainFade { get; set; } = new DrainFadeConfig();

	[JsonPropertyName("DrainFade_Description")]
	public string DrainFadeDescription { get; } = "Configuration for fading out the stream as it approaches a drain.";
}
