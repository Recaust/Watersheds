using System.Text.Json.Serialization;

namespace Watersheds.Config;

public class TerrainAnalysisConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "Settings for terrain sampling and analysis of those samples.<br>Foundation of the watershed model.";

	public int TerrainSamplesPerChunk { get; set; } = 7;

	[JsonPropertyName("TerrainSamplesPerChunk_Description")]
	public string TerrainSamplesPerChunkDescription { get; } = "Number of sample points used to analyze terrain slope in each chunk. Higher values give more accurate terrain analysis but impact performance. Second most important config for performance after the max stream length. ";

	public float SmallChunkRoughnessThreshold { get; set; } = 2f;

	[JsonPropertyName("SmallChunkRoughnessThreshold_Description")]
	public string SmallChunkRoughnessThresholdDescription { get; } = "RMSE in blocks (Root Mean Squared Error) for small-scale streams (32x32 chunks).<br>RMSE measures how much terrain deviates from a smooth plane.<br>Steep but consistent slopes have low RMSE, bumpy terrain with many ups and downs have high RMSE.<br>Increase this to allow small scale streams on bumpier terrain.";

	public float LargeChunkRoughnessThreshold { get; set; } = 3f;

	[JsonPropertyName("LargeChunkRoughnessThreshold_Description")]
	public string LargeChunkRoughnessThresholdDescription { get; } = "RMSE in blocks (Root Mean Squared Error) for large-scale streams (64x64 chunks).<br>RMSE measures how much terrain deviates from a smooth plane.<br>Steep but consistent slopes have low RMSE, bumpy terrain with many ups and downs have high RMSE.<br>Large streams are lower resolution so they need smoother terrain than small streams.<br>Increase this to allow large scale streams on bumpier terrain.";

	public float MassiveChunkRoughnessThreshold { get; set; } = 4f;

	[JsonPropertyName("MassiveChunkRoughnessThreshold_Description")]
	public string MassiveChunkRoughnessThresholdDescription { get; } = "Same deal just for the massive scale streams (128x128)";
}
