using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamBedDecorationConfig
{
	public class StreamBedClayConfig
	{
		public float SpawnWeight { get; set; } = 0.00225f;

		public int MinRadius { get; set; } = 3;

		public int MaxRadius { get; set; } = 7;

		public int MinThickness { get; set; } = 2;

		public int MaxThickness { get; set; } = 4;

		public bool Enabled { get; set; } = true;
	}

	public class BoulderTypeConfig
	{
		public bool Enabled { get; set; } = true;

		public float SpawnWeight { get; set; }

		public int MinPatchSize { get; set; }

		public int MaxPatchSize { get; set; }

		public int PatchSpreadRadius { get; set; }

		public float MinTemperature { get; set; }

		public float MaxTemperature { get; set; }

		public float MinRainfall { get; set; }

		public float MaxRainfall { get; set; }
	}

	public class StoneTypeConfig
	{
		public bool Enabled { get; set; } = true;

		public float SpawnWeight { get; set; }

		public int MinPatchSize { get; set; }

		public int MaxPatchSize { get; set; }

		public int PatchSpreadRadius { get; set; }

		public float MinTemperature { get; set; }

		public float MaxTemperature { get; set; }

		public float MinRainfall { get; set; }

		public float MaxRainfall { get; set; }

		public float FlintConversionChance { get; set; } = 0.2f;
	}

	public class AquaticPlantConfig
	{
		public bool Enabled { get; set; } = true;

		public float SpawnWeight { get; set; }

		public int MinPatchSize { get; set; }

		public int MaxPatchSize { get; set; }

		public int PatchSpreadRadius { get; set; }

		public float MinTemperature { get; set; }

		public float MaxTemperature { get; set; }

		public float MinRainfall { get; set; }

		public float MaxRainfall { get; set; }

		public int MinWaterDepth { get; set; }

		public int MaxWaterDepth { get; set; }

		public float AverageHeight { get; set; }

		public float HeightVariation { get; set; }
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for blocks in the stream bed and aquatic plants on the stream bed.";

	public bool Enabled { get; set; } = true;

	public int MaxHeightAboveWater { get; set; } = 10;

	public StreamBedClayConfig StreamBedClay { get; set; } = new StreamBedClayConfig();

	public BoulderTypeConfig BouldersConfig { get; set; } = new BoulderTypeConfig
	{
		Enabled = true,
		SpawnWeight = 0.009f,
		MinPatchSize = 1,
		MaxPatchSize = 3,
		PatchSpreadRadius = 6,
		MinTemperature = -80f,
		MaxTemperature = 80f,
		MinRainfall = 0.1f,
		MaxRainfall = 1f
	};

	public StoneTypeConfig StonesConfig { get; set; } = new StoneTypeConfig
	{
		Enabled = true,
		SpawnWeight = 0.072f,
		MinPatchSize = 1,
		MaxPatchSize = 3,
		PatchSpreadRadius = 3,
		MinTemperature = -80f,
		MaxTemperature = 80f,
		MinRainfall = 0.1f,
		MaxRainfall = 1f,
		FlintConversionChance = 0.2f
	};

	public AquaticPlantConfig HornwortConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.00275f,
		MinPatchSize = 5,
		MaxPatchSize = 10,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0f,
		MaxRainfall = 1f,
		MinWaterDepth = 2,
		MaxWaterDepth = 8,
		AverageHeight = 2f,
		HeightVariation = 2f
	};

	public AquaticPlantConfig NorthernMilfoilConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.00275f,
		MinPatchSize = 5,
		MaxPatchSize = 10,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0f,
		MaxRainfall = 1f,
		MinWaterDepth = 1,
		MaxWaterDepth = 6,
		AverageHeight = 2f,
		HeightVariation = 2f
	};

	public AquaticPlantConfig SpikedMilfoilConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.00275f,
		MinPatchSize = 5,
		MaxPatchSize = 10,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0f,
		MaxRainfall = 1f,
		MinWaterDepth = 1,
		MaxWaterDepth = 6,
		AverageHeight = 2f,
		HeightVariation = 2f
	};

	public AquaticPlantConfig MuskgrassConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.00275f,
		MinPatchSize = 5,
		MaxPatchSize = 10,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0f,
		MaxRainfall = 1f,
		MinWaterDepth = 2,
		MaxWaterDepth = 8,
		AverageHeight = 2f,
		HeightVariation = 2f
	};

	public AquaticPlantConfig FeatherMilfoilConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.00375f,
		MinPatchSize = 4,
		MaxPatchSize = 8,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0.3f,
		MaxRainfall = 1f,
		MinWaterDepth = 3,
		MaxWaterDepth = 7,
		AverageHeight = 3f,
		HeightVariation = 1f
	};

	public AquaticPlantConfig WaterCrowfootConfig { get; set; } = new AquaticPlantConfig
	{
		Enabled = true,
		SpawnWeight = 0.0035f,
		MinPatchSize = 5,
		MaxPatchSize = 10,
		PatchSpreadRadius = 8,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0.5f,
		MaxRainfall = 1f,
		MinWaterDepth = 2,
		MaxWaterDepth = 6,
		AverageHeight = 3f,
		HeightVariation = 2f
	};
}
