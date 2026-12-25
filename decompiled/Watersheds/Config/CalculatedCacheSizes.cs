namespace Watersheds.Config;

public struct CalculatedCacheSizes
{
	public long MemoryBudgetBytes;

	public long ChunkPoolBudgetBytes;

	public long StreamMapBudgetBytesPerScale;

	public long MetadataPoolBudgetBytes;

	public long RegionMapPoolBudgetBytes;

	public long SlackBudgetBytes;

	public long EstimatedStreamMapBytes;

	public int ChunkTypeCacheLimit;

	public int ChunkNeighbourCacheLimit;

	public int DrainAreaCacheLimit;

	public int ApronCacheLimit;

	public int StreamDrainInfoCacheLimit;

	public int StreamInfluenceCacheLimit;

	public int RegionMapMasterCacheLimit;

	public int StreamMapSampleCacheLimit;

	public int StreamMapBankPointsCacheLimit;

	public long AvailableMemoryMB;

	public long MemoryBudgetMB;

	public int ApronEntryBytes;

	public int MaxStreamLength;

	public long SmallStreamMapPixels;

	public long LargeStreamMapPixels;

	public long MassiveStreamMapPixels;

	public readonly string[] DescribeBreakdown()
	{
		return new string[6]
		{
			$"  Worked out for MaxStreamLength={MaxStreamLength}",
			$"  Small stream map ({SmallStreamMapPixels}x{SmallStreamMapPixels} px), large ({LargeStreamMapPixels}x{LargeStreamMapPixels} px), massive ({MassiveStreamMapPixels}x{MassiveStreamMapPixels} px)",
			$"  Stream maps: {ToMB(StreamMapBudgetBytesPerScale)}MB per scale",
			$"  Chunk caches: {ToMB(ChunkPoolBudgetBytes)}MB shared between all three scales",
			$"  Metadata caches: {ToMB(MetadataPoolBudgetBytes)}MB, apron entries cost {ApronEntryBytes} bytes so {ApronCacheLimit} of them fit per scale",
			$"  Region map cache: {RegionMapMasterCacheLimit} entries (~{ToMB((long)RegionMapMasterCacheLimit * 65000L)}MB)"
		};
	}

	public readonly string GetSummary()
	{
		return $"Budget={MemoryBudgetMB}MB of {AvailableMemoryMB}MB available (chunks {ToMB(ChunkPoolBudgetBytes)}MB shared, stream maps {ToMB(StreamMapBudgetBytesPerScale)}MB per scale, metadata {ToMB(MetadataPoolBudgetBytes)}MB, region maps {ToMB(RegionMapPoolBudgetBytes)}MB)";
	}

	private static long ToMB(long bytes)
	{
		return bytes / 1048576;
	}
}
