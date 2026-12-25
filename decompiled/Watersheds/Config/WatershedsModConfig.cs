using System;
using System.Linq;
using Vintagestory.API.Common;

namespace Watersheds.Config;

public class WatershedsModConfig
{
	public TerrainAnalysisConfig TerrainAnalysis { get; set; } = new TerrainAnalysisConfig();

	public FlowSimulationConfig FlowSimulation { get; set; } = new FlowSimulationConfig();

	public StreamGenerationConfig StreamGeneration { get; set; } = new StreamGenerationConfig();

	public StreamPathingConfig StreamPathing { get; set; } = new StreamPathingConfig();

	public StreamNoiseAndCarvingConfig StreamNoiseAndCarving { get; set; } = new StreamNoiseAndCarvingConfig();

	public MeanderingConfig Meandering { get; set; } = new MeanderingConfig();

	public BraidedConfig Braided { get; set; } = new BraidedConfig();

	public StreamTypeConfig StraightStream { get; set; } = new StreamTypeConfig
	{
		Dimensions = StreamTypeSpecificDefaults.Dimensions(StreamType.Straight)
	};

	public StreamTypeConfig MeanderingStream { get; set; } = new StreamTypeConfig
	{
		Dimensions = StreamTypeSpecificDefaults.Dimensions(StreamType.Meandering)
	};

	public StreamTypeConfig BraidedStream { get; set; } = new StreamTypeConfig
	{
		Dimensions = StreamTypeSpecificDefaults.Dimensions(StreamType.Braided)
	};

	public ExtraFeaturesConfig StreamBedBlockFeatures { get; set; } = new ExtraFeaturesConfig();

	public StreamBankDecorationConfig StreamBankDecoration { get; set; } = new StreamBankDecorationConfig();

	public StreamBedDecorationConfig StreambedDecoration { get; set; } = new StreamBedDecorationConfig();

	public StreamSoundConfig StreamSound { get; set; } = new StreamSoundConfig();

	public RiversCompatibilityConfig RiversCompatibility { get; set; } = new RiversCompatibilityConfig();

	public RidgeGullyErosionFilterConfig RidgeGullyErosionFilter { get; set; } = new RidgeGullyErosionFilterConfig();

	public ErodableLandformsConfig ErodableLandforms { get; set; } = new ErodableLandformsConfig();

	public CoastalErosionSlopeLandformBlacklistConfig CoastalErosionSlopeLandformBlacklist { get; set; } = new CoastalErosionSlopeLandformBlacklistConfig();

