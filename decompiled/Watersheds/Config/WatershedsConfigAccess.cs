using System;
using Vintagestory.API.Common;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.Config;

public class WatershedsConfigAccess
{
	private static volatile WatershedsConfigAccess _instance;

	public WatershedsModConfig watershedsModConfig;

	private const int BUILD_STREAM_GENERATION_BUFFER_BETWEEN_STREAMS = 2;

	public const int PRE_FLOW_STAGES = 2;

	public static WatershedsConfigAccess Instance
	{
		get
		{
			return _instance ?? throw new InvalidOperationException("Config was accessed before WatershedsConfigAccess was initialized or after it was disposed.");
		}
		set
		{
			_instance = value;
		}
	}

	public static WatershedsConfigAccess InstanceOrNull => _instance;

	public TerrainAnalysisConfig TerrainAnalysis { get; private set; }

	public FlowSimulationConfig FlowSimulation { get; private set; }

	public StreamGenerationConfig StreamGeneration { get; private set; }

	public StreamPathingConfig StreamPathing { get; private set; }

	public StreamNoiseAndCarvingConfig StreamNoiseAndCarving { get; private set; }

	public MeanderingConfig Meandering { get; private set; }

	public BraidedConfig Braided { get; private set; }

	public StreamTypeConfig StraightStream { get; private set; }

	public StreamTypeConfig MeanderingStream { get; private set; }

	public StreamTypeConfig BraidedStream { get; private set; }

	public ExtraFeaturesConfig StreambedFeatures { get; private set; }

	public StreamBankDecorationConfig StreambankVegetation { get; private set; }

	public StreamBedDecorationConfig StreambedDecoration { get; private set; }

	public StreamSoundConfig StreamSound { get; private set; }

	public RiversCompatibilityConfig RiversCompatibility { get; private set; }

	public RidgeGullyErosionFilterConfig RidgeGullyErosionFilter { get; private set; }

	public ErodableLandformsConfig ErodableLandforms { get; private set; }

	public CoastalErosionSlopeLandformBlacklistConfig CoastalErosionSlopeLandformBlacklist { get; private set; }

	public CalculatedCacheSizes CalculatedCacheSizes { get; private set; }

	public static int TERRAIN_SAMPLES_PER_CHUNK => Instance.TerrainAnalysis.TerrainSamplesPerChunk;

	public static float SMALL_CHUNK_ROUGHNESS_THRESHOLD => Instance.TerrainAnalysis.SmallChunkRoughnessThreshold;

	public static float LARGE_CHUNK_ROUGHNESS_THRESHOLD => Instance.TerrainAnalysis.LargeChunkRoughnessThreshold;

	public static float MASSIVE_CHUNK_ROUGHNESS_THRESHOLD => Instance.TerrainAnalysis.MassiveChunkRoughnessThreshold;

	public static int PRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS => WorkUnitConfigLock.Locked?.DrainSearchRadius ?? Instance.FlowSimulation.PressureTowardsDrainRadiusInChunks;

	public static double PEAK_ANGLE_PRESSURE_TOWARDS_DRAIN => Instance.FlowSimulation.PeakAnglePressureTowardsDrain;

	public static int DRAIN_CHUNK_DETECTION_SENSITIVITY => Instance.FlowSimulation.DrainChunkDetectionSensitivity;

	public static int DRAIN_AREA_RADIUS => Instance.FlowSimulation.DrainAreaRadius;

	public static int NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM => Instance.FlowSimulation.NumberOfDrainChunksWithinDrainAreaForStream;

	public static int MASSIVE_NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM => Instance.FlowSimulation.MassiveNumberOfDrainChunksWithinDrainAreaForStream;

	public static int FLOW_STAGE_ITERATIONS_PER_CHUNK => WorkUnitConfigLock.Locked?.FlowIterations ?? Instance.FlowSimulation.FlowStageIterationsPerChunk;

	public static float MINIMUM_SLOPE_MAGNITUDE_FOR_DIRECTIONAL_INFLOW => Instance.FlowSimulation.MinimumSlopeMagnitudeForDirectionalInflow;

	public static bool MASSIVE_STREAMS_ENABLED => WorkUnitConfigLock.Locked?.MassiveStreamsEnabled ?? InstanceOrNull?.StreamGeneration?.MassiveStreamsEnabled ?? true;

	public static int MAX_STREAM_LENGTH => WorkUnitConfigLock.Locked?.PathingIterations ?? Instance.StreamGeneration.MaxStreamLength;

	public static int SMALL_SCALE_MIN_STREAM_LENGTH => Instance.StreamGeneration.MinStreamLength;

	public static int LARGE_SCALE_MIN_STREAM_LENGTH => Instance.StreamGeneration.MinStreamLength;

	public static int MASSIVE_SCALE_MIN_STREAM_LENGTH => Instance.StreamGeneration.MinStreamLength;

	public static int STREAM_SCALING_ANCHOR_LENGTH => Instance.StreamGeneration.StreamScalingAnchorLength;

	public static float Tributary_MERGE_DOWNSTREAM_OFFSET_BLOCKS => Instance.StreamGeneration.Tributary.MergeDownstreamOffset;

	public static float TRIBUTARY_PARENT_PROXIMITY_THRESHOLD => Instance.StreamGeneration.Tributary.ParentProximityThreshold;

	public static float TRIBUTARY_MOUTH_FADE_OFFSET => Instance.StreamGeneration.Tributary.MouthFadeOffset;

	public static float TRIBUTARY_MOUTH_FADE_RADIUS => Instance.StreamGeneration.Tributary.MouthFadeRadius;

	public static float PATHING_AWAY_FROM_DRAIN_SCALAR => Instance.StreamPathing.PathingAwayFromDrainScalar;

	public static int PATHING_LOOKAHEAD_DEPTH => Instance.StreamPathing.PathingLookaheadDepth;

	public static int PATHING_LOOKAHEAD_BEAM_WIDTH => Instance.StreamPathing.PathingLookaheadBeamWidth;

	public static float MASSIVE_PATHING_DOWNHILL_STEP_TOLERANCE => 4f;

	public static int STREAM_CONFLICT_CHAIN_DEPTH => WorkUnitConfigLock.Locked?.ValidationRestarts ?? Instance.StreamPathing.StreamConflictChainDepth;

	public static int STREAM_TERRAIN_INFLUENCE_RADIUS => WorkUnitConfigLock.Locked?.StreamTerrainInfluenceRadius ?? Instance.StreamGeneration.StreamTerrainInfluenceRadius;

	public static int DRAIN_DETECTION_OCEAN_RADIUS_BLOCKS => Instance.StreamGeneration.OceanDrainDetectionRadius;

	public static float STREAM_DRAIN_FADE_OFFSET => Instance.StreamGeneration.DrainFade.DrainFadeOffset;

	public static float STREAM_DRAIN_FADE_RADIUS => Instance.StreamGeneration.DrainFade.DrainFadeRadius;

	public static float RIVER_CONNECTION_DOWNSTREAM_OFFSET => Instance.RiversCompatibility.RiverConnectionDownstreamOffset;

	public static float RIVER_DRAIN_FADE_OFFSET => Instance.RiversCompatibility.RiverDrainFadeOffset;

	public static float RIVER_DRAIN_FADE_RADIUS => Instance.RiversCompatibility.RiverDrainFadeRadius;

	public static float MIN_RIVER_WIDTH_FOR_STREAM_DRAIN => Instance.RiversCompatibility.MinRiverWidthForStreamDrain;

	public static bool ENABLE_STREAM_MOUND_CANYONING => Instance.StreamNoiseAndCarving.MoundCanyoning.Enabled;

	public static float STREAM_MOUND_CANYONING_STRENGTH => Instance.StreamNoiseAndCarving.MoundCanyoning.Strength;

	public static bool ENABLE_STREAM_LANDFORM_CANYONING => Instance.StreamNoiseAndCarving.LandformCanyoning.Enabled;

	public static float STREAM_LANDFORM_CANYONING_STRENGTH => Instance.StreamNoiseAndCarving.LandformCanyoning.Strength;

	public static float STREAM_LANDFORM_CANYONING_POWER => Instance.StreamNoiseAndCarving.LandformCanyoning.Power;

