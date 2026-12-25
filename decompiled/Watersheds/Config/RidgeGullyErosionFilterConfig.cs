using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class RidgeGullyErosionFilterConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for the Ridge Gully Erosion Filter.<br>This erosion filter creates branching gullies and ridges on the terrain.<br>Taken from Runevision's erosion filter: https://blog.runevision.com/2026/03/fast-and-gorgeous-erosion-filter.html";

	public bool Enabled { get; set; } = true;

	[JsonPropertyName("Enabled_Description")]
	public string EnabledDescription { get; } = "Whether the Ridge Gully Erosion Filter is used or not.";

	public float Strength { get; set; } = 0.1f;

	[JsonPropertyName("Strength_Description")]
	public string StrengthDescription { get; } = "Strength of the erosion's effect on the terrain.<br>Higher strength values are super crazy, keep this between 0.0 and 0.25";

	public int SlopeResolution { get; set; } = 8;

	[JsonPropertyName("SlopeResolution_Description")]
	public string SlopeResolutionDescription { get; } = "The size of the chunks, defined in blocks squared (so 8 gives a 8x8 chunk) which are used to create sampled terrain slopes for the Ridge Gully Erosion Filter.<br>It can do these resolutions: 2 4 8 16 32 64";

	public float CellFrequency { get; set; } = 0.02f;

	[JsonPropertyName("CellFrequency_Description")]
	public string CellFrequencyDescription { get; } = "Frequency of the of voronoi cells. These cells are used to anchor and pivot the direction of the stripe erosion pattern.<br>More frequent cells mean smaller cells and therefore smaller gully & ridge stripes.<br>And vice-versa less frequent means larger cells and larger gullies & ridges.";

	public int OctaveCount { get; set; } = 3;

	[JsonPropertyName("OctaveCount_Description")]
	public string OctaveCountDescription { get; } = "Number of octaves of the Ridge Gully Erosion Filter stripes. Works just like noise octaves where each successive octave is a smaller version of the previous.<br>More octaves give more complex erosion patterns.";

	public float Detail { get; set; } = 1f;

	[JsonPropertyName("Detail_Description")]
	public string DetailDescription { get; } = "Controls how much the smaller octave ridge and gulley stripes override the previous larger octaves.<br>Higher detail means that you get better defined small ridges/gulleys ontop of the larger ones.<br>Lower detail means that the larger ridges/gulleys define the stripe/wave shape more.";

	public float Lacunarity { get; set; } = 0.75f;

	[JsonPropertyName("Lacunarity_Description")]
	public string LacunarityDescription { get; } = "Size ratio between successive octaves.<br>0.5 means each octave's gullies/ridges are half the size of the previous octave.";

	public float BranchStrength { get; set; } = 3f;

	[JsonPropertyName("BranchStrength_Description")]
	public string BranchStrengthDescription { get; } = "How much smaller erosion octaves/branches are rotated away from the larger/previous octave/branch.<br>Higher creates a lot of v-like branching, lower gives a striated/parallel ll-like look.";

	public float ErosionSlopeSensitivityInitialOctave { get; set; } = 0.15f;

	[JsonPropertyName("ErosionSlopeSensitivityInitialOctave_Description")]
	public string ErosionSlopeSensitivityInitialOctaveDescription { get; } = "Based on the pre-erosion terrain slope, how much erosion should be allowed to go through on the first octave.";

	public float ErosionSlopeSensitivitySuccessiveOctaves { get; set; } = 0.9f;

	[JsonPropertyName("ErosionSlopeSensitivitySuccessiveOctaves_Description")]
	public string ErosionSlopeSensitivitySuccessiveOctavesDescription { get; } = "Based on the erosion slopes from all the previous octaves, how much erosion on the current octave should be allowed to go through.";

	public float RidgeMapSensitivityInitialOctave { get; set; } = 1f;

	[JsonPropertyName("RidgeMapSensitivityInitialOctave_Description")]
	public string RidgeMapSensitivityInitialOctaveDescription { get; } = "Based on the pre-erosion terrain slope, how much of the ridge shape/pattern should be allowed to go through on the first octave.";

	public float RidgeMapSensitivitySuccessiveOctaves { get; set; } = 0.9f;

	[JsonPropertyName("RidgeMapSensitivitySuccessiveOctaves_Description")]
	public string RidgeMapSensitivitySuccessiveOctavesDescription { get; } = "Based on the ridge patterns/shapes from all the previous octaves, how much of the ridge shape/pattern on the current octave should be allowed to go through.";

	public float ErosionBoundaryRoundingInitialOctave { get; set; } = 40f;

	[JsonPropertyName("ErosionBoundaryRoundingInitialOctave_Description")]
	public string ErosionBoundaryRoundingInitialOctaveDescription { get; } = "How rounded the boundary fade between flat (uneroded) and sloped (eroded) terrain is on the first octave.";

	public float ErosionBoundaryRoundingSuccessiveOctaves { get; set; } = 1f;

	[JsonPropertyName("ErosionBoundaryRoundingSuccessiveOctaves_Description")]
	public string ErosionBoundaryRoundingSuccessiveOctavesDescription { get; } = "Based on the uneroded/eroded landform boundry fade from all the previous octaves, how much this multiplier should shrink/grow the boundry fade effect on the current octave.<br>Haven't really seen a need to adjust this since the erosion fade between erodable and unerodable landforms has been subtle so far.<br>But if you somehow set up the erosion to a state where the boundry fade is obvious, use this to roughen up the transition.";

	public float ErosionWaveMinFrequency { get; set; } = 0.0001f;

	[JsonPropertyName("ErosionWaveMinFrequency_Description")]
	public string ErosionWaveMinFrequencyDescription { get; } = "Minimum frequency multiplier on the flattest terrain. Prevents stripes from widening infinitely.";

	public float FullErosionWaveFrequencyAtThisSteepness { get; set; } = 0.75f;

	[JsonPropertyName("FullErosionWaveFrequencyAtThisSteepness_Description")]
	public string FullErosionWaveFrequencyAtThisSteepnessDescription { get; } = "The slope magnitude at which erosion frequency is fully unaffected by the erosion fade out on flat slopes.";

	public float SteepnessEffectOnErosionWaveFrequency { get; set; } = 1f;

	[JsonPropertyName("SteepnessEffectOnErosionWaveFrequency_Description")]
	public string SteepnessEffectOnErosionWaveFrequencyDescription { get; } = "How much flat terrain slopes widen out the erosion waves, which effectively fades out the erosion effect.";

	public float GullyFadeOnFlatSlopes { get; set; } = 1f;

	[JsonPropertyName("GullyFadeOnFlatSlopes_Description")]
	public string GullyFadeOnFlatSlopesDescription { get; } = "How much gullies fade out on flat slopes. Doesn't affect ridges.";

	public float GullyFadeSlopeThreshold { get; set; } = 5f;

	[JsonPropertyName("GullyFadeSlopeThreshold_Description")]
	public string GullyFadeSlopeThresholdDescription { get; } = "The slope magnitude below which gullies start fading out.<br>Slopes steeper than this threshold get full gully detail.<br>Slopes flatter than this have their gullies progressively faded.";

	public float SteepSlopeFadeStart { get; set; } = 1.5f;

	[JsonPropertyName("SteepSlopeFadeStart_Description")]
	public string SteepSlopeFadeStartDescription { get; } = "The slope magnitude at which erosion starts fading out on steep terrain.<br>Slopes gentler than this get full erosion. Slopes steeper than this have erosion progressively reduced.";

	public float SteepSlopeFadeEnd { get; set; } = 3f;

	[JsonPropertyName("SteepSlopeFadeEnd_Description")]
	public string SteepSlopeFadeEndDescription { get; } = "The slope magnitude at which erosion is fully faded out on steep terrain.<br>Slopes steeper than this get no erosion at all.";

	public float RidgeRounding { get; set; } = 0.15f;

	[JsonPropertyName("RidgeRounding_Description")]
	public string RidgeRoundingDescription { get; } = "How much to round/soften the tops of ridges.<br>More means smoother/wider, less means sharper.";

	public float GullyRounding { get; set; } = 0.05f;

	[JsonPropertyName("GullyRounding_Description")]
	public string GullyRoundingDescription { get; } = "How much to round/soften the bottoms of gullies.<br>More means smoother/wider, less means sharper.";
}
