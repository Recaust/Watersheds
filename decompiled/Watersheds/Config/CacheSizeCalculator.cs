using System;

namespace Watersheds.Config;

public static class CacheSizeCalculator
{
	private const long MinMemoryBudgetBytes = 536870912L;

	private const long MaxMemoryBudgetBytes = 4294967296L;

	private const double MemoryBudgetPercent = 0.1;

	private const double ChunkPoolShare = 0.55;

	private const double StreamMapPoolShare = 0.25;

	private const double RegionMapPoolShare = 0.1;

	private const double MetadataPoolShare = 0.08;

	private const double SlackShare = 0.02;

	private const int ChunkTypeEntryBytes = 64;

	private const int BoolFlagEntryBytes = 64;

	private const int NeighbourEntryBytes = 128;

	private const int StreamDrainInfoEntryBytes = 128;

	private const int StreamInfluenceEntryBytes = 256;

	private const int ApronEntryOverheadBytes = 48;

	private const int ChunkTypeCacheInstances = 3;

	private const int NeighbourCacheInstances = 3;

	private const int BoolFlagCacheInstances = 6;

	private const int ApronCacheInstances = 3;

	private const int StreamDrainInfoCacheInstances = 3;

	private const int StreamInfluenceCacheInstances = 2;

	private const int MetadataCacheKinds = 6;

	public const double StreamMapCompactionPercentage = 0.25;

	private const int MinMetadataCacheEntries = 1000;

	private const int MaxMetadataCacheEntries = 200000;

	internal const int EstimatedRegionMapSizeBytes = 65000;

	private const int MapTypesPerRegion = 5;

	private const int SmallChunkBlockSize = 32;

	private const int LargeChunkBlockSize = 64;

	private const int MassiveChunkBlockSize = 128;

	private const int CompressedLayersPerStreamMap = 4;

	private const int DecompressedSubChunksPerLayerWorkingSet = 4;

	private const int SubChunkSizePixels = 256;

	private const int BytesPerPixelUShort = 2;

	private const int SampleCacheEntriesPerMap = 4096;

	private const int BankPointsCacheEntriesPerMap = 1024;

	private const int EstimatedSampleEntryBytes = 128;

	private const int EstimatedBankPointEntryBytes = 80;

	private const long VirtualCurveDataBytes = 2097152L;

	private const long VirtualBboxMaskBytes = 102400L;

	public static CalculatedCacheSizes Calculate(int maxStreamLength, int streamMapSizeMultiplier, int smallBlockColumnsPerPixel, int largeBlockColumnsPerPixel, int massiveBlockColumnsPerPixel, int validationDependencyRadius, int streamMapFloorPerScale, int memoryBudgetOverrideMB)
	{
		long availableMemory = GetAvailableMemory();
		long num = ((memoryBudgetOverrideMB > 0) ? ((long)memoryBudgetOverrideMB * 1024L * 1024) : Math.Clamp((long)((double)availableMemory * 0.1), 536870912L, 4294967296L));
		int num2 = Math.Max(1, maxStreamLength * streamMapSizeMultiplier);
		int num3 = num2 * 2 + 1;
		int num4 = Math.Max(1, smallBlockColumnsPerPixel);
		int num5 = Math.Max(1, largeBlockColumnsPerPixel);
		int num6 = Math.Max(1, massiveBlockColumnsPerPixel);
		long smallStreamMapPixels = (long)num3 * 32L / num4;
		long largeStreamMapPixels = (long)num3 * 64L / num5;
		long massiveStreamMapPixels = (long)num3 * 128L / num6;
		long num7 = EstimateWarmStreamMapBytes();
		long num8 = (long)((double)num * 0.25);
		int num9 = Math.Max(1, streamMapFloorPerScale);
		long val = (long)((double)(num9 * num7) / 0.75);
		long streamMapBudgetBytesPerScale = Math.Max(num8 / 3, val);
		long chunkPoolBudgetBytes = (long)((double)num * 0.55);
		long num10 = (long)((double)num * 0.08);
		long num11 = (long)((double)num * 0.1);
		long perKindBudget = num10 / 6;
		int num12 = ApronMaskByteCount(validationDependencyRadius) + 48;
		int chunkTypeCacheLimit = MetadataEntryLimit(perKindBudget, 3, 64);
		int chunkNeighbourCacheLimit = MetadataEntryLimit(perKindBudget, 3, 128);
		int drainAreaCacheLimit = MetadataEntryLimit(perKindBudget, 6, 64);
		int apronCacheLimit = MetadataEntryLimit(perKindBudget, 3, num12);
		int streamDrainInfoCacheLimit = MetadataEntryLimit(perKindBudget, 3, 128);
		int streamInfluenceCacheLimit = MetadataEntryLimit(perKindBudget, 2, 256);
		int val2 = (int)(num11 / 65000);
		int num13 = maxStreamLength * 8;
		int num14 = num13 * 5;
		int value = num14 * 3;
		int regionMapMasterCacheLimit = Math.Clamp(value, 500, Math.Min(5000, val2));
		return new CalculatedCacheSizes
		{
			MemoryBudgetBytes = num,
			ChunkPoolBudgetBytes = chunkPoolBudgetBytes,
			StreamMapBudgetBytesPerScale = streamMapBudgetBytesPerScale,
			MetadataPoolBudgetBytes = num10,
			RegionMapPoolBudgetBytes = num11,
			SlackBudgetBytes = (long)((double)num * 0.02),
			EstimatedStreamMapBytes = num7,
			ChunkTypeCacheLimit = chunkTypeCacheLimit,
			ChunkNeighbourCacheLimit = chunkNeighbourCacheLimit,
			DrainAreaCacheLimit = drainAreaCacheLimit,
			ApronCacheLimit = apronCacheLimit,
			StreamDrainInfoCacheLimit = streamDrainInfoCacheLimit,
			StreamInfluenceCacheLimit = streamInfluenceCacheLimit,
			RegionMapMasterCacheLimit = regionMapMasterCacheLimit,
			StreamMapSampleCacheLimit = 4096,
			StreamMapBankPointsCacheLimit = 1024,
			AvailableMemoryMB = availableMemory / 1048576,
			MemoryBudgetMB = num / 1048576,
			ApronEntryBytes = num12,
			MaxStreamLength = maxStreamLength,
			SmallStreamMapPixels = smallStreamMapPixels,
			LargeStreamMapPixels = largeStreamMapPixels,
			MassiveStreamMapPixels = massiveStreamMapPixels
		};
	}

	private static int MetadataEntryLimit(long perKindBudget, int instanceCount, int perEntryBytes)
	{
		long num = perKindBudget / Math.Max(1, instanceCount);
		long value = num / Math.Max(1, perEntryBytes);
		return (int)Math.Clamp(value, 1000L, 200000L);
	}

	private static int ApronMaskByteCount(int validationDependencyRadius)
	{
		long num = Math.Max(0, validationDependencyRadius);
		long num2 = Math.Max(0L, 2 * num * num + 2 * num + 1 - 5);
		return (int)((num2 + 7) / 8);
	}

	public static long EstimateWarmStreamMapBytes()
	{
		long num = 524288L;
		long num2 = num;
		long num3 = num2 * 4;
		long num4 = 524288L;
		long num5 = 81920L;
		long num6 = num3 + num4 + num5;
		num6 += 2199552;
		return Math.Max(num6, 500000L);
	}

	private static long GetAvailableMemory()
	{
		try
		{
			return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
		}
		catch
		{
			return 4294967296L;
		}
	}
}
