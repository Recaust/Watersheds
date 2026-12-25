using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class MeanderingConfig
{
	public class MeanderFadingConfig
	{
		public float SourceDistanceAtAnchor { get; set; } = 250f;

		[JsonPropertyName("SourceDistanceAtAnchor_Description")]
		public string SourceDistanceAtAnchorDescription { get; } = "Distance from the stream source (in blocks) when the stream is at the anchor's stream length, over which to fade meandering back to the original path.<br>This distance scales with stream length: short streams have proportionally shorter fade distances, long streams have proportionally longer fade distances.<br>Basically, its how big the fadeout of meandering is near the stream source.";

		public float MouthDistanceAtAnchor { get; set; } = 250f;

		[JsonPropertyName("MouthDistanceAtAnchor_Description")]
		public string MouthDistanceAtAnchorDescription { get; } = "Distance from the stream drain/connection (in blocks) when the stream is at the anchor's stream length, over which to fade meandering back to a straight connection.<br>This distance scales with stream length: short streams have proportionally shorter fade distances, long streams have proportionally longer fade distances.<br>Basically, its how big the fadeout of meandering is near the stream mouth.";
	}

	public class CurvePointSmoothingConfig
	{
		public int WindowRadius { get; set; } = 8;

		[JsonPropertyName("WindowRadius_Description")]
		public string WindowRadiusDescription { get; } = "Number of neighboring points on each side to include in smoothing window.<br>Controls spatial extent of smoothing effect. Applied per iteration.<br>1 gives a 3-point window (current + 2 neighbors), 2 gives a 5-point window, 3 gives a 7-point window.";

		public float Strength { get; set; } = 0.8f;

		[JsonPropertyName("Strength_Description")]
		public string StrengthDescription { get; } = "Controls the intensity of the smoothing within the smoothing window.<br>0.0 to 1.0 is no smoothing to full smoothing, and 1.0+ is even more smoothing.<br>Adjust together with WindowRadius.";
	}

	public class SteepTerrainStraighteningConfig
	{
		public float BlendStrength { get; set; } = 0.5f;

		[JsonPropertyName("BlendStrength_Description")]
		public string BlendStrengthDescription { get; } = "Maximum strength of blending the meandered path back to original bezier curve path in and around steep terrain.<br>0 means no blending (full meandering everywhere). 1 means a hard switch to the bezier curve when the path gets to an area with the max steepness.<br>This prevents streams from meandering the path into nearby cliffs and hills, and keeps the stream path clean on mountains.<br>Use with HeightThreshold to define the relationship between terrain height and blend strength";

		public float HeightThreshold { get; set; } = 60f;

		[JsonPropertyName("HeightThreshold_Description")]
		public string HeightThresholdDescription { get; } = "Height difference (in blocks) at which steep terrain blending reaches full strength.<br>The blending lerps from 0 blending at 0 height difference to the full blending strength (BlendStrength) at this configured threshold.<br>This prevents streams from meandering the path into nearby cliffs and hills, and keeps the stream path clean on mountains.<br>Use with BlendStrength to define the relationship between terrain height and blend strength";

		public int SearchRadius { get; set; }

		[JsonPropertyName("SearchRadius_Description")]
		public string SearchRadiusDescription { get; } = "Manhattan distance radius (in chunks) for searching neighboring terrain when calculating max height difference.<br>0 means only use the current chunk. 1 means include immediate neighbors. 2+ means a larger search area.<br>A larger radius catches steep/rough terrain that is further from the stream path.Increase it if you find streams meandering into rough terrain, otherwise leave at 0";
	}

	public class OxbowCutoffConfig
	{
		public float ProximityThreshold { get; set; } = 1.75f;

		[JsonPropertyName("ProximityThreshold_Description")]
		public string ProximityThresholdDescription { get; } = "Minimum distance between meander curves as fraction of the local meander's amplitude.<br>The cutoff distance scales with the stream width, so theres small meanders at the source, large at the mouth.";

		public float MinWavelengthArcLengthFraction { get; set; } = 0.6f;

		[JsonPropertyName("MinWavelengthArcLengthFraction_Description")]
		public string MinWavelengthArcLengthFractionDescription { get; } = "Minimum arc length gap between segments of the stream path, as a fraction of the local wavelength.<br>Only segment pairs separated by at least this fraction of the wavelength are checked for oxbow cutoffs.<br>This prevents cutting normal stream curving, so only true oxbows (where the stream loops back on itself) are cut.<br>0.5 is half a wavelength, 0.75 is three-quarters. Higher values can cut the curve too early, straightening it out.";

		public int MaxCutAttempts { get; set; } = 100;

		[JsonPropertyName("MaxCutAttempts_Description")]
		public string MaxCutAttemptsDescription { get; } = "Maximum attempts to cut oxbows per iteration.";
	}

	public class DrainMovementConfig
	{
		public float DrainMigrateRadius { get; set; } = 64f;

		[JsonPropertyName("DrainMigrateRadius_Description")]
		public string DrainMigrateRadiusDescription { get; } = "The stream mouths can migrate this amount of blocks away from it's original drain mouths, if their stream mouths can migrate.<br>At time of writing, this is for meandering and braided streams.";

		public float SlowdownInnerMigrateRadiusFraction { get; set; } = 0.4f;

		[JsonPropertyName("SlowdownInnerMigrateRadiusFraction_Description")]
		public string SlowdownInnerMigrateRadiusFractionDescription { get; } = "This is the fraction of DrainMigrateRadius where a strream mouth can migrate before getting slowed down.";

		public float MouthStraighteningStrength { get; set; } = 0.2f;

		[JsonPropertyName("MouthStraighteningStrength_Description")]
		public string MouthStraighteningStrengthDescription { get; } = "To prevent the stream meandering around/on the stream mouth we straighten it up between the stream mouth and (the scaled) mouthFadeAtAnchor.<br>0.0 is no straightening 1.0 is full strength straightening.";
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for the meandering streams.";

	public int EnabledChance { get; set; } = 66;

	[JsonPropertyName("EnabledChance_Description")]
	public string EnabledChanceDescription { get; } = "Percent chance for a stream to be a meandering stream.";

	public int MeanderIterations { get; set; } = 10;

	[JsonPropertyName("MeanderIterations_Description")]
	public string MeanderIterationsDescription { get; } = "Number of iterative passes for the progressive meandering.<br>Each iteration applies small displacements that accumulate over the iterations into larger meanders.<br>Not enough iterations and the streams will be basic, more closely resembling their base bezier curves.<br>After a certain point the iterations becomes meaningless. You can meander the streams forever.";

	public float SinuosityAtSource { get; set; } = 1.225f;

	[JsonPropertyName("SinuosityAtSource_Description")]
	public string SinuosityAtSourceDescription { get; } = "Sinuosity at the stream source.<br>Sinuosity scales the amplitude of the meandering sine-based curves per iteration.<br>The sinuosity lerps from the source to the anchor based on the distance along the stream.<br>Super volatile value, completely changes how meandering looks with even a tiny change.";

	public float SinuosityAtAnchor { get; set; } = 1.225f;

	[JsonPropertyName("SinuosityAtAnchor_Description")]
	public string SinuosityAtAnchorDescription { get; } = "Sinuosity at the anchor point.<br>Streams longer than anchor length continue extrapolating linearly.<br>1.0 means a straight line. 1.5+ gives massive meandering.<br>The sinuosity lerps from the source to the anchor based on the distance along the stream.<br>Super volatile value, completely changes how meandering looks with even a tiny change.";

	[JsonPropertyName("UseConstantBeltWidthRatio_Description")]
	public string UseConstantBeltWidthRatioDescription { get; } = "When true, automatically calculates wavelength multipliers to maintain a constant meander belt width to stream width ratio along all positions in the river.<br>The ratio is set by BeltWidthToStreamWidthRatio.<br>When false, the meandering uses the manually set WavelengthMultiplierAtSource and WavelengthMultiplierAtAnchor values instead.";

	public float BeltWidthToStreamWidthRatio { get; set; } = 3f;

	[JsonPropertyName("BeltWidthToStreamWidthRatio_Description")]
	public string BeltWidthToStreamWidthRatioDescription { get; } = "Target ratio of meander belt width to stream bed width. Only used when UseConstantBeltWidthRatio is true.<br>The wavelength multipliers are automatically calculated from this ratio and the sinuosity values.";

	public MeanderFadingConfig MeanderFading { get; set; } = new MeanderFadingConfig();

	[JsonPropertyName("MeanderFading_Description")]
	public string MeanderFadingDescription { get; } = "Configuration for fading out meandering into a smooth path at the stream source and mouth.";

	public CurvePointSmoothingConfig CurvePointSmoothing { get; set; } = new CurvePointSmoothingConfig();

	[JsonPropertyName("CurvePointSmoothing_Description")]
	public string CurvePointSmoothingDescription { get; } = "Configuration for smoothing out the stream path (the curve points) inbetween the iterations of meandering.";

	public SteepTerrainStraighteningConfig SteepTerrainStraightening { get; set; } = new SteepTerrainStraighteningConfig();

	[JsonPropertyName("SteepTerrainStraightening_Description")]
	public string SteepTerrainStraighteningDescription { get; } = "Configuration for straightening streams around steep terrain to prevent meandering into cliffs and hills, and to keep mountain streams clean.";

	public OxbowCutoffConfig OxbowCutoff { get; set; } = new OxbowCutoffConfig();

	[JsonPropertyName("OxbowCutoff_Description")]
	public string OxbowCutoffDescription { get; } = "Configuration for cutting off a stream as it intersects with itself via meandering, creating an oxbow lake on braided rivers.";

	public DrainMovementConfig DrainMovement { get; set; } = new DrainMovementConfig();

	[JsonPropertyName("DrainMovement_Description")]
	public string DrainMovementDescription { get; } = "Configs for the moving the stream mouths/drain points along the coast.";
}
