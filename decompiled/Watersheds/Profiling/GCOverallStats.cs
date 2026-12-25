namespace Watersheds.Profiling;

public struct GCOverallStats
{
	public long TotalAllocatedBytes;

	public int TotalGen0Collections;

	public int TotalGen1Collections;

	public int TotalGen2Collections;

	public double DurationSeconds;

	public double AllocationRateMBPerSecond;

	public double CurrentHeapSizeMB;

	public long StreamMapEvictions;

	public long ChunkCacheEvictions;

	public long CompletionCacheEvictions;

	public long ExtendedDepsCacheEvictions;
}