	public static bool USE_EXPONENTIAL_LANDFORM_CANYONING => Instance.StreamNoiseAndCarving.LandformCanyoning.UseExponential;

	public static bool ENABLE_STREAMBANK_HEIGHT_VARIATION => Instance.StreamNoiseAndCarving.StreambankHeightVariation.Enabled;

	public static float[] STREAMBANK_HEIGHT_FACTORS_AT_SOURCE => Instance.StreamNoiseAndCarving.StreambankHeightVariation.FactorsAtSource;

	public static float[] STREAMBANK_HEIGHT_FACTORS_AT_MOUTH => Instance.StreamNoiseAndCarving.StreambankHeightVariation.FactorsAtMouth;

	public static float MAX_STREAMBANK_HEIGHT_VARIATION => Instance.StreamNoiseAndCarving.StreambankHeightVariation.MaxVariation;

	public static bool ENABLE_CANYON_WALL_ROCKINESS => Instance.StreamNoiseAndCarving.CanyonRockiness.Enabled;

	public static float[] CANYON_ROCKINESS_FACTORS_AT_SOURCE => Instance.StreamNoiseAndCarving.CanyonRockiness.FactorsAtSource;

	public static float[] CANYON_ROCKINESS_FACTORS_AT_MOUTH => Instance.StreamNoiseAndCarving.CanyonRockiness.FactorsAtMouth;

	public static float MAX_CANYON_WALL_ROCKINESS => Instance.StreamNoiseAndCarving.CanyonRockiness.MaxRockiness;

	public static bool ENABLE_STREAMBED_HEIGHT_SMOOTHING => Instance.StreamNoiseAndCarving.StreambedSmoothing.Enabled;

	public static int STREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE => Instance.StreamNoiseAndCarving.StreambedSmoothing.LookaheadDistance;

	public static float STREAMBED_DEPTH_MULTIPLIER => Instance.StreamNoiseAndCarving.StreambedSmoothing.SlopeDepthScaling;

	public static float CURVE_POINT_SPACING => Instance.StreamGeneration.CurvePointSpacing;

	public static float MASSIVE_CURVE_POINT_SPACING_MULTIPLIER => 2f;

	public static int MEANDERING_ENABLED_CHANCE => Instance.Meandering.EnabledChance;

	public static int BRAIDED_STREAM_ENABLED_CHANCE => Instance.Braided.EnabledChance;

	public static int STRAIGHT_STREAM_MEANDER_ITERATIONS => 1;

	public static float MEANDERING_SINUOSITY_AT_SOURCE => Instance.Meandering.SinuosityAtSource;

	public static float MEANDERING_SINUOSITY_AT_ANCHOR => Instance.Meandering.SinuosityAtAnchor;

	public static bool MEANDERING_USE_CONSTANT_BELT_WIDTH_RATIO => true;

	public static float MEANDERING_BELT_WIDTH_TO_STREAM_WIDTH_RATIO => Instance.Meandering.BeltWidthToStreamWidthRatio;

	public static float MEANDERING_WAVELENGTH_MULTIPLIER_AT_SOURCE
	{
		get
		{
			if (!MEANDERING_USE_CONSTANT_BELT_WIDTH_RATIO)
			{
				return 6.6f;
			}
			return CalculateWavelengthMultiplierFromRatio(MEANDERING_SINUOSITY_AT_SOURCE, MEANDERING_BELT_WIDTH_TO_STREAM_WIDTH_RATIO);
		}
	}

	public static float MEANDERING_WAVELENGTH_MULTIPLIER_AT_ANCHOR
	{
		get
		{
			if (!MEANDERING_USE_CONSTANT_BELT_WIDTH_RATIO)
			{
				return 1.39f;
			}
			return CalculateWavelengthMultiplierFromRatio(MEANDERING_SINUOSITY_AT_ANCHOR, MEANDERING_BELT_WIDTH_TO_STREAM_WIDTH_RATIO);
		}
	}

	public static int MEANDERING_ITERATIONS => Instance.Meandering.MeanderIterations;

	public static float MEANDERING_MOUTH_FADE_DISTANCE_AT_ANCHOR => Instance.Meandering.MeanderFading.MouthDistanceAtAnchor;

	public static float MEANDERING_SOURCE_FADE_DISTANCE_AT_ANCHOR => Instance.Meandering.MeanderFading.SourceDistanceAtAnchor;

	public static float MEANDERING_OXBOW_PROXIMITY_THRESHOLD => Instance.Meandering.OxbowCutoff.ProximityThreshold;

	public static int MEANDERING_SMOOTHING_WINDOW_RADIUS => Instance.Meandering.CurvePointSmoothing.WindowRadius;

	public static float MEANDERING_SMOOTHING_STRENGTH => Instance.Meandering.CurvePointSmoothing.Strength;

	public static float MEANDERING_STEEP_TERRAIN_STRAIGHTENING_STRENGTH => Instance.Meandering.SteepTerrainStraightening.BlendStrength;

	public static float MEANDERING_STEEP_TERRAIN_STRAIGHTENING_HEIGHT_THRESHOLD => Instance.Meandering.SteepTerrainStraightening.HeightThreshold;

	public static int MEANDERING_STEEP_TERRAIN_STRAIGHTENING_SEARCH_RADIUS => Instance.Meandering.SteepTerrainStraightening.SearchRadius;

	public static float MEANDERING_MIN_WAVELENGTH_ARC_LENGTH_FRACTION_FOR_OXBOW_CUTOFF => Instance.Meandering.OxbowCutoff.MinWavelengthArcLengthFraction;

	public static int MEANDERING_MAX_OXBOW_CUT_ATTEMPTS => Instance.Meandering.OxbowCutoff.MaxCutAttempts;

	public static float MEANDERING_DRAIN_MIGRATE_RADIUS => Instance.Meandering.DrainMovement.DrainMigrateRadius;

	public static float MEANDERING_SLOWDOWN_INNER_MIGRATE_RADIUS_FRACTION => Instance.Meandering.DrainMovement.SlowdownInnerMigrateRadiusFraction;

	public static float MEANDERING_MOUTH_STRAIGHTENING_STRENGTH => Instance.Meandering.DrainMovement.MouthStraighteningStrength;

	public static int BRAIDED_STREAM_HISTORICAL_ITERATIONS => Instance.Braided.HistoricalIterations;

	public static float BRAIDED_STREAM_MIN_OPACITY => Instance.Braided.MinOpacity;

	public static float BRAIDED_STREAM_MAX_OPACITY => Instance.Braided.MaxOpacity;

	public static int BRAIDED_STREAM_CAPTURE_GAP => Instance.Braided.CaptureGap;

	public static int BRAIDED_MEANDERING_ITERATIONS => Instance.Braided.MeanderIterations;

	public static float BRAIDED_SINUOSITY_AT_SOURCE => Instance.Braided.SinuosityAtSource;

	public static float BRAIDED_SINUOSITY_AT_ANCHOR => Instance.Braided.SinuosityAtAnchor;

	public static bool BRAIDED_USE_CONSTANT_BELT_WIDTH_RATIO => Instance.Braided.UseConstantBeltWidthRatio;

	public static float BRAIDED_BELT_WIDTH_TO_STREAM_WIDTH_RATIO => Instance.Braided.BeltWidthToStreamWidthRatio;

	public static float BRAIDED_WAVELENGTH_MULTIPLIER_AT_SOURCE
	{
		get
		{
			if (!BRAIDED_USE_CONSTANT_BELT_WIDTH_RATIO)
			{
				return Instance.Braided.WavelengthMultiplierAtSource;
			}
			return CalculateWavelengthMultiplierFromRatio(BRAIDED_SINUOSITY_AT_SOURCE, BRAIDED_BELT_WIDTH_TO_STREAM_WIDTH_RATIO);
		}
	}

	public static float BRAIDED_WAVELENGTH_MULTIPLIER_AT_ANCHOR
	{
		get
		{
			if (!BRAIDED_USE_CONSTANT_BELT_WIDTH_RATIO)
			{
				return Instance.Braided.WavelengthMultiplierAtAnchor;
			}
			return CalculateWavelengthMultiplierFromRatio(BRAIDED_SINUOSITY_AT_ANCHOR, BRAIDED_BELT_WIDTH_TO_STREAM_WIDTH_RATIO);
		}
	}

