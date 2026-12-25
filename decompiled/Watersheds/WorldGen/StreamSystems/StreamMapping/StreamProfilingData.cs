namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class StreamProfilingData
{
	public double ChunkPointsTimeMs { get; set; }

	public CurveGenerationProfilingData CurveGeneration { get; set; }

	public double DistanceCalculationTimeMs { get; set; }

	public LayerComputationProfilingData LayerComputation { get; set; }

	public double TerrainSamplingTimeMs { get; set; }
}
