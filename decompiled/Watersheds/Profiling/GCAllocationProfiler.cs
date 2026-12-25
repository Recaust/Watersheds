using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace Watersheds.Profiling;

public static class GCAllocationProfiler
{
	private const int MaxSnapshots = 60;

	private static readonly GCSnapshot[] _snapshots = new GCSnapshot[60];

	private static int _snapshotIndex;

	private static int _snapshotCount;

	private static readonly object _snapshotLock = new object();

	private static long _baselineAllocatedBytes;

	private static int _baselineGen0;

	private static int _baselineGen1;

	private static int _baselineGen2;

	private static long _baselineTimestampMs;

	private static long _periodStartAllocatedBytes;

	private static int _periodStartGen0;

	private static int _periodStartGen1;

	private static int _periodStartGen2;

	private static long _periodStartTimestampMs;

	private const int MaxOperations = 20;

	private static readonly string[] _operationNames = new string[20];

	private static readonly long[] _operationAllocations = new long[20];

	private static readonly long[] _operationCounts = new long[20];

	private static int _registeredOperations;

	private static long _streamMapEvictions;

	private static long _chunkCacheEvictions;

	private static long _completionCacheEvictions;

	private static long _extendedDepsCacheEvictions;

	public static void Reset()
	{
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		long periodStartAllocatedBytes = (_baselineAllocatedBytes = GC.GetTotalAllocatedBytes(precise: true));
		_baselineGen0 = GC.CollectionCount(0);
		_baselineGen1 = GC.CollectionCount(1);
		_baselineGen2 = GC.CollectionCount(2);
		_baselineTimestampMs = num;
		_periodStartAllocatedBytes = periodStartAllocatedBytes;
		_periodStartGen0 = GC.CollectionCount(0);
		_periodStartGen1 = GC.CollectionCount(1);
		_periodStartGen2 = GC.CollectionCount(2);
		_periodStartTimestampMs = num;
		lock (_snapshotLock)
		{
			_snapshotIndex = 0;
			_snapshotCount = 0;
		}
		for (int i = 0; i < 20; i++)
		{
			Interlocked.Exchange(ref _operationAllocations[i], 0L);
			Interlocked.Exchange(ref _operationCounts[i], 0L);
		}
		Interlocked.Exchange(ref _streamMapEvictions, 0L);
		Interlocked.Exchange(ref _chunkCacheEvictions, 0L);
		Interlocked.Exchange(ref _completionCacheEvictions, 0L);
		Interlocked.Exchange(ref _extendedDepsCacheEvictions, 0L);
	}

	public static void TakeSnapshot()
	{
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		long totalAllocatedBytes = GC.GetTotalAllocatedBytes(precise: true);
		int num2 = GC.CollectionCount(0);
		int num3 = GC.CollectionCount(1);
		int num4 = GC.CollectionCount(2);
		long totalMemory = GC.GetTotalMemory(forceFullCollection: false);
		GCSnapshot gCSnapshot = new GCSnapshot
		{
			TimestampMs = num,
			TotalAllocatedBytes = totalAllocatedBytes,
			HeapSizeBytes = totalMemory,
			Gen0Collections = num2,
			Gen1Collections = num3,
			Gen2Collections = num4,
			AllocatedSincePeriodStart = totalAllocatedBytes - _periodStartAllocatedBytes,
			Gen0SincePeriodStart = num2 - _periodStartGen0,
			Gen1SincePeriodStart = num3 - _periodStartGen1,
			Gen2SincePeriodStart = num4 - _periodStartGen2,
			PeriodDurationMs = num - _periodStartTimestampMs
		};
		lock (_snapshotLock)
		{
			_snapshots[_snapshotIndex] = gCSnapshot;
			_snapshotIndex = (_snapshotIndex + 1) % 60;
			if (_snapshotCount < 60)
			{
				_snapshotCount++;
			}
		}
		_periodStartAllocatedBytes = totalAllocatedBytes;
		_periodStartGen0 = num2;
		_periodStartGen1 = num3;
		_periodStartGen2 = num4;
		_periodStartTimestampMs = num;
	}