	public static float BRAIDED_MOUTH_FADE_DISTANCE_AT_ANCHOR => Instance.Braided.MeanderFading.MouthDistanceAtAnchor;

	public static float BRAIDED_SOURCE_FADE_DISTANCE_AT_ANCHOR => Instance.Braided.MeanderFading.SourceDistanceAtAnchor;

	public static int BRAIDED_SMOOTHING_WINDOW_RADIUS => Instance.Braided.CurvePointSmoothing.WindowRadius;

	public static float BRAIDED_SMOOTHING_STRENGTH => Instance.Braided.CurvePointSmoothing.Strength;

	public static float BRAIDED_STEEP_TERRAIN_BLEND_STRENGTH => Instance.Braided.SteepTerrainStraightening.BlendStrength;

	public static float BRAIDED_STEEP_TERRAIN_HEIGHT_THRESHOLD => Instance.Braided.SteepTerrainStraightening.HeightThreshold;

	public static int BRAIDED_STEEP_TERRAIN_SEARCH_RADIUS => Instance.Braided.SteepTerrainStraightening.SearchRadius;

	public static float BRAIDED_OXBOW_PROXIMITY_THRESHOLD => Instance.Braided.OxbowCutoff.ProximityThreshold;

	public static float BRAIDED_MIN_WAVELENGTH_ARC_LENGTH_FRACTION_FOR_OXBOW_CUTOFF => Instance.Braided.OxbowCutoff.MinWavelengthArcLengthFraction;

	public static int BRAIDED_MAX_OXBOW_CUT_ATTEMPTS => Instance.Braided.OxbowCutoff.MaxCutAttempts;

	public static float BRAIDED_DRAIN_MIGRATE_RADIUS => Instance.Braided.DrainMovement.DrainMigrateRadius;

	public static float BRAIDED_SLOWDOWN_INNER_MIGRATE_RADIUS_FRACTION => Instance.Braided.DrainMovement.SlowdownInnerMigrateRadiusFraction;

	public static float BRAIDED_DISTRIBUTARY_FAN_STRENGTH => Instance.Braided.DrainMovement.DistributaryFanStrength;

	public static float BRAIDED_DISTRIBUTARY_FAN_DISTANCE => Instance.Braided.DrainMovement.DistributaryFanDistance;

	public static float BRAIDED_DISTRIBUTARY_SPREAD_AT_ANCHOR => Instance.Braided.DrainMovement.DistributarySpreadAtAnchor;

	public static float BRAIDED_MOUTH_STRAIGHTENING_STRENGTH => Instance.Braided.DrainMovement.MouthStraighteningStrength;

	public static float TARGET_BED_DEPTH_BELOW_SEA_LEVEL => Instance.StreamNoiseAndCarving.SeaLevelBedDepthCap.TargetBedDepthBelowSeaLevel;

	public static bool COASTAL_EROSION_SLOPE_ENABLED => Instance.StreambedFeatures.CoastalErosionSlope.Enabled;

	public static int COASTAL_EROSION_SLOPE_BLUR_RADIUS => Instance.StreambedFeatures.CoastalErosionSlope.BlurRadius;

	public static float COASTAL_EROSION_SLOPE_INLAND_MAX_RAISING => Instance.StreambedFeatures.CoastalErosionSlope.InlandMaxRaising;

	public static float COASTAL_EROSION_SLOPE_MAX_LOWERING => Instance.StreambedFeatures.CoastalErosionSlope.CoastalMaxLowering;

	public static float COASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE => Instance.StreambedFeatures.CoastalErosionSlope.CoastlinePercentile;

	public static float COASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE => Instance.StreambedFeatures.CoastalErosionSlope.InlandLiftPercentile;

	public static float COASTAL_EROSION_SLOPE_SAND_THRESHOLD => Instance.StreambedFeatures.CoastalErosionSlope.SandThreshold;

	public static bool GROUNDWATER_ENABLED => Instance.StreambedFeatures.Groundwater.Enabled;

	public static int GROUNDWATER_MAX_DEPTH => Instance.StreambedFeatures.Groundwater.MaxDepth;

	public static double GROUNDWATER_FLOW_THRESHOLD => Instance.StreambedFeatures.Groundwater.FlowThreshold;

	public static int GROUNDWATER_CONNECTIVITY_RADIUS => Instance.StreambedFeatures.Groundwater.ConnectivityRadius;

	public static int GROUNDWATER_CONNECTIVITY_THRESHOLD => Instance.StreambedFeatures.Groundwater.ConnectivityThreshold;

	public static double GROUNDWATER_DRIP_TIME_SECONDS => Instance.StreambedFeatures.Groundwater.DripTimeSeconds;

	public static double GROUNDWATER_SEEP_INTERVAL_SECONDS => Instance.StreambedFeatures.Groundwater.SeepIntervalSeconds;

	public static bool STREAM_FISH_SPAWN_ENABLED => Instance.StreambedFeatures.StreamFishSpawn.Enabled;

	public static float STREAM_FISH_CHUNKGEN_BASE_SPAWN_CHANCE => Instance.StreambedFeatures.StreamFishSpawn.ChunkGenBaseSpawnChance;

	public static float STREAM_FISH_CHUNKGEN_NARROW_STREAM_BONUS => Instance.StreambedFeatures.StreamFishSpawn.ChunkGenNarrowStreamBonus;

	public static float STREAM_FISH_RUNTIME_SPAWN_MULTIPLIER => Instance.StreambedFeatures.StreamFishSpawn.RuntimeSpawnMultiplier;

	public static bool STREAMS_MOVE_WATER_WHEELS => Instance.StreambedFeatures.StreamsMoveWaterWheels;

	public static bool STREAM_WATER_POWERS_WHEELS_LIKE_RAPIDS => Instance.StreambedFeatures.StreamWaterPowersWheelsLikeRapids;

	public static bool STREAMBANK_VEGETATION_ENABLED => Instance.StreambankVegetation.Enabled;

	public static int STREAMBANK_VEGETATION_MAX_HEIGHT_ABOVE_WATER => Instance.StreambankVegetation.MaxHeightAboveWater;

	public static bool STREAMBANK_FOREST_BOOST_ENABLED => Instance.StreambankVegetation.ForestMapBoostEnabled;

	public static float STREAMBANK_FOREST_BOOST_MULTIPLIER => Instance.StreambankVegetation.ForestMapBoostMultiplier;

	public static bool STREAMBANK_CATTAILS_ENABLED => Instance.StreambankVegetation.CattailsConfig.Enabled;

	public static float STREAMBANK_CATTAILS_MIN_TEMP => Instance.StreambankVegetation.CattailsConfig.MinTemperature;

	public static float STREAMBANK_CATTAILS_MAX_TEMP => Instance.StreambankVegetation.CattailsConfig.MaxTemperature;

	public static float STREAMBANK_CATTAILS_MIN_RAIN => Instance.StreambankVegetation.CattailsConfig.MinRainfall;

	public static float STREAMBANK_CATTAILS_MAX_RAIN => Instance.StreambankVegetation.CattailsConfig.MaxRainfall;

	public static float STREAMBANK_CATTAILS_WEIGHT => Instance.StreambankVegetation.CattailsConfig.SpawnWeight;

	public static int STREAMBANK_CATTAILS_MIN_PATCH_SIZE => Instance.StreambankVegetation.CattailsConfig.MinPatchSize;

	public static int STREAMBANK_CATTAILS_MAX_PATCH_SIZE => Instance.StreambankVegetation.CattailsConfig.MaxPatchSize;

	public static int STREAMBANK_CATTAILS_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.CattailsConfig.PatchSpreadRadius;

	public static int STREAMBANK_CATTAILS_MAX_UNDERWATER_DEPTH => Instance.StreambankVegetation.CattailsConfig.MaxUnderwaterDepth;

	public static bool STREAMBANK_PAPYRUS_ENABLED => Instance.StreambankVegetation.PapyrusConfig.Enabled;

	public static float STREAMBANK_PAPYRUS_MIN_TEMP => Instance.StreambankVegetation.PapyrusConfig.MinTemperature;

