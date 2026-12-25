using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class ExtraFeaturesConfig
{
	public class CoastalErosionSlopeConfig
	{
		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "When enabled, the Coastal Erosion slope creates a large scale gradual terrain height transition from low coastal areas to higher inland areas.<br>This makes terrain near oceans lower, creating realistic coastal lowlands. Then it makes inland terrain higher, creating highlands and a subtle, realistic slope from the coastline towards inland.";

		public int BlurRadius { get; set; } = 31;

		[JsonPropertyName("BlurRadius_Description")]
		public string BlurRadiusDescription { get; } = "Blur radius for the coastal map.<br>A higher BlurRadius extends the effect further inland, creating smoother coastal-to-inland transitions.<br>The basegame ocean map blur radius is 5.";

		public float InlandMaxRaising { get; set; } = 4f;

		[JsonPropertyName("InlandMaxRaising_Description")]
		public string InlandMaxRaisingDescription { get; } = "Maximum height lift in blocks for inland terrain, outside of the coastal map's influence (far inland).<br>The lift fades to zero near and past coasts where the coastal map has full influence.";

		public float CoastalMaxLowering { get; set; } = 1f;

		[JsonPropertyName("CoastalMaxLowering_Description")]
		public string CoastalMaxLoweringDescription { get; } = "Maximum height lowering in blocks for coastal terrain near the ocean.<br>Combined with InlandMaxRaising, this creates coastal lowland/beach/marshy areas and higher inland areas.";

		public float CoastlinePercentile { get; set; } = 0.5f;

		[JsonPropertyName("CoastlinePercentile_Description")]
		public string CoastlinePercentileDescription { get; } = "The opacity percentile (0-1) where coastal terrain lowering starts lowering.<br>Above this percentile is full terrain lowering, below this and the terrain lowering fades to zero.<br>Set this higher than InlandLiftPercentile to create a beach/lowland zone with lowering but no lift.";

		public float InlandLiftPercentile { get; set; } = 0.2f;

		[JsonPropertyName("InlandLiftPercentile_Description")]
		public string InlandLiftPercentileDescription { get; } = "The opacity percentile (0-1) where inland terrain lift begins.<br>Above this percentile is no lift, below this the lift fades in towards it's full effect inland.<br>Set lower than CoastlinePercentile to create a beach/lowland zone between lowering and lifting.";

		public float SandThreshold { get; set; } = 0.15f;

		[JsonPropertyName("SandThreshold_Description")]
		public string SandThresholdDescription { get; } = "The opacity percentile (0-1) above which underwater areas get sand instead of muddy gravel.";
	}

	public class GroundwaterConfig
	{
		public bool Enabled { get; set; }

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Enables or disables the groundwater.<br>When disabled, breaking blocks in groundwater zones will not trigger water spawning and dripping walls.<br>Groundwater data is still generated in chunks, so you can enable this later and it will work with existing chunks.";

		public int MaxDepth { get; set; } = 5;

		[JsonPropertyName("MaxDepth_Description")]
		public string MaxDepthDescription { get; } = "Maximum depth of groundwater below the surface (excluding the first 3 blocks which never contain groundwater).<br>This is the maximum additional depth when flow is at or above the threshold.";

		public double FlowThreshold { get; set; } = 75.0;

		[JsonPropertyName("FlowThreshold_Description")]
		public string FlowThresholdDescription { get; } = "Flow value at which groundwater reaches maximum depth.<br>Areas with flow at or above this value will have full groundwater depth.<br>Lower flow values result in proportionally shallower groundwater zones.<br>If you change the number of waterflow iterations you'll need to adjust this accordingly";

		public int ConnectivityRadius { get; set; } = 6;

		[JsonPropertyName("ConnectivityRadius_Description")]
		public string ConnectivityRadiusDescription { get; } = "Horizontal radius with taxicab distance to search for connected porous blocks when validating walls for groundwater.<br>Only blocks at the same Y level are considered.";

		public int ConnectivityThreshold { get; set; } = 16;

		[JsonPropertyName("ConnectivityThreshold_Description")]
		public string ConnectivityThresholdDescription { get; } = "Minimum number of connected porous blocks (soil, gravel, or porous stone) required for a wall to be valid for groundwater seepage.<br>Walls with fewer connected blocks will not drip or spawn water.";

		public double DripTimeSeconds { get; set; } = 60.0;

		[JsonPropertyName("DripTimeSeconds_Description")]
		public string DripTimeSecondsDescription { get; } = "Time in seconds that the walls around a broken block within groundwater spends seeping water.<br>After this time, a full water block spawns and the seeping stops.";

		public double SeepIntervalSeconds { get; set; } = 5.0;

		[JsonPropertyName("SeepIntervalSeconds_Description")]
		public string SeepIntervalSecondsDescription { get; } = "Time in seconds between each finite water spawn at the broken position.<br>After the initial drip time completes, water will continue to spawn at this interval.";
	}

	public class StreamFishSpawnConfig
	{
		public float ChunkGenBaseSpawnChance { get; set; } = 0.00075f;

		[JsonPropertyName("ChunkGenBaseSpawnChance_Description")]
		public string ChunkGenBaseSpawnChanceDescription { get; } = "Base fish spawn chance per stream water block during world generation.";

		public float ChunkGenNarrowStreamBonus { get; set; } = 0.002f;

		[JsonPropertyName("ChunkGenNarrowStreamBonus_Description")]
		public string ChunkGenNarrowStreamBonusDescription { get; } = "Additional spawn chance bonus for narrow streams during world generation.<br>Narrow streams get the full bonus, wide streams get none.";

		public float RuntimeSpawnMultiplier { get; set; } = 3f;

		[JsonPropertyName("RuntimeSpawnMultiplier_Description")]
		public string RuntimeSpawnMultiplierDescription { get; } = "Multiplier for runtime fish spawning in streams compared to normal water.<br>1.0 means stream water spawns fish at the same rate as normal water.";

		public bool Enabled { get; set; } = true;

		[JsonPropertyName("Enabled_Description")]
		public string EnabledDescription { get; } = "Toggle for the spawning extra fish in streams.";
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Various less complicated features.";

	public CoastalErosionSlopeConfig CoastalErosionSlope { get; set; } = new CoastalErosionSlopeConfig
	{
		Enabled = false
	};

	[JsonPropertyName("CoastalErosionSlope_Description")]
	public string CoastalErosionSlopeDescription { get; } = "The Coastal Erosion slope creates a large scale slope from the coasts at sealevel to higher elevation inland areas. Makes the world tilted and curvy, helps streams go long with smooth elevation changes, and aims them inland away from the ocean.";

	public GroundwaterConfig Groundwater { get; set; } = new GroundwaterConfig();

	[JsonPropertyName("Groundwater_Description")]
	public string GroundwaterDescription { get; } = "The groundwater system creates seeping walls and water spawning when digging in areas with high water flow.";

	public StreamFishSpawnConfig StreamFishSpawn { get; set; } = new StreamFishSpawnConfig();

	[JsonPropertyName("StreamFishSpawn_Description")]
	public string StreamFishSpawnDescription { get; } = "Configuration for spawning extra fish in streams.";

	public bool StreamsMoveWaterWheels { get; set; } = true;

	[JsonPropertyName("StreamsMoveWaterWheels_Description")]
	public string StreamsMoveWaterWheelsDescription { get; } = "When enabled, stream water blocks count as flowing water for powering waterwheels.";

	public bool StreamWaterPowersWheelsLikeRapids { get; set; }

	[JsonPropertyName("StreamWaterPowersWheelsLikeRapids_Description")]
	public string StreamWaterPowersWheelsLikeRapidsDescription { get; } = "When false, the waterwheels have weak power on the sources/thin areas of streams, and have more power near the stream mouths/wide areas.<br>When this is true, all stream water powers wheels at the same power as rapids.<br>The rapids are still the best, by default they spawn on waterfalls (determined by another config).";
}
