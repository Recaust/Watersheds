namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public readonly struct StreamDrainInfo(ChunkScale parentScale, (int X, int Z) parentDrain, int connectionCurvePointIndex, int parentCurvePointCount)
{
	public ChunkScale ParentScale { get; } = parentScale;

	public (int X, int Z) ParentDrain { get; } = parentDrain;

	public int ConnectionCurvePointIndex { get; } = connectionCurvePointIndex;

	public int ParentCurvePointCount { get; } = parentCurvePointCount;
}