	public static float STREAMBANK_PAPYRUS_MAX_TEMP => Instance.StreambankVegetation.PapyrusConfig.MaxTemperature;

	public static float STREAMBANK_PAPYRUS_MIN_RAIN => Instance.StreambankVegetation.PapyrusConfig.MinRainfall;

	public static float STREAMBANK_PAPYRUS_MAX_RAIN => Instance.StreambankVegetation.PapyrusConfig.MaxRainfall;

	public static float STREAMBANK_PAPYRUS_WEIGHT => Instance.StreambankVegetation.PapyrusConfig.SpawnWeight;

	public static int STREAMBANK_PAPYRUS_MIN_PATCH_SIZE => Instance.StreambankVegetation.PapyrusConfig.MinPatchSize;

	public static int STREAMBANK_PAPYRUS_MAX_PATCH_SIZE => Instance.StreambankVegetation.PapyrusConfig.MaxPatchSize;

	public static int STREAMBANK_PAPYRUS_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.PapyrusConfig.PatchSpreadRadius;

	public static int STREAMBANK_PAPYRUS_MAX_UNDERWATER_DEPTH => Instance.StreambankVegetation.PapyrusConfig.MaxUnderwaterDepth;

	public static bool STREAMBANK_TULE_ENABLED => Instance.StreambankVegetation.TuleConfig.Enabled;

	public static float STREAMBANK_TULE_MIN_TEMP => Instance.StreambankVegetation.TuleConfig.MinTemperature;

	public static float STREAMBANK_TULE_MAX_TEMP => Instance.StreambankVegetation.TuleConfig.MaxTemperature;

	public static float STREAMBANK_TULE_MIN_RAIN => Instance.StreambankVegetation.TuleConfig.MinRainfall;

	public static float STREAMBANK_TULE_MAX_RAIN => Instance.StreambankVegetation.TuleConfig.MaxRainfall;

	public static float STREAMBANK_TULE_WEIGHT => Instance.StreambankVegetation.TuleConfig.SpawnWeight;

	public static int STREAMBANK_TULE_MIN_PATCH_SIZE => Instance.StreambankVegetation.TuleConfig.MinPatchSize;

	public static int STREAMBANK_TULE_MAX_PATCH_SIZE => Instance.StreambankVegetation.TuleConfig.MaxPatchSize;

	public static int STREAMBANK_TULE_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.TuleConfig.PatchSpreadRadius;

	public static int STREAMBANK_TULE_MAX_UNDERWATER_DEPTH => Instance.StreambankVegetation.TuleConfig.MaxUnderwaterDepth;

	public static bool STREAMBANK_BROWNSEDGE_ENABLED => Instance.StreambankVegetation.BrownSedgeConfig.Enabled;

	public static float STREAMBANK_BROWNSEDGE_MIN_TEMP => Instance.StreambankVegetation.BrownSedgeConfig.MinTemperature;

	public static float STREAMBANK_BROWNSEDGE_MAX_TEMP => Instance.StreambankVegetation.BrownSedgeConfig.MaxTemperature;

	public static float STREAMBANK_BROWNSEDGE_MIN_RAIN => Instance.StreambankVegetation.BrownSedgeConfig.MinRainfall;

	public static float STREAMBANK_BROWNSEDGE_MAX_RAIN => Instance.StreambankVegetation.BrownSedgeConfig.MaxRainfall;

	public static float STREAMBANK_BROWNSEDGE_WEIGHT => Instance.StreambankVegetation.BrownSedgeConfig.SpawnWeight;

	public static int STREAMBANK_BROWNSEDGE_MIN_PATCH_SIZE => Instance.StreambankVegetation.BrownSedgeConfig.MinPatchSize;

	public static int STREAMBANK_BROWNSEDGE_MAX_PATCH_SIZE => Instance.StreambankVegetation.BrownSedgeConfig.MaxPatchSize;

	public static int STREAMBANK_BROWNSEDGE_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.BrownSedgeConfig.PatchSpreadRadius;

	public static int STREAMBANK_BROWNSEDGE_MAX_UNDERWATER_DEPTH => Instance.StreambankVegetation.BrownSedgeConfig.MaxUnderwaterDepth;

	public static bool STREAMBANK_DRIFTWOOD_ENABLED => Instance.StreambankVegetation.DriftwoodConfig.Enabled;

	public static float STREAMBANK_DRIFTWOOD_WEIGHT => Instance.StreambankVegetation.DriftwoodConfig.SpawnWeight;

	public static int STREAMBANK_DRIFTWOOD_MIN_PATCH_SIZE => Instance.StreambankVegetation.DriftwoodConfig.MinPatchSize;

	public static int STREAMBANK_DRIFTWOOD_MAX_PATCH_SIZE => Instance.StreambankVegetation.DriftwoodConfig.MaxPatchSize;

	public static int STREAMBANK_DRIFTWOOD_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.DriftwoodConfig.PatchSpreadRadius;

	public static float STREAMBANK_DRIFTWOOD_MIN_TEMP => Instance.StreambankVegetation.DriftwoodConfig.MinTemperature;

	public static float STREAMBANK_DRIFTWOOD_MAX_TEMP => Instance.StreambankVegetation.DriftwoodConfig.MaxTemperature;

	public static float STREAMBANK_DRIFTWOOD_MIN_RAIN => Instance.StreambankVegetation.DriftwoodConfig.MinRainfall;

	public static float STREAMBANK_DRIFTWOOD_MAX_RAIN => Instance.StreambankVegetation.DriftwoodConfig.MaxRainfall;

	public static bool STREAMBANK_ROTTENLOG_ENABLED => Instance.StreambankVegetation.RottenLogConfig.Enabled;

	public static float STREAMBANK_ROTTENLOG_WEIGHT => Instance.StreambankVegetation.RottenLogConfig.SpawnWeight;

	public static int STREAMBANK_ROTTENLOG_MIN_PATCH_SIZE => Instance.StreambankVegetation.RottenLogConfig.MinPatchSize;

	public static int STREAMBANK_ROTTENLOG_MAX_PATCH_SIZE => Instance.StreambankVegetation.RottenLogConfig.MaxPatchSize;

	public static int STREAMBANK_ROTTENLOG_PATCH_SPREAD_RADIUS => Instance.StreambankVegetation.RottenLogConfig.PatchSpreadRadius;

	public static float STREAMBANK_ROTTENLOG_MIN_TEMP => Instance.StreambankVegetation.RottenLogConfig.MinTemperature;

	public static float STREAMBANK_ROTTENLOG_MAX_TEMP => Instance.StreambankVegetation.RottenLogConfig.MaxTemperature;

	public static float STREAMBANK_ROTTENLOG_MIN_RAIN => Instance.StreambankVegetation.RottenLogConfig.MinRainfall;

	public static float STREAMBANK_ROTTENLOG_MAX_RAIN => Instance.StreambankVegetation.RottenLogConfig.MaxRainfall;

	public static bool STREAMBED_DECORATION_ENABLED => Instance.StreambedDecoration.Enabled;

	public static int STREAMBED_MAX_HEIGHT_ABOVE_WATER => Instance.StreambedDecoration.MaxHeightAboveWater;

	public static bool STREAMBED_CLAY_ENABLED => Instance.StreambedDecoration.StreamBedClay.Enabled;

	public static float STREAMBED_CLAY_SPAWN_WEIGHT => Instance.StreambedDecoration.StreamBedClay.SpawnWeight;

	public static int STREAMBED_CLAY_MIN_RADIUS => Instance.StreambedDecoration.StreamBedClay.MinRadius;

	public static int STREAMBED_CLAY_MAX_RADIUS => Instance.StreambedDecoration.StreamBedClay.MaxRadius;

	public static int STREAMBED_CLAY_MIN_THICKNESS => Instance.StreambedDecoration.StreamBedClay.MinThickness;

	public static int STREAMBED_CLAY_MAX_THICKNESS => Instance.StreambedDecoration.StreamBedClay.MaxThickness;

	public static bool STREAMBED_BOULDERS_ENABLED => Instance.StreambedDecoration.BouldersConfig.Enabled;

	public static float STREAMBED_BOULDERS_WEIGHT => Instance.StreambedDecoration.BouldersConfig.SpawnWeight;

