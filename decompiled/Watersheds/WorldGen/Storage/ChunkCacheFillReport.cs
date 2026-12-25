namespace Watersheds.WorldGen.Storage;

public readonly struct ChunkCacheFillReport
{
	public bool AnyOverCapacity { get; init; }

	public double WorstOverCapacityRatio { get; init; }
}
