using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamNoiseAndCarvingConfig
{
	public class MoundCanyoningConfig
	{
		public bool Enabled { get; set; }

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables canyoning of terrain mounds/hills within stream areas.<br>This is an asymmetrical noise reduction specifically set up to target small mounds that get in the way of rivers.<br>The terrain sampling on the watershed model helps to avoid most rough terrain and bumps, but rarely some get through so this is used to carve through them.<br>It carves canyons into the terrain a little bit, but its worth it to prevent streams from being split apart by a mound.";

		public float Strength { get; set; } = 12f;

		[JsonPropertyName("Strength_Description")]
		public string StrengthDescription { get; } = "Strength of mound canyoning in stream areas.";
	}

	public class LandformCanyoningConfig
	{
		public bool Enabled { get; set; }

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables canyoning of landform features (hills/mounds) in stream areas.<br>This is the older landform component of the mound canyoning.<br>While the more general asymmetric noise canyoning does a better job of carving down mounds, it seems landform noise still gets in the way a little bit.<br>Haven't touched this much since I got the asymmetric noise canyoning working, it needs another look at some point.";

		public float Strength { get; set; } = 0.02f;

		[JsonPropertyName("Strength_Description")]
		public string StrengthDescription { get; } = "Strength of landform canyoning in stream areas.";

		public float Power { get; set; } = 2f;

		[JsonPropertyName("Power_Description")]
		public string PowerDescription { get; } = "Power curve for landform canyoning scaling.";

		public bool UseExponential { get; set; } = true;

		[JsonPropertyName("UseExponential_Description")]
		public string UseExponentialDescription { get; } = "Use exponential scaling for landform canyoning instead of linear.";
	}

	public class StreambankHeightVariationConfig
	{
		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables natural height variation along streambanks via adding extra noise.";

		public float[] FactorsAtSource { get; set; } = new float[10] { 0f, 0f, 0f, 1f, 0.75f, 0.5f, 0f, 0f, 0f, 0f };

		[JsonPropertyName("FactorsAtSource_Description")]
		public string FactorsAtSourceDescription { get; } = "Per-octave streambank height variation factors at stream sources.";

		public float[] FactorsAtMouth { get; set; } = new float[10] { 0f, 0f, 0f, 1f, 0.75f, 0.5f, 0f, 0f, 0f, 0f };

		[JsonPropertyName("FactorsAtMouth_Description")]
		public string FactorsAtMouthDescription { get; } = "Per-octave streambank height variation factors at stream mouths.";

		public float MaxVariation { get; set; } = 3f;

		[JsonPropertyName("MaxVariation_Description")]
		public string MaxVariationDescription { get; } = "Maximum streambank height variation for each octave.";
	}

	public class CanyonRockinessConfig
	{
		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables rocky/cliffy variation on canyon walls via adding extra noise.";

		public float[] FactorsAtSource { get; set; } = new float[10] { 0f, 0f, 0f, 0f, 0f, 3.5f, 3f, 2.5f, 2f, 0.75f };

		[JsonPropertyName("FactorsAtSource_Description")]
		public string FactorsAtSourceDescription { get; } = "Per-octave canyon wall rockiness factors at stream sources.";

		public float[] FactorsAtMouth { get; set; } = new float[10] { 0f, 0f, 0f, 0f, 0f, 3.5f, 3f, 2.5f, 2f, 0.75f };

		[JsonPropertyName("FactorsAtMouth_Description")]
		public string FactorsAtMouthDescription { get; } = "Per-octave canyon wall rockiness factors at stream mouths.";

		public float MaxRockiness { get; set; } = 0.8f;

		[JsonPropertyName("MaxRockiness_Description")]
		public string MaxRockinessDescription { get; } = "Maximum canyon wall rockiness for each octave.";
	}

	public class StreambedSmoothingConfig
	{
		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables smoothing of streambed height transitions.";

		public int LookaheadDistance { get; set; } = 20;

		[JsonPropertyName("LookaheadDistance_Description")]
		public string LookaheadDistanceDescription { get; } = "Distance (in curve points) to look ahead when smoothing streambed heights.";

		public float SlopeDepthScaling { get; set; } = 9f;

		[JsonPropertyName("SlopeDepthScaling_Description")]
		public string SlopeDepthScalingDescription { get; } = "Multiplier that scales how much terrain slope affects streambed depth.<br>Higher values carve deeper streambeds where the terrain drops.";
	}

	public class SeaLevelBedDepthCapConfig
	{
		public float TargetBedDepthBelowSeaLevel { get; set; } = 9f;

		[JsonPropertyName("TargetBedDepthBelowSeaLevel_Description")]
		public string TargetBedDepthBelowSeaLevelDescription { get; } = "Deepest the carved streambed is allowed to sit below sea level, in blocks.<br>Stream carving is scaled down just enough that the bed bottoms out at this depth,<br>so streams of any depth reach the same mouth depth instead of trenching into the sea floor.<br>Set very high (e.g. 9999) to disable the cap entirely.";
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Noise and carving settings for all stream types.";

	public MoundCanyoningConfig MoundCanyoning { get; set; } = new MoundCanyoningConfig();

	[JsonPropertyName("MoundCanyoning_Description")]
	public string MoundCanyoningDescription { get; } = "Configuration for canyoning terrain mounds/hills within stream areas.";

	public LandformCanyoningConfig LandformCanyoning { get; set; } = new LandformCanyoningConfig();

	[JsonPropertyName("LandformCanyoning_Description")]
	public string LandformCanyoningDescription { get; } = "Configuration for canyoning down landform hills/mounds in stream areas.";

	public StreambankHeightVariationConfig StreambankHeightVariation { get; set; } = new StreambankHeightVariationConfig();

	[JsonPropertyName("StreambankHeightVariation_Description")]
	public string StreambankHeightVariationDescription { get; } = "Configuration for natural height variation along streambanks via adding extra noise.";

	public CanyonRockinessConfig CanyonRockiness { get; set; } = new CanyonRockinessConfig();

	[JsonPropertyName("CanyonRockiness_Description")]
	public string CanyonRockinessDescription { get; } = "Configuration for rocky/cliffy variation on canyon walls via adding extra noise.";

	public StreambedSmoothingConfig StreambedSmoothing { get; set; } = new StreambedSmoothingConfig();

	[JsonPropertyName("StreambedSmoothing_Description")]
	public string StreambedSmoothingDescription { get; } = "Configuration for smoothing streambed height transitions.<br>Creates a smooth streambed.";

	public SeaLevelBedDepthCapConfig SeaLevelBedDepthCap { get; set; } = new SeaLevelBedDepthCapConfig();

	[JsonPropertyName("SeaLevelBedDepthCap_Description")]
	public string SeaLevelBedDepthCapDescription { get; } = "Caps how deep streambeds may carve below sea level near stream mouths.<br>Prevents deep streams from trenching through the sea floor.";
}