	public static int STREAMBED_BOULDERS_MIN_PATCH_SIZE => Instance.StreambedDecoration.BouldersConfig.MinPatchSize;

	public static int STREAMBED_BOULDERS_MAX_PATCH_SIZE => Instance.StreambedDecoration.BouldersConfig.MaxPatchSize;

	public static int STREAMBED_BOULDERS_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.BouldersConfig.PatchSpreadRadius;

	public static float STREAMBED_BOULDERS_MIN_TEMP => Instance.StreambedDecoration.BouldersConfig.MinTemperature;

	public static float STREAMBED_BOULDERS_MAX_TEMP => Instance.StreambedDecoration.BouldersConfig.MaxTemperature;

	public static float STREAMBED_BOULDERS_MIN_RAIN => Instance.StreambedDecoration.BouldersConfig.MinRainfall;

	public static float STREAMBED_BOULDERS_MAX_RAIN => Instance.StreambedDecoration.BouldersConfig.MaxRainfall;

	public static bool STREAMBED_STONES_ENABLED => Instance.StreambedDecoration.StonesConfig.Enabled;

	public static float STREAMBED_STONES_WEIGHT => Instance.StreambedDecoration.StonesConfig.SpawnWeight;

	public static int STREAMBED_STONES_MIN_PATCH_SIZE => Instance.StreambedDecoration.StonesConfig.MinPatchSize;

	public static int STREAMBED_STONES_MAX_PATCH_SIZE => Instance.StreambedDecoration.StonesConfig.MaxPatchSize;

	public static int STREAMBED_STONES_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.StonesConfig.PatchSpreadRadius;

	public static float STREAMBED_STONES_MIN_TEMP => Instance.StreambedDecoration.StonesConfig.MinTemperature;

	public static float STREAMBED_STONES_MAX_TEMP => Instance.StreambedDecoration.StonesConfig.MaxTemperature;

	public static float STREAMBED_STONES_MIN_RAIN => Instance.StreambedDecoration.StonesConfig.MinRainfall;

	public static float STREAMBED_STONES_MAX_RAIN => Instance.StreambedDecoration.StonesConfig.MaxRainfall;

	public static float STREAMBED_STONES_FLINT_CONVERSION_CHANCE => Instance.StreambedDecoration.StonesConfig.FlintConversionChance;

	public static bool STREAMBED_HORNWORT_ENABLED => Instance.StreambedDecoration.HornwortConfig.Enabled;

	public static float STREAMBED_HORNWORT_WEIGHT => Instance.StreambedDecoration.HornwortConfig.SpawnWeight;

	public static int STREAMBED_HORNWORT_MIN_PATCH_SIZE => Instance.StreambedDecoration.HornwortConfig.MinPatchSize;

	public static int STREAMBED_HORNWORT_MAX_PATCH_SIZE => Instance.StreambedDecoration.HornwortConfig.MaxPatchSize;

	public static int STREAMBED_HORNWORT_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.HornwortConfig.PatchSpreadRadius;

	public static float STREAMBED_HORNWORT_MIN_TEMP => Instance.StreambedDecoration.HornwortConfig.MinTemperature;

	public static float STREAMBED_HORNWORT_MAX_TEMP => Instance.StreambedDecoration.HornwortConfig.MaxTemperature;

	public static float STREAMBED_HORNWORT_MIN_RAIN => Instance.StreambedDecoration.HornwortConfig.MinRainfall;

	public static float STREAMBED_HORNWORT_MAX_RAIN => Instance.StreambedDecoration.HornwortConfig.MaxRainfall;

	public static int STREAMBED_HORNWORT_MIN_WATER_DEPTH => Instance.StreambedDecoration.HornwortConfig.MinWaterDepth;

	public static int STREAMBED_HORNWORT_MAX_WATER_DEPTH => Instance.StreambedDecoration.HornwortConfig.MaxWaterDepth;

	public static float STREAMBED_HORNWORT_AVG_HEIGHT => Instance.StreambedDecoration.HornwortConfig.AverageHeight;

	public static float STREAMBED_HORNWORT_HEIGHT_VAR => Instance.StreambedDecoration.HornwortConfig.HeightVariation;

	public static bool STREAMBED_NORTHERN_MILFOIL_ENABLED => Instance.StreambedDecoration.NorthernMilfoilConfig.Enabled;

	public static float STREAMBED_NORTHERN_MILFOIL_WEIGHT => Instance.StreambedDecoration.NorthernMilfoilConfig.SpawnWeight;

	public static int STREAMBED_NORTHERN_MILFOIL_MIN_PATCH_SIZE => Instance.StreambedDecoration.NorthernMilfoilConfig.MinPatchSize;

	public static int STREAMBED_NORTHERN_MILFOIL_MAX_PATCH_SIZE => Instance.StreambedDecoration.NorthernMilfoilConfig.MaxPatchSize;

	public static int STREAMBED_NORTHERN_MILFOIL_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.NorthernMilfoilConfig.PatchSpreadRadius;

	public static float STREAMBED_NORTHERN_MILFOIL_MIN_TEMP => Instance.StreambedDecoration.NorthernMilfoilConfig.MinTemperature;

	public static float STREAMBED_NORTHERN_MILFOIL_MAX_TEMP => Instance.StreambedDecoration.NorthernMilfoilConfig.MaxTemperature;

	public static float STREAMBED_NORTHERN_MILFOIL_MIN_RAIN => Instance.StreambedDecoration.NorthernMilfoilConfig.MinRainfall;

	public static float STREAMBED_NORTHERN_MILFOIL_MAX_RAIN => Instance.StreambedDecoration.NorthernMilfoilConfig.MaxRainfall;

	public static int STREAMBED_NORTHERN_MILFOIL_MIN_WATER_DEPTH => Instance.StreambedDecoration.NorthernMilfoilConfig.MinWaterDepth;

	public static int STREAMBED_NORTHERN_MILFOIL_MAX_WATER_DEPTH => Instance.StreambedDecoration.NorthernMilfoilConfig.MaxWaterDepth;

	public static float STREAMBED_NORTHERN_MILFOIL_AVG_HEIGHT => Instance.StreambedDecoration.NorthernMilfoilConfig.AverageHeight;

	public static float STREAMBED_NORTHERN_MILFOIL_HEIGHT_VAR => Instance.StreambedDecoration.NorthernMilfoilConfig.HeightVariation;

	public static bool STREAMBED_SPIKED_MILFOIL_ENABLED => Instance.StreambedDecoration.SpikedMilfoilConfig.Enabled;

	public static float STREAMBED_SPIKED_MILFOIL_WEIGHT => Instance.StreambedDecoration.SpikedMilfoilConfig.SpawnWeight;

	public static int STREAMBED_SPIKED_MILFOIL_MIN_PATCH_SIZE => Instance.StreambedDecoration.SpikedMilfoilConfig.MinPatchSize;

	public static int STREAMBED_SPIKED_MILFOIL_MAX_PATCH_SIZE => Instance.StreambedDecoration.SpikedMilfoilConfig.MaxPatchSize;

	public static int STREAMBED_SPIKED_MILFOIL_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.SpikedMilfoilConfig.PatchSpreadRadius;

	public static float STREAMBED_SPIKED_MILFOIL_MIN_TEMP => Instance.StreambedDecoration.SpikedMilfoilConfig.MinTemperature;

	public static float STREAMBED_SPIKED_MILFOIL_MAX_TEMP => Instance.StreambedDecoration.SpikedMilfoilConfig.MaxTemperature;

	public static float STREAMBED_SPIKED_MILFOIL_MIN_RAIN => Instance.StreambedDecoration.SpikedMilfoilConfig.MinRainfall;

	public static float STREAMBED_SPIKED_MILFOIL_MAX_RAIN => Instance.StreambedDecoration.SpikedMilfoilConfig.MaxRainfall;

	public static int STREAMBED_SPIKED_MILFOIL_MIN_WATER_DEPTH => Instance.StreambedDecoration.SpikedMilfoilConfig.MinWaterDepth;

	public static int STREAMBED_SPIKED_MILFOIL_MAX_WATER_DEPTH => Instance.StreambedDecoration.SpikedMilfoilConfig.MaxWaterDepth;