	public static int RegisterOperation(string name)
	{
		int num = Interlocked.Increment(ref _registeredOperations) - 1;
		if (num < 20)
		{
			_operationNames[num] = name;
		}
		return num;
	}

	[Conditional("DEBUG")]
	public static void RecordOperationAllocation(int operationId, long bytes)
	{
		if (operationId >= 0 && operationId < 20)
		{
			Interlocked.Add(ref _operationAllocations[operationId], bytes);
			Interlocked.Increment(ref _operationCounts[operationId]);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordEviction(CacheType cacheType)
	{
		switch (cacheType)
		{
		case CacheType.StreamMap:
			Interlocked.Increment(ref _streamMapEvictions);
			break;
		case CacheType.ChunkMemory:
			Interlocked.Increment(ref _chunkCacheEvictions);
			break;
		case CacheType.CompletionCache:
			Interlocked.Increment(ref _completionCacheEvictions);
			break;
		case CacheType.ExtendedDepsCache:
			Interlocked.Increment(ref _extendedDepsCacheEvictions);
			break;
		}
	}

	public static GCOverallStats GetOverallStats()
	{
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		long totalAllocatedBytes = GC.GetTotalAllocatedBytes(precise: true);
		long num2 = num - _baselineTimestampMs;
		double num3 = (double)num2 / 1000.0;
		return new GCOverallStats
		{
			TotalAllocatedBytes = totalAllocatedBytes - _baselineAllocatedBytes,
			TotalGen0Collections = GC.CollectionCount(0) - _baselineGen0,
			TotalGen1Collections = GC.CollectionCount(1) - _baselineGen1,
			TotalGen2Collections = GC.CollectionCount(2) - _baselineGen2,
			DurationSeconds = num3,
			AllocationRateMBPerSecond = ((num3 > 0.0) ? ((double)(totalAllocatedBytes - _baselineAllocatedBytes) / 1048576.0 / num3) : 0.0),
			CurrentHeapSizeMB = (double)GC.GetTotalMemory(forceFullCollection: false) / 1048576.0,
			StreamMapEvictions = Volatile.Read(in _streamMapEvictions),
			ChunkCacheEvictions = Volatile.Read(in _chunkCacheEvictions),
			CompletionCacheEvictions = Volatile.Read(in _completionCacheEvictions),
			ExtendedDepsCacheEvictions = Volatile.Read(in _extendedDepsCacheEvictions)
		};
	}

	public static GCSnapshot[] GetRecentSnapshots(int count = 10)
	{
		lock (_snapshotLock)
		{
			count = Math.Min(count, _snapshotCount);
			GCSnapshot[] array = new GCSnapshot[count];
			for (int i = 0; i < count; i++)
			{
				int num = (_snapshotIndex - 1 - i + 60) % 60;
				array[i] = _snapshots[num];
			}
			return array;
		}
	}

	public static string GetReport()
	{
		GCOverallStats overallStats = GetOverallStats();
		GCSnapshot[] recentSnapshots = GetRecentSnapshots();
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("=== GC ALLOCATION PROFILER ===");
		stringBuilder.AppendLine();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder2);
		handler.AppendLiteral("Duration: ");
		handler.AppendFormatted(overallStats.DurationSeconds, "F1");
		handler.AppendLiteral("s");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
		handler.AppendLiteral("Current Heap: ");
		handler.AppendFormatted(overallStats.CurrentHeapSizeMB, "F1");
		handler.AppendLiteral(" MB");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("ALLOCATION SUMMARY:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
		handler.AppendLiteral("  Total Allocated: ");
		handler.AppendFormatted((double)overallStats.TotalAllocatedBytes / 1048576.0, "F1");
		handler.AppendLiteral(" MB");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
		handler.AppendLiteral("  Allocation Rate: ");
		handler.AppendFormatted(overallStats.AllocationRateMBPerSecond, "F2");
		handler.AppendLiteral(" MB/s");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("GC COLLECTIONS:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder2);
		handler.AppendLiteral("  Gen 0: ");
		handler.AppendFormatted(overallStats.TotalGen0Collections);
		handler.AppendLiteral(" (");
		handler.AppendFormatted((double)overallStats.TotalGen0Collections / overallStats.DurationSeconds, "F2");
		handler.AppendLiteral("/s)");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder2);
		handler.AppendLiteral("  Gen 1: ");
		handler.AppendFormatted(overallStats.TotalGen1Collections);
		handler.AppendLiteral(" (");
		handler.AppendFormatted((double)overallStats.TotalGen1Collections / overallStats.DurationSeconds, "F2");
		handler.AppendLiteral("/s)");
		stringBuilder8.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder2);
		handler.AppendLiteral("  Gen 2: ");
		handler.AppendFormatted(overallStats.TotalGen2Collections);
		handler.AppendLiteral(" (");
		handler.AppendFormatted((double)overallStats.TotalGen2Collections / overallStats.DurationSeconds, "F2");
		handler.AppendLiteral("/s)");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("CACHE EVICTIONS:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
		handler.AppendLiteral("  StreamMap: ");
		handler.AppendFormatted(overallStats.StreamMapEvictions, "N0");
		stringBuilder10.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder11 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder2);
		handler.AppendLiteral("  ChunkMemory: ");
		handler.AppendFormatted(overallStats.ChunkCacheEvictions, "N0");
		stringBuilder11.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder12 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("  CompletionCache: ");
		handler.AppendFormatted(overallStats.CompletionCacheEvictions, "N0");
		stringBuilder12.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder13 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
		handler.AppendLiteral("  ExtendedDepsCache: ");
		handler.AppendFormatted(overallStats.ExtendedDepsCacheEvictions, "N0");
		stringBuilder13.AppendLine(ref handler);
		if (recentSnapshots.Length != 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("RECENT SNAPSHOTS (newest first):");
			for (int i = 0; i < recentSnapshots.Length; i++)
			{
				GCSnapshot gCSnapshot = recentSnapshots[i];
				if (gCSnapshot.PeriodDurationMs > 0)
				{
					double value = (double)gCSnapshot.PeriodDurationMs / 1000.0;
					double value2 = (double)gCSnapshot.AllocatedSincePeriodStart / 1048576.0;
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder14 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(38, 7, stringBuilder2);
					handler.AppendLiteral("  [");
					handler.AppendFormatted(i);
					handler.AppendLiteral("] ");
					handler.AppendFormatted(value, "F1");
					handler.AppendLiteral("s: ");
					handler.AppendFormatted(value2, "F1");
					handler.AppendLiteral("MB allocated, ");
					handler.AppendLiteral("GC: ");
					handler.AppendFormatted(gCSnapshot.Gen0SincePeriodStart);
					handler.AppendLiteral("/");
					handler.AppendFormatted(gCSnapshot.Gen1SincePeriodStart);
					handler.AppendLiteral("/");
					handler.AppendFormatted(gCSnapshot.Gen2SincePeriodStart);
					handler.AppendLiteral(", ");
					handler.AppendLiteral("Heap: ");
					handler.AppendFormatted((double)gCSnapshot.HeapSizeBytes / 1048576.0, "F1");
					handler.AppendLiteral("MB");
					stringBuilder14.AppendLine(ref handler);
				}
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("PER-OPERATION ALLOCATIONS:");
		for (int j = 0; j < Math.Min(_registeredOperations, 20); j++)
		{
			long num = Volatile.Read(in _operationAllocations[j]);
			long num2 = Volatile.Read(in _operationCounts[j]);
			if (num2 > 0)
			{
				string value3 = _operationNames[j] ?? $"Operation{j}";
				double value4 = (double)num / 1024.0 / (double)num2;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder15 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(26, 4, stringBuilder2);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(value3);
				handler.AppendLiteral(": ");
				handler.AppendFormatted((double)num / 1048576.0, "F2");
				handler.AppendLiteral("MB total, ");
				handler.AppendFormatted(num2, "N0");
				handler.AppendLiteral(" ops, ");
				handler.AppendFormatted(value4, "F2");
				handler.AppendLiteral("KB avg");
				stringBuilder15.AppendLine(ref handler);
			}
		}
		return stringBuilder.ToString();
	}
}
