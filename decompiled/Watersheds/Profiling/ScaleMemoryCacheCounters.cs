using Watersheds.WorldGen;

namespace Watersheds.Profiling;

public readonly struct ScaleMemoryCacheCounters
{
	public ChunkScale Scale { get; init; }

	public long ChunkDbReloads { get; init; }

	public long ChunkCapacityEvictions { get; init; }

	public long ChunkWavefrontRetires { get; init; }

	public long ChunkIdleRetires { get; init; }

	public long StreamMapRetires { get; init; }

	public long StreamMapCapacityDrops { get; init; }

	public long StreamMapRebuilds { get; init; }

	public long StreamMapRebuildMs { get; init; }

	public long StreamMapDiskLoads { get; init; }

	public long ChunkCacheOverCapacity { get; init; }
}