	public static float STREAMBED_SPIKED_MILFOIL_AVG_HEIGHT => Instance.StreambedDecoration.SpikedMilfoilConfig.AverageHeight;

	public static float STREAMBED_SPIKED_MILFOIL_HEIGHT_VAR => Instance.StreambedDecoration.SpikedMilfoilConfig.HeightVariation;

	public static bool STREAMBED_MUSKGRASS_ENABLED => Instance.StreambedDecoration.MuskgrassConfig.Enabled;

	public static float STREAMBED_MUSKGRASS_WEIGHT => Instance.StreambedDecoration.MuskgrassConfig.SpawnWeight;

	public static int STREAMBED_MUSKGRASS_MIN_PATCH_SIZE => Instance.StreambedDecoration.MuskgrassConfig.MinPatchSize;

	public static int STREAMBED_MUSKGRASS_MAX_PATCH_SIZE => Instance.StreambedDecoration.MuskgrassConfig.MaxPatchSize;

	public static int STREAMBED_MUSKGRASS_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.MuskgrassConfig.PatchSpreadRadius;

	public static float STREAMBED_MUSKGRASS_MIN_TEMP => Instance.StreambedDecoration.MuskgrassConfig.MinTemperature;

	public static float STREAMBED_MUSKGRASS_MAX_TEMP => Instance.StreambedDecoration.MuskgrassConfig.MaxTemperature;

	public static float STREAMBED_MUSKGRASS_MIN_RAIN => Instance.StreambedDecoration.MuskgrassConfig.MinRainfall;

	public static float STREAMBED_MUSKGRASS_MAX_RAIN => Instance.StreambedDecoration.MuskgrassConfig.MaxRainfall;

	public static int STREAMBED_MUSKGRASS_MIN_WATER_DEPTH => Instance.StreambedDecoration.MuskgrassConfig.MinWaterDepth;

	public static int STREAMBED_MUSKGRASS_MAX_WATER_DEPTH => Instance.StreambedDecoration.MuskgrassConfig.MaxWaterDepth;

	public static float STREAMBED_MUSKGRASS_AVG_HEIGHT => Instance.StreambedDecoration.MuskgrassConfig.AverageHeight;

	public static float STREAMBED_MUSKGRASS_HEIGHT_VAR => Instance.StreambedDecoration.MuskgrassConfig.HeightVariation;

	public static bool STREAMBED_FEATHER_MILFOIL_ENABLED => Instance.StreambedDecoration.FeatherMilfoilConfig.Enabled;

	public static float STREAMBED_FEATHER_MILFOIL_WEIGHT => Instance.StreambedDecoration.FeatherMilfoilConfig.SpawnWeight;

	public static int STREAMBED_FEATHER_MILFOIL_MIN_PATCH_SIZE => Instance.StreambedDecoration.FeatherMilfoilConfig.MinPatchSize;

	public static int STREAMBED_FEATHER_MILFOIL_MAX_PATCH_SIZE => Instance.StreambedDecoration.FeatherMilfoilConfig.MaxPatchSize;

	public static int STREAMBED_FEATHER_MILFOIL_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.FeatherMilfoilConfig.PatchSpreadRadius;

	public static float STREAMBED_FEATHER_MILFOIL_MIN_TEMP => Instance.StreambedDecoration.FeatherMilfoilConfig.MinTemperature;

	public static float STREAMBED_FEATHER_MILFOIL_MAX_TEMP => Instance.StreambedDecoration.FeatherMilfoilConfig.MaxTemperature;

	public static float STREAMBED_FEATHER_MILFOIL_MIN_RAIN => Instance.StreambedDecoration.FeatherMilfoilConfig.MinRainfall;

	public static float STREAMBED_FEATHER_MILFOIL_MAX_RAIN => Instance.StreambedDecoration.FeatherMilfoilConfig.MaxRainfall;

	public static int STREAMBED_FEATHER_MILFOIL_MIN_WATER_DEPTH => Instance.StreambedDecoration.FeatherMilfoilConfig.MinWaterDepth;

	public static int STREAMBED_FEATHER_MILFOIL_MAX_WATER_DEPTH => Instance.StreambedDecoration.FeatherMilfoilConfig.MaxWaterDepth;

	public static float STREAMBED_FEATHER_MILFOIL_AVG_HEIGHT => Instance.StreambedDecoration.FeatherMilfoilConfig.AverageHeight;

	public static float STREAMBED_FEATHER_MILFOIL_HEIGHT_VAR => Instance.StreambedDecoration.FeatherMilfoilConfig.HeightVariation;

	public static bool STREAMBED_WATER_CROWFOOT_ENABLED => Instance.StreambedDecoration.WaterCrowfootConfig.Enabled;

	public static float STREAMBED_WATER_CROWFOOT_WEIGHT => Instance.StreambedDecoration.WaterCrowfootConfig.SpawnWeight;

	public static int STREAMBED_WATER_CROWFOOT_MIN_PATCH_SIZE => Instance.StreambedDecoration.WaterCrowfootConfig.MinPatchSize;

	public static int STREAMBED_WATER_CROWFOOT_MAX_PATCH_SIZE => Instance.StreambedDecoration.WaterCrowfootConfig.MaxPatchSize;

	public static int STREAMBED_WATER_CROWFOOT_PATCH_SPREAD_RADIUS => Instance.StreambedDecoration.WaterCrowfootConfig.PatchSpreadRadius;

	public static float STREAMBED_WATER_CROWFOOT_MIN_TEMP => Instance.StreambedDecoration.WaterCrowfootConfig.MinTemperature;

	public static float STREAMBED_WATER_CROWFOOT_MAX_TEMP => Instance.StreambedDecoration.WaterCrowfootConfig.MaxTemperature;

	public static float STREAMBED_WATER_CROWFOOT_MIN_RAIN => Instance.StreambedDecoration.WaterCrowfootConfig.MinRainfall;

	public static float STREAMBED_WATER_CROWFOOT_MAX_RAIN => Instance.StreambedDecoration.WaterCrowfootConfig.MaxRainfall;

	public static int STREAMBED_WATER_CROWFOOT_MIN_WATER_DEPTH => Instance.StreambedDecoration.WaterCrowfootConfig.MinWaterDepth;

	public static int STREAMBED_WATER_CROWFOOT_MAX_WATER_DEPTH => Instance.StreambedDecoration.WaterCrowfootConfig.MaxWaterDepth;

	public static float STREAMBED_WATER_CROWFOOT_AVG_HEIGHT => Instance.StreambedDecoration.WaterCrowfootConfig.AverageHeight;

	public static float STREAMBED_WATER_CROWFOOT_HEIGHT_VAR => Instance.StreambedDecoration.WaterCrowfootConfig.HeightVariation;

	public static float STREAM_SOUND_MAX_VOLUME => Instance.StreamSound.MaxVolume;

	public static bool STREAM_SOUND_USE_CUSTOM_SOUND => Instance.StreamSound.EnableCustomStreamSound;

	public static int STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL => 2;

	public static int DRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD => 254;

	public static int FINAL_WATERFLOW_STAGE_INDEX => 2 + FLOW_STAGE_ITERATIONS_PER_CHUNK - 1;

	public static int MAIN_STREAM_PATH_ITERATION_DISTANCE => MAX_STREAM_LENGTH;

	public static int STREAM_GENERATION_BUFFER_BETWEEN_STREAMS => WorkUnitConfigLock.Locked?.BufferBetweenStreams ?? 2;

	public static int STREAM_MAP_SIZE_MULTIPLIER => 2;

	public static int STREAM_MOUND_CANYONING_FADE_END => 40;

	public static int DEBUG_MAP_RESOLUTION_IN_PIXELS => 1024;

	public static int DEBUG_MAP_VECTOR_GRID_SIZE => 21;

	public static int STORY_STRUCTURE_COASTAL_SAMPLE_DISTANCE => 37;

	public static int STORY_STRUCTURE_COASTAL_FADE_RADIUS => 40;

	public static int MEMORY_BUDGET_MB => 0;

	public static int STREAM_MAP_FLOOR_PER_SCALE => 8;

	public static int CHUNK_TYPE_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.ChunkTypeCacheLimit;

	public static int CHUNK_NEIGHBOUR_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.ChunkNeighbourCacheLimit;

