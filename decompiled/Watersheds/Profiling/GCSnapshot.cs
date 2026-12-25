namespace Watersheds.Profiling;

public struct GCSnapshot
{
	public long TimestampMs;

	public long TotalAllocatedBytes;

	public long HeapSizeBytes;

	public int Gen0Collections;

	public int Gen1Collections;

	public int Gen2Collections;

	public long AllocatedSincePeriodStart;

	public int Gen0SincePeriodStart;

	public int Gen1SincePeriodStart;

	public int Gen2SincePeriodStart;

	public long PeriodDurationMs;
}