	public static WatershedsModConfig Load(ICoreAPI api)
	{
		WatershedsModConfig watershedsModConfig = new WatershedsModConfig
		{
			TerrainAnalysis = LoadOrCreateConfig<TerrainAnalysisConfig>(api, "Watersheds/TerrainAnalysisConfig.json"),
			FlowSimulation = LoadOrCreateConfig<FlowSimulationConfig>(api, "Watersheds/FlowSimulationConfig.json"),
			StreamGeneration = LoadOrCreateConfig<StreamGenerationConfig>(api, "Watersheds/StreamGenerationConfig.json"),
			StreamPathing = LoadOrCreateConfig<StreamPathingConfig>(api, "Watersheds/StreamPathingConfig.json"),
			StreamNoiseAndCarving = LoadOrCreateConfig<StreamNoiseAndCarvingConfig>(api, "Watersheds/StreamNoiseAndCarvingConfig.json"),
			Meandering = LoadOrCreateConfig<MeanderingConfig>(api, "Watersheds/Meandering/MeanderingConfig.json"),
			Braided = LoadOrCreateConfig<BraidedConfig>(api, "Watersheds/Braided/BraidedConfig.json"),
			StraightStream = new StreamTypeConfig
			{
				Dimensions = LoadOrCreateConfig(api, "Watersheds/Straight/StreamDimensionsConfig.json", () => StreamTypeSpecificDefaults.Dimensions(StreamType.Straight)),
				Water = LoadOrCreateConfig<StreamWaterConfig>(api, "Watersheds/Straight/StreamWaterConfig.json")
			},
			MeanderingStream = new StreamTypeConfig
			{
				Dimensions = LoadOrCreateConfig(api, "Watersheds/Meandering/StreamDimensionsConfig.json", () => StreamTypeSpecificDefaults.Dimensions(StreamType.Meandering)),
				Water = LoadOrCreateConfig<StreamWaterConfig>(api, "Watersheds/Meandering/StreamWaterConfig.json")
			},
			BraidedStream = new StreamTypeConfig
			{
				Dimensions = LoadOrCreateConfig(api, "Watersheds/Braided/StreamDimensionsConfig.json", () => StreamTypeSpecificDefaults.Dimensions(StreamType.Braided)),
				Water = LoadOrCreateConfig<StreamWaterConfig>(api, "Watersheds/Braided/StreamWaterConfig.json")
			},
			StreamBedBlockFeatures = LoadOrCreateConfig<ExtraFeaturesConfig>(api, "Watersheds/ExtraFeaturesConfig.json"),
			StreamBankDecoration = LoadOrCreateConfig<StreamBankDecorationConfig>(api, "Watersheds/StreamBankDecorationConfig.json"),
			StreambedDecoration = LoadOrCreateConfig<StreamBedDecorationConfig>(api, "Watersheds/StreambedDecorationConfig.json"),
			StreamSound = LoadOrCreateConfig<StreamSoundConfig>(api, "Watersheds/StreamSoundConfig.json"),
			RiversCompatibility = LoadOrCreateConfig<RiversCompatibilityConfig>(api, "Watersheds/RiversCompatibilityConfig.json"),
			RidgeGullyErosionFilter = LoadOrCreateConfig<RidgeGullyErosionFilterConfig>(api, "Watersheds/RidgeGullyErosionFilterConfig.json"),
			ErodableLandforms = LoadOrCreateConfig<ErodableLandformsConfig>(api, "Watersheds/ErodableLandformsConfig.json"),
			CoastalErosionSlopeLandformBlacklist = LoadOrCreateConfig<CoastalErosionSlopeLandformBlacklistConfig>(api, "Watersheds/CoastalErosionSlopeLandformBlacklistConfig.json")
		};
		int count = watershedsModConfig.ErodableLandforms.ErodableLandforms.Count;
		watershedsModConfig.ErodableLandforms.ErodableLandforms = watershedsModConfig.ErodableLandforms.ErodableLandforms.Distinct().ToList();
		if (watershedsModConfig.ErodableLandforms.ErodableLandforms.Count != count)
		{
			api.StoreModConfig(watershedsModConfig.ErodableLandforms, "Watersheds/ErodableLandformsConfig.json");
		}
		int count2 = watershedsModConfig.CoastalErosionSlopeLandformBlacklist.BlacklistedLandforms.Count;
		watershedsModConfig.CoastalErosionSlopeLandformBlacklist.BlacklistedLandforms = watershedsModConfig.CoastalErosionSlopeLandformBlacklist.BlacklistedLandforms.Distinct().ToList();
		if (watershedsModConfig.CoastalErosionSlopeLandformBlacklist.BlacklistedLandforms.Count != count2)
		{
			api.StoreModConfig(watershedsModConfig.CoastalErosionSlopeLandformBlacklist, "Watersheds/CoastalErosionSlopeLandformBlacklistConfig.json");
		}
		ConfigReadMe jsonSerializeableData = new ConfigReadMe();
		api.StoreModConfig(jsonSerializeableData, "Watersheds/README.json");
		return watershedsModConfig;
	}

	private static T LoadOrCreateConfig<T>(ICoreAPI api, string filename) where T : new()
	{
		return LoadOrCreateConfig(api, filename, () => new T());
	}

	private static T LoadOrCreateConfig<T>(ICoreAPI api, string filename, Func<T> defaultFactory)
	{
		T val = api.LoadModConfig<T>(filename);
		if (val == null)
		{
			val = defaultFactory();
		}
		api.StoreModConfig(val, filename);
		return val;
	}
}