	public static int DRAIN_AREA_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.DrainAreaCacheLimit;

	public static int APRON_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.ApronCacheLimit;

	public static int STREAM_DRAIN_INFO_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.StreamDrainInfoCacheLimit;

	public static int STREAM_INFLUENCE_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.StreamInfluenceCacheLimit;

	public static int STREAM_MAP_SAMPLE_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.StreamMapSampleCacheLimit;

	public static int STREAM_MAP_BANK_POINTS_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.StreamMapBankPointsCacheLimit;

	public static int REGION_MAP_MASTER_CACHE_SIZE_LIMIT => Instance.CalculatedCacheSizes.RegionMapMasterCacheLimit;

	public static int SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS => 12;

	public static int SPECULATIVE_PRODUCE_INTERVAL_MS => 250;

	public static int SPECULATIVE_TARGETS_PER_PRODUCE => 32;

	public static float SPECULATIVE_DRIFT_FORWARD_CONE_DEGREES => 100f;

	public static int EXTRA_KEEP_RADIUS_IN_MASSIVE_CHUNKS => 2;

	public static int WAVEFRONT_RETIREMENT_PERIOD_MS => 30000;

	public static int IDLE_FLUSH_AFTER_MS => 120000;

	public static bool SLOW_GENERATION_WHEN_MEMORY_IS_TIGHT => true;

	public static int MEMORY_TIGHT_HEADROOM_MB => 4096;

	public static int MEMORY_CRITICAL_HEADROOM_MB => 2048;

	public static int MIN_WORKERS_WHEN_MEMORY_IS_CRITICAL => -1;

	public static bool EROSION_ENABLED => Instance.RidgeGullyErosionFilter.Enabled;

	public static float EROSION_STRENGTH => Instance.RidgeGullyErosionFilter.Strength;

	public static TerrainChunkSize EROSION_SLOPE_RESOLUTION => (TerrainChunkSize)Instance.RidgeGullyErosionFilter.SlopeResolution;

	public static float EROSION_CELL_FREQUENCY => Instance.RidgeGullyErosionFilter.CellFrequency;

	public static int EROSION_OCTAVE_COUNT => Instance.RidgeGullyErosionFilter.OctaveCount;

	public static float EROSION_DETAIL => Instance.RidgeGullyErosionFilter.Detail;

	public static float EROSION_LACUNARITY => Instance.RidgeGullyErosionFilter.Lacunarity;

	public static float EROSION_BRANCH_STRENGTH => Instance.RidgeGullyErosionFilter.BranchStrength;

	public static float EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE => Instance.RidgeGullyErosionFilter.ErosionSlopeSensitivityInitialOctave;

	public static float EROSION_SLOPE_SENSITIVITY_SUCCESSIVE_OCTAVES => Instance.RidgeGullyErosionFilter.ErosionSlopeSensitivitySuccessiveOctaves;

	public static float RIDGE_MAP_SENSITIVITY_INITIAL_OCTAVE => Instance.RidgeGullyErosionFilter.RidgeMapSensitivityInitialOctave;

	public static float RIDGE_MAP_SENSITIVITY_SUCCESSIVE_OCTAVES => Instance.RidgeGullyErosionFilter.RidgeMapSensitivitySuccessiveOctaves;

	public static float EROSION_BOUNDARY_ROUNDING_INITIAL_OCTAVE => Instance.RidgeGullyErosionFilter.ErosionBoundaryRoundingInitialOctave;

	public static float EROSION_BOUNDARY_ROUNDING_SUCCESSIVE_OCTAVES => Instance.RidgeGullyErosionFilter.ErosionBoundaryRoundingSuccessiveOctaves;

	public static float EROSION_WAVE_MIN_FREQUENCY => Instance.RidgeGullyErosionFilter.ErosionWaveMinFrequency;

	public static float FULL_EROSION_WAVE_FREQUENCY_AT_THIS_STEEPNESS => Instance.RidgeGullyErosionFilter.FullErosionWaveFrequencyAtThisSteepness;

	public static float STEEPNESS_EFFECT_ON_EROSION_WAVE_FREQUENCY => Instance.RidgeGullyErosionFilter.SteepnessEffectOnErosionWaveFrequency;

	public static float GULLY_FADE_ON_FLAT_SLOPES => Instance.RidgeGullyErosionFilter.GullyFadeOnFlatSlopes;

	public static float GULLY_FADE_SLOPE_THRESHOLD => Instance.RidgeGullyErosionFilter.GullyFadeSlopeThreshold;

	public static float STEEP_SLOPE_FADE_START => Instance.RidgeGullyErosionFilter.SteepSlopeFadeStart;

	public static float STEEP_SLOPE_FADE_END => Instance.RidgeGullyErosionFilter.SteepSlopeFadeEnd;

	public static float EROSION_RIDGE_ROUNDING => Instance.RidgeGullyErosionFilter.RidgeRounding;

	public static float EROSION_GULLY_ROUNDING => Instance.RidgeGullyErosionFilter.GullyRounding;

	public WatershedsConfigAccess(ICoreAPI api)
	{
		AssignDomainConfigs(WatershedsModConfig.Load(api));
		Instance = this;
		RecalculateCacheSizes();
	}

	public void RecalculateCacheSizes()
	{
		CalculatedCacheSizes = CacheSizeCalculator.Calculate(MAX_STREAM_LENGTH, STREAM_MAP_SIZE_MULTIPLIER, STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL, STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL, STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL, WorkUnitDefinitions.ValidationDependencyRadius, STREAM_MAP_FLOOR_PER_SCALE, MEMORY_BUDGET_MB);
	}

	public WatershedsConfigAccess(WatershedsModConfig config)
	{
		AssignDomainConfigs(config);
		CalculatedCacheSizes = default;
		Instance = this;
	}

	private void AssignDomainConfigs(WatershedsModConfig config)
	{
		watershedsModConfig = config;
		TerrainAnalysis = watershedsModConfig.TerrainAnalysis;
		FlowSimulation = watershedsModConfig.FlowSimulation;
		StreamGeneration = watershedsModConfig.StreamGeneration;
		StreamPathing = watershedsModConfig.StreamPathing;
		StreamNoiseAndCarving = watershedsModConfig.StreamNoiseAndCarving;
		Meandering = watershedsModConfig.Meandering;
		Braided = watershedsModConfig.Braided;
		StraightStream = watershedsModConfig.StraightStream;
		MeanderingStream = watershedsModConfig.MeanderingStream;
		BraidedStream = watershedsModConfig.BraidedStream;
		StreambedFeatures = watershedsModConfig.StreamBedBlockFeatures;
		StreambankVegetation = watershedsModConfig.StreamBankDecoration;
		StreambedDecoration = watershedsModConfig.StreambedDecoration;
		StreamSound = watershedsModConfig.StreamSound;
		RiversCompatibility = watershedsModConfig.RiversCompatibility;
		RidgeGullyErosionFilter = watershedsModConfig.RidgeGullyErosionFilter;
		ErodableLandforms = watershedsModConfig.ErodableLandforms;
		CoastalErosionSlopeLandformBlacklist = watershedsModConfig.CoastalErosionSlopeLandformBlacklist;
	}

	public static void InitializeStandalone()
	{
		new WatershedsConfigAccess(new WatershedsModConfig());
	}

	public static WorkUnitDefiningValues ReadWorkUnitDefiningFromConfigFiles()
	{
		return new WorkUnitDefiningValues(Instance.FlowSimulation.FlowStageIterationsPerChunk, Instance.StreamGeneration.MaxStreamLength, Instance.StreamPathing.StreamConflictChainDepth, Instance.FlowSimulation.PressureTowardsDrainRadiusInChunks, Instance.StreamGeneration.StreamTerrainInfluenceRadius, 2, Instance.StreamGeneration.MassiveStreamsEnabled);
	}

