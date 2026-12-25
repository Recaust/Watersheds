using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class StreamBankDecorationConfig
{
	public class PlantTypeConfig
	{
		public bool Enabled { get; set; } = true;

		public float MinTemperature { get; set; }

		public float MaxTemperature { get; set; }

		public float MinRainfall { get; set; }

		public float MaxRainfall { get; set; }

		public float SpawnWeight { get; set; } = 0.1f;

		public int PatchSpreadRadius { get; set; } = 6;

		public int MinPatchSize { get; set; } = 3;

		public int MaxPatchSize { get; set; } = 8;

		public int MaxUnderwaterDepth { get; set; }
	}

	public class DebrisTypeConfig
	{
		public bool Enabled { get; set; } = true;

		public float SpawnWeight { get; set; } = 0.1f;

		public int MinPatchSize { get; set; } = 2;

		public int MaxPatchSize { get; set; } = 5;

		public int PatchSpreadRadius { get; set; } = 8;

		public float MinTemperature { get; set; }

		public float MaxTemperature { get; set; } = 35f;

		public float MinRainfall { get; set; } = 0.25f;

		public float MaxRainfall { get; set; } = 1f;
	}

	[JsonPropertyName("Description")]
	public string Description { get; } = "Streambank vegetation and debris.";

	public bool Enabled { get; set; } = true;

	public int MaxHeightAboveWater { get; set; } = 7;

	public bool ForestMapBoostEnabled { get; set; } = true;

	public float ForestMapBoostMultiplier { get; set; } = 0.55f;

	public PlantTypeConfig CattailsConfig { get; set; } = new PlantTypeConfig
	{
		Enabled = true,
		MinTemperature = -10f,
		MaxTemperature = 25f,
		MinRainfall = 0.3f,
		MaxRainfall = 1f,
		SpawnWeight = 0.0015f,
		MinPatchSize = 6,
		MaxPatchSize = 16,
		PatchSpreadRadius = 9,
		MaxUnderwaterDepth = 1
	};

	public PlantTypeConfig PapyrusConfig { get; set; } = new PlantTypeConfig
	{
		Enabled = true,
		MinTemperature = 25f,
		MaxTemperature = 40f,
		MinRainfall = 0.4f,
		MaxRainfall = 1f,
		SpawnWeight = 0.0015f,
		MinPatchSize = 6,
		MaxPatchSize = 16,
		PatchSpreadRadius = 9,
		MaxUnderwaterDepth = 1
	};

	public PlantTypeConfig TuleConfig { get; set; } = new PlantTypeConfig
	{
		Enabled = true,
		MinTemperature = 0f,
		MaxTemperature = 35f,
		MinRainfall = 0.25f,
		MaxRainfall = 1f,
		SpawnWeight = 0.0045f,
		MinPatchSize = 6,
		MaxPatchSize = 16,
		PatchSpreadRadius = 9,
		MaxUnderwaterDepth = 1
	};

	public PlantTypeConfig BrownSedgeConfig { get; set; } = new PlantTypeConfig
	{
		Enabled = true,
		MinTemperature = -15f,
		MaxTemperature = 35f,
		MinRainfall = 0.2f,
		MaxRainfall = 1f,
		SpawnWeight = 0.0035f,
		MinPatchSize = 4,
		MaxPatchSize = 10,
		PatchSpreadRadius = 16,
		MaxUnderwaterDepth = 0
	};

	public DebrisTypeConfig DriftwoodConfig { get; set; } = new DebrisTypeConfig
	{
		Enabled = true,
		SpawnWeight = 0.0009f,
		MinPatchSize = 1,
		MaxPatchSize = 2,
		PatchSpreadRadius = 6,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0.25f,
		MaxRainfall = 1f
	};

	public DebrisTypeConfig RottenLogConfig { get; set; } = new DebrisTypeConfig
	{
		Enabled = true,
		SpawnWeight = 0.0004f,
		MinPatchSize = 2,
		MaxPatchSize = 4,
		PatchSpreadRadius = 3,
		MinTemperature = -10f,
		MaxTemperature = 40f,
		MinRainfall = 0.25f,
		MaxRainfall = 1f
	};
}
