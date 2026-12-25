using System;

namespace Watersheds.Profiling;

public readonly struct MemoryCacheSnapshot
{
	public ScaleMemoryCacheCounters[] ByScale { get; init; }

	public double ElapsedMinutes { get; init; }

	public long ChunkFlushBatchCommits { get; init; }

	public long ChunkFlushRowsWritten { get; init; }

	public long ChunkFlushRowsStillResident { get; init; }

	public long TotalChunkDbReloads => SumByScale((ScaleMemoryCacheCounters counters) => counters.ChunkDbReloads);

	public long TotalChunkCapacityEvictions => SumByScale((ScaleMemoryCacheCounters counters) => counters.ChunkCapacityEvictions);

	public long TotalChunkWavefrontRetires => SumByScale((ScaleMemoryCacheCounters counters) => counters.ChunkWavefrontRetires);

	public long TotalChunkIdleRetires => SumByScale((ScaleMemoryCacheCounters counters) => counters.ChunkIdleRetires);

	public long TotalChunkDrops => TotalChunkCapacityEvictions + TotalChunkWavefrontRetires + TotalChunkIdleRetires;

	private long SumByScale(Func<ScaleMemoryCacheCounters, long> select)
	{
		long num = 0L;
		ScaleMemoryCacheCounters[] byScale = ByScale;
		foreach (ScaleMemoryCacheCounters arg in byScale)
		{
			num += select(arg);
		}
		return num;
	}
}