	public static int MinStreamLengthForScale(ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => SMALL_SCALE_MIN_STREAM_LENGTH, 
			ChunkScale.Large => LARGE_SCALE_MIN_STREAM_LENGTH, 
			ChunkScale.Massive => MASSIVE_SCALE_MIN_STREAM_LENGTH, 
			_ => throw new ArgumentOutOfRangeException("scale", scale, "Unmapped scale"), 
		};
	}

	public static float STREAM_TERRAIN_INFLUENCE_AT_ANCHOR(StreamType type)
	{
		return 1f;
	}

	public static float STREAM_TERRAIN_INFLUENCE_AT_SOURCE(StreamType type)
	{
		return 1f;
	}

	public static float ENVELOPE_CARVE_UPSTREAM_OFFSET(StreamType type)
	{
		return 10f;
	}

	public static float ENVELOPE_CARVE_EDGE_DELAY(StreamType type)
	{
		return 10f;
	}

	public static float ENVELOPE_CARVE_MAX_TRENCH_DEPTH(StreamType type)
	{
		return 3f;
	}

	public static bool BEND_POOL_ENABLED(StreamType type)
	{
		return true;
	}

	public static float BEND_POOL_MAX_DEPTH_BOOST(StreamType type)
	{
		return 5f;
	}

	public static float BEND_POOL_WINDOW_WIDTHS(StreamType type)
	{
		return 3f;
	}

	public static float BEND_POOL_RADIUS_IN_WIDTHS_ONSET(StreamType type)
	{
		return 5f;
	}

	public static float BEND_POOL_RADIUS_IN_WIDTHS_FULL(StreamType type)
	{
		return 9f;
	}

	public static float BEND_POOL_SMOOTHING_WIDTHS(StreamType type)
	{
		return 3f;
	}

	public static bool BEND_WIDENING_ENABLED(StreamType type)
	{
		return true;
	}

	public static float BEND_WIDENING_MAX_BED_WIDTH_BOOST_RATIO(StreamType type)
	{
		return 1f;
	}

	public static bool IsMeanderingEnabled(int drainX, int drainZ)
	{
		int mEANDERING_ENABLED_CHANCE = MEANDERING_ENABLED_CHANCE;
		if (mEANDERING_ENABLED_CHANCE >= 100)
		{
			return true;
		}
		if (mEANDERING_ENABLED_CHANCE <= 0)
		{
			return false;
		}
		int num = Math.Abs((drainX * 31 + drainZ) % 100);
		return num < mEANDERING_ENABLED_CHANCE;
	}

	public static bool IsBraidedStreamEnabled(int drainX, int drainZ)
	{
		int bRAIDED_STREAM_ENABLED_CHANCE = BRAIDED_STREAM_ENABLED_CHANCE;
		if (bRAIDED_STREAM_ENABLED_CHANCE >= 100)
		{
			return true;
		}
		if (bRAIDED_STREAM_ENABLED_CHANCE <= 0)
		{
			return false;
		}
		int num = Math.Abs((drainX * 37 + drainZ) % 100);
		return num < bRAIDED_STREAM_ENABLED_CHANCE;
	}

	public static bool IsMeanderDirectionFlipped(int drainX, int drainZ)
	{
		int num = Math.Abs((drainX * 41 + drainZ) % 2);
		return num == 1;
	}

	public static StreamType ResolveStreamType(int drainX, int drainZ)
	{
		if (!IsMeanderingEnabled(drainX, drainZ))
		{
			return StreamType.Straight;
		}
		if (!IsBraidedStreamEnabled(drainX, drainZ))
		{
			return StreamType.Meandering;
		}
		return StreamType.Braided;
	}

	public StreamTypeConfig ForType(StreamType type)
	{
		return type switch
		{
			StreamType.Straight => StraightStream, 
			StreamType.Braided => BraidedStream, 
			_ => MeanderingStream, 
		};
	}

	public static float STREAM_BED_WIDTH_AT_ANCHOR(StreamType type)
	{
		return Instance.ForType(type).Dimensions.StreamBedWidthAtAnchor;
	}

	public static float STREAM_BANK_WIDTH_AT_ANCHOR(StreamType type)
	{
		return Instance.ForType(type).Dimensions.StreamBankWidthAtAnchor;
	}

	public static float STREAM_VALLEY_WIDTH_AT_ANCHOR(StreamType type)
	{
		return Instance.ForType(type).Dimensions.StreamValleyWidthAtAnchor;
	}

	public static float STREAM_MINIMUM_BED_WIDTH(StreamType type)
	{
		return Instance.ForType(type).Dimensions.MinimumBedWidth;
	}

	public static float STREAM_MINIMUM_BANK_WIDTH(StreamType type)
	{
		return Instance.ForType(type).Dimensions.MinimumBankWidth;
	}

	public static float STREAMBED_MAXIMUM_DEPTH(StreamType type)
	{
		return Instance.ForType(type).Dimensions.BedLowestDepth;
	}

	public static float STREAMBANK_MAXIMUM_DEPTH(StreamType type)
	{
		return Instance.ForType(type).Dimensions.BankLowestDepth;
	}

	public static float STREAMVALLEY_MAXIMUM_DEPTH(StreamType type)
	{
		return Instance.ForType(type).Dimensions.ValleyLowestDepth;
	}

	public static int WATER_BELOW_STREAM_BED(StreamType type)
	{
		return 6;
	}

	public static int WATER_ABOVE_STREAM_BED_MAXIMUM(StreamType type)
	{
		return 30;
	}

	public static float PERCENT_OF_STREAM_BED_AS_CORE_AREA(StreamType type)
	{
		return Instance.ForType(type).Water.PercentOfStreamBedAsCoreArea;
	}

	public static int CORE_AREA_WATER_ABOVE_WATER_SURFACE()
	{
		return 2;
	}

	public static int STREAM_SOIL_BLOCKS_ABOVE_WATER_SURFACE()
	{
		return 4;
	}

	public static float STREAMBED_WATER_PLACEMENT_THRESHOLD(StreamType type)
	{
		return Instance.ForType(type).Water.StreamBedWaterPlacementThreshold;
	}

	public static float STREAMBED_BLOCK_PLACEMENT_THRESHOLD(StreamType type)
	{
		return Instance.ForType(type).Water.StreamBedBlockPlacementThreshold;
	}

	public static int WATER_FORWARD_OFFSET(StreamType type)
	{
		return Instance.ForType(type).Water.WaterForwardOffset;
	}

	public static bool USE_RAPIDS_AT_STREAM_EDGES(StreamType type)
	{
		return Instance.ForType(type).Water.RapidsAtStreamEdges.Enabled;
	}

	public static float RAPIDS_STEEPNESS_THRESHOLD(StreamType type)
	{
		return Instance.ForType(type).Water.RapidsAtStreamEdges.SteepnessThreshold;
	}

	public static int RAPIDS_STEEPNESS_SEARCH_RADIUS(StreamType type)
	{
		return Instance.ForType(type).Water.RapidsAtStreamEdges.SteepnessSearchRadius;
	}

	public static bool STREAM_WATER_PUSH_ENABLED(StreamType type)
	{
		return Instance.ForType(type).Water.StreamWaterPush.Enabled;
	}

	public static float STREAM_WATER_PUSH_MAGNITUDE(StreamType type)
	{
		return Instance.ForType(type).Water.StreamWaterPush.PushMagnitude;
	}

	public static int STREAM_WATER_PUSH_DOWNSTREAM_SAMPLE_DISTANCE(StreamType type)
	{
		return Instance.ForType(type).Water.StreamWaterPush.DownstreamSampleDistance;
	}

	public static int STREAM_WATER_PUSH_UPSTREAM_SAMPLE_DISTANCE(StreamType type)
	{
		return Instance.ForType(type).Water.StreamWaterPush.UpstreamSampleDistance;
	}

	public static float STREAM_WATER_PUSH_BANK_SPEED_FACTOR(StreamType type)
	{
		return Instance.ForType(type).Water.StreamWaterPush.BankSpeedFactor;
	}

	public static float UPSTREAM_BANK_HEIGHT_SAMPLE_INTERVAL_BLOCKS(StreamType type)
	{
		return 3f;
	}

	public static int BANK_TO_WATER_SURFACE_GAP(StreamType type)
	{
		return Instance.ForType(type).Water.BankToWaterSurfaceGap;
	}

	public static float CalculateWavelengthMultiplierFromRatio(float sinuosity, float targetRatio)
	{
		float num = (sinuosity - 1.07f) / 0.48f;
		if (num <= 0.001f)
		{
			return 20f;
		}
		return targetRatio * (float)Math.PI / num;
	}
}
