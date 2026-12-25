using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace Watersheds.Profiling;

public static class GlobalWorkCoordinatorProfiler
{
	private static readonly int OperationCount = Enum.GetValues<WorkCoordinatorOperation>().Length;

	private static readonly long ThresholdFrame = TimeSpan.FromMilliseconds(16L).Ticks;

	private static readonly long ThresholdStutter = TimeSpan.FromMilliseconds(50L).Ticks;

	private static readonly long ThresholdMajor = TimeSpan.FromMilliseconds(100L).Ticks;

	private static readonly long[] AccumulatedTicks = new long[OperationCount];

	private static readonly long[] OperationCounts = new long[OperationCount];

	private static readonly long[] MaxTicks = new long[OperationCount];

	private static readonly long[] ExceededFrameCount = new long[OperationCount];

	private static readonly long[] ExceededStutterCount = new long[OperationCount];

	private static readonly long[] ExceededMajorCount = new long[OperationCount];

	private static int _startGen0Collections;

	private static int _startGen1Collections;

	private static int _startGen2Collections;

	private static long _completionCacheSize;

	private static long _activeRegionCount;

	private static long _totalRegionCount;

	private static readonly WorkCoordinatorOperation[] TimingOps = new WorkCoordinatorOperation[7]
	{
		WorkCoordinatorOperation.PrepareWorkItem,
		WorkCoordinatorOperation.FindAndClaimRegion,
		WorkCoordinatorOperation.NeighborDependencyResolution,
		WorkCoordinatorOperation.ExtendedDependencyResolution,
		WorkCoordinatorOperation.WorkerIdle,
		WorkCoordinatorOperation.ProcessOneWorkItemOverhead,
		WorkCoordinatorOperation.SignalCompletions
	};

	[Conditional("DEBUG")]
	public static void RecordTiming(WorkCoordinatorOperation operation, TimeSpan duration)
	{
		long ticks = duration.Ticks;
		Interlocked.Add(ref AccumulatedTicks[(int)operation], ticks);
		Interlocked.Increment(ref OperationCounts[(int)operation]);
		long num = Volatile.Read(in MaxTicks[(int)operation]);
		while (ticks > num)
		{
			long num2 = Interlocked.CompareExchange(ref MaxTicks[(int)operation], ticks, num);
			if (num2 == num)
			{
				break;
			}
			num = num2;
		}
		if (ticks >= ThresholdFrame)
		{
			Interlocked.Increment(ref ExceededFrameCount[(int)operation]);
		}
		if (ticks >= ThresholdStutter)
		{
			Interlocked.Increment(ref ExceededStutterCount[(int)operation]);
		}
		if (ticks >= ThresholdMajor)
		{
			Interlocked.Increment(ref ExceededMajorCount[(int)operation]);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordTiming(WorkCoordinatorOperation operation, Stopwatch stopwatch)
	{
	}

	[Conditional("DEBUG")]
	public static void UpdateCacheSizes(int completionCacheSize, int activeRegionCount, int totalRegionCount)
	{
		Volatile.Write(ref _completionCacheSize, completionCacheSize);
		Volatile.Write(ref _activeRegionCount, activeRegionCount);
		Volatile.Write(ref _totalRegionCount, totalRegionCount);
	}

	public static (long completionCache, long activeRegions, long totalRegions) GetCacheSizes()
	{
		return (completionCache: Volatile.Read(in _completionCacheSize), activeRegions: Volatile.Read(in _activeRegionCount), totalRegions: Volatile.Read(in _totalRegionCount));
	}

	[Conditional("DEBUG")]
	public static void IncrementCount(WorkCoordinatorOperation operation)
	{
		Interlocked.Increment(ref OperationCounts[(int)operation]);
	}

	[Conditional("DEBUG")]
	public static void AddCount(WorkCoordinatorOperation operation, int value)
	{
		Interlocked.Add(ref OperationCounts[(int)operation], value);
	}

	public static (WorkCoordinatorOperation operation, double totalMs, long count)[] GetSnapshot()
	{
		(WorkCoordinatorOperation, double, long)[] array = new (WorkCoordinatorOperation, double, long)[OperationCount];
		for (int i = 0; i < OperationCount; i++)
		{
			long value = Volatile.Read(in AccumulatedTicks[i]);
			long item = Volatile.Read(in OperationCounts[i]);
			array[i] = ((WorkCoordinatorOperation)i, TimeSpan.FromTicks(value).TotalMilliseconds, item);
		}
		return array;
	}

	public static (WorkCoordinatorOperation operation, double maxMs, long exceededFrame, long exceededStutter, long exceededMajor)[] GetStutterSnapshot()
	{
		(WorkCoordinatorOperation, double, long, long, long)[] array = new (WorkCoordinatorOperation, double, long, long, long)[OperationCount];
		for (int i = 0; i < OperationCount; i++)
		{
			long value = Volatile.Read(in MaxTicks[i]);
			long item = Volatile.Read(in ExceededFrameCount[i]);
			long item2 = Volatile.Read(in ExceededStutterCount[i]);
			long item3 = Volatile.Read(in ExceededMajorCount[i]);
			array[i] = ((WorkCoordinatorOperation)i, TimeSpan.FromTicks(value).TotalMilliseconds, item, item2, item3);
		}
		return array;
	}

	public static void Reset()
	{
		_startGen0Collections = GC.CollectionCount(0);
		_startGen1Collections = GC.CollectionCount(1);
		_startGen2Collections = GC.CollectionCount(2);
		for (int i = 0; i < OperationCount; i++)
		{
			Interlocked.Exchange(ref AccumulatedTicks[i], 0L);
			Interlocked.Exchange(ref OperationCounts[i], 0L);
			Interlocked.Exchange(ref MaxTicks[i], 0L);
			Interlocked.Exchange(ref ExceededFrameCount[i], 0L);
			Interlocked.Exchange(ref ExceededStutterCount[i], 0L);
			Interlocked.Exchange(ref ExceededMajorCount[i], 0L);
		}
	}

	public static (int gen0, int gen1, int gen2) GetGCCollections()
	{
		int item = GC.CollectionCount(0) - _startGen0Collections;
		int item2 = GC.CollectionCount(1) - _startGen1Collections;
		int item3 = GC.CollectionCount(2) - _startGen2Collections;
		return (gen0: item, gen1: item2, gen2: item3);
	}

	public static string GetReport()
	{
		(WorkCoordinatorOperation, double, long)[] snapshot = GetSnapshot();
		StringBuilder stringBuilder = new StringBuilder();
		AppendCoordinatorOverhead(stringBuilder, snapshot);
		AppendDependencies(stringBuilder, snapshot);
		AppendRegionFindingAndIdle(stringBuilder, snapshot);
		AppendRegionMapCache(stringBuilder, snapshot);
		AppendSpeculativePrewarming(stringBuilder, snapshot);
		AppendGcAndStutter(stringBuilder);
		return stringBuilder.ToString();
	}

	internal static double TotalCoordinatorOverheadMs((WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		double num = 0.0;
		WorkCoordinatorOperation[] timingOps = TimingOps;
		foreach (WorkCoordinatorOperation workCoordinatorOperation in timingOps)
		{
			num += snapshot[(int)workCoordinatorOperation].totalMs;
		}
		return num;
	}

	internal static void AppendCoordinatorOverhead(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		sb.AppendLine();
		sb.AppendLine("=== COORDINATOR OVERHEAD ===");
		sb.AppendLine();
		sb.AppendLine("Timing operations:");
		double num = 0.0;
		long num2 = 0L;
		WorkCoordinatorOperation[] timingOps = TimingOps;
		StringBuilder stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler;
		foreach (WorkCoordinatorOperation workCoordinatorOperation in timingOps)
		{
			(WorkCoordinatorOperation operation, double totalMs, long count) tuple = snapshot[(int)workCoordinatorOperation];
			double item = tuple.totalMs;
			long item2 = tuple.count;
			if (item2 != 0L)
			{
				num += item;
				num2 += item2;
				stringBuilder = sb;
				StringBuilder stringBuilder2 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(workCoordinatorOperation);
				handler.AppendLiteral(":");
				stringBuilder2.AppendLine(ref handler);
				stringBuilder = sb;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder);
				handler.AppendLiteral("    Total:   ");
				handler.AppendFormatted(item, "F2");
				handler.AppendLiteral("ms (");
				handler.AppendFormatted(item / 1000.0, "F2");
				handler.AppendLiteral("s)");
				stringBuilder3.AppendLine(ref handler);
				stringBuilder = sb;
				StringBuilder stringBuilder4 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
				handler.AppendLiteral("    Count:   ");
				handler.AppendFormatted(item2, "N0");
				stringBuilder4.AppendLine(ref handler);
				stringBuilder = sb;
				StringBuilder stringBuilder5 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder);
				handler.AppendLiteral("    Average: ");
				handler.AppendFormatted(item / (double)item2, "F3");
				handler.AppendLiteral("ms");
				stringBuilder5.AppendLine(ref handler);
			}
		}
		sb.AppendLine();
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(59, 3, stringBuilder);
		handler.AppendLiteral("  Total coordinator overhead: ");
		handler.AppendFormatted(num, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num / 1000.0, "F2");
		handler.AppendLiteral("s) over ");
		handler.AppendFormatted(num2, "N0");
		handler.AppendLiteral(" timed operations");
		stringBuilder6.AppendLine(ref handler);
		AppendCountOperations(sb, snapshot);
		AppendPrepareWorkItemBreakdown(sb, snapshot);
	}

	private static void AppendCountOperations(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		WorkCoordinatorOperation[] array = new WorkCoordinatorOperation[14]
		{
			WorkCoordinatorOperation.SkippedAlreadyComplete,
			WorkCoordinatorOperation.ProcessingClaimFailed,
			WorkCoordinatorOperation.ProcessingClaimFailedDifferentWorkUnit,
			WorkCoordinatorOperation.RegionClaimAttempts,
			WorkCoordinatorOperation.RegionClaimSuccesses,
			WorkCoordinatorOperation.RepushChunkNotExists,
			WorkCoordinatorOperation.RepushDifferentWorkUnitInProgress,
			WorkCoordinatorOperation.RepushDependenciesNotMet,
			WorkCoordinatorOperation.RepushAfterFailure,
			WorkCoordinatorOperation.RepushSlopeSampleDependencies,
			WorkCoordinatorOperation.DroppedDepsCovered,
			WorkCoordinatorOperation.RepushedNewDepsPushed,
			WorkCoordinatorOperation.RegionSwitchFollowDependency,
			WorkCoordinatorOperation.RegionSwitchEscapeBlocked
		};
		sb.AppendLine();
		sb.AppendLine("Count operations:");
		WorkCoordinatorOperation[] array2 = array;
		foreach (WorkCoordinatorOperation workCoordinatorOperation in array2)
		{
			long item = snapshot[(int)workCoordinatorOperation].count;
			if (item != 0L)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(workCoordinatorOperation);
				handler.AppendLiteral(": ");
				handler.AppendFormatted(item, "N0");
				stringBuilder2.AppendLine(ref handler);
			}
		}
		long item2 = snapshot[9].count;
		long item3 = snapshot[10].count;
		if (item2 > 0)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
			handler.AppendLiteral("  Region claim success rate: ");
			handler.AppendFormatted((double)item3 / (double)item2 * 100.0, "F1");
			handler.AppendLiteral("%");
			stringBuilder3.AppendLine(ref handler);
		}
	}

	private static void AppendPrepareWorkItemBreakdown(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		double item = snapshot[0].totalMs;
		double item2 = snapshot[42].totalMs;
		long item3 = snapshot[42].count;
		double item4 = snapshot[43].totalMs;
		long item5 = snapshot[43].count;
		double item6 = snapshot[44].totalMs;
		long item7 = snapshot[44].count;
		double item8 = snapshot[45].totalMs;
		long item9 = snapshot[45].count;
		double item10 = snapshot[46].totalMs;
		long item11 = snapshot[46].count;
		long item12 = snapshot[32].count;
		long item13 = snapshot[33].count;
		long item14 = snapshot[34].count;
		double num = item2 + item4 + item6 + item8;
		double num2 = item - item10;
		sb.AppendLine();
		sb.AppendLine("PrepareWorkItem breakdown:");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder);
		handler.AppendLiteral("  Total time:          ");
		handler.AppendFormatted(item, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item / 1000.0, "F2");
		handler.AppendLiteral("s)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(47, 2, stringBuilder);
		handler.AppendLiteral("  Total calls:         ");
		handler.AppendFormatted(item13, "N0");
		handler.AppendLiteral(" over ");
		handler.AppendFormatted(item12, "N0");
		handler.AppendLiteral(" unique work items");
		stringBuilder3.AppendLine(ref handler);
		if (item12 > 0 && item13 > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(53, 1, stringBuilder);
			handler.AppendLiteral("  Repeat ratio:        ");
			handler.AppendFormatted((double)item13 / (double)item12, "F2");
			handler.AppendLiteral("x (calls per unique work item)");
			stringBuilder4.AppendLine(ref handler);
		}
		stringBuilder = sb;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(23, 2, stringBuilder);
		handler.AppendLiteral("  Chunk lookups:       ");
		handler.AppendFormatted(item14, "N0");
		handler.AppendFormatted((item13 > 0) ? $" (avg {(double)item14 / (double)item13:F1} per call)" : "");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(62, 2, stringBuilder);
		handler.AppendLiteral("  SlopeSampleCreate:   ");
		handler.AppendFormatted(item10, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item11, "N0");
		handler.AppendLiteral(" calls) [actual work, not overhead]");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder);
		handler.AppendLiteral("  Overhead only:       ");
		handler.AppendFormatted(num2, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num2 / 1000.0, "F2");
		handler.AppendLiteral("s)");
		stringBuilder7.AppendLine(ref handler);
		sb.AppendLine("  Overhead breakdown:");
		stringBuilder = sb;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 3, stringBuilder);
		handler.AppendLiteral("    GetChunk:          ");
		handler.AppendFormatted(item2, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item3, "N0");
		handler.AppendLiteral(" calls, avg ");
		handler.AppendFormatted((item3 > 0) ? (item2 / (double)item3) : 0.0, "F3");
		handler.AppendLiteral("ms)");
		stringBuilder8.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 3, stringBuilder);
		handler.AppendLiteral("    WorkUnitLogic:     ");
		handler.AppendFormatted(item4, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item5, "N0");
		handler.AppendLiteral(" calls, avg ");
		handler.AppendFormatted((item5 > 0) ? (item4 / (double)item5) : 0.0, "F3");
		handler.AppendLiteral("ms)");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder10 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 3, stringBuilder);
		handler.AppendLiteral("    NeighborDeps:      ");
		handler.AppendFormatted(item6, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item7, "N0");
		handler.AppendLiteral(" calls, avg ");
		handler.AppendFormatted((item7 > 0) ? (item6 / (double)item7) : 0.0, "F3");
		handler.AppendLiteral("ms)");
		stringBuilder10.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder11 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 3, stringBuilder);
		handler.AppendLiteral("    ExtendedDeps:      ");
		handler.AppendFormatted(item8, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item9, "N0");
		handler.AppendLiteral(" calls, avg ");
		handler.AppendFormatted((item9 > 0) ? (item8 / (double)item9) : 0.0, "F3");
		handler.AppendLiteral("ms)");
		stringBuilder11.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder12 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(31, 3, stringBuilder);
		handler.AppendLiteral("    Accounted:         ");
		handler.AppendFormatted(num, "F2");
		handler.AppendLiteral("ms of ");
		handler.AppendFormatted(num2, "F2");
		handler.AppendLiteral("ms");
		handler.AppendFormatted((num2 > 0.0) ? $" ({num / num2 * 100.0:F1}%)" : "");
		stringBuilder12.AppendLine(ref handler);
	}

	internal static void AppendDependencies(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		sb.AppendLine();
		sb.AppendLine("=== DEPENDENCY RESOLUTION ===");
		sb.AppendLine();
		double item = snapshot[28].totalMs;
		double item2 = snapshot[29].totalMs;
		long item3 = snapshot[28].count;
		long item4 = snapshot[29].count;
		long item5 = snapshot[30].count;
		long item6 = snapshot[31].count;
		double num = item + item2;
		sb.AppendLine("RegisterWithDependencies:");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
		handler.AppendLiteral("  Total time:                ");
		handler.AppendFormatted(num, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num / 1000.0, "F2");
		handler.AppendLiteral("s)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(40, 2, stringBuilder);
		handler.AppendLiteral("  First pass (register):     ");
		handler.AppendFormatted(item, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item3, "N0");
		handler.AppendLiteral(" calls)");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(40, 2, stringBuilder);
		handler.AppendLiteral("  Second pass (check done):  ");
		handler.AppendFormatted(item2, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item4, "N0");
		handler.AppendLiteral(" calls)");
		stringBuilder4.AppendLine(ref handler);
		if (item5 > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder);
			handler.AppendLiteral("  Dependencies registered:   ");
			handler.AppendFormatted(item5, "N0");
			handler.AppendFormatted((item3 > 0) ? $" (avg {(double)item5 / (double)item3:F1} per registration)" : "");
			stringBuilder5.AppendLine(ref handler);
		}
		if (item6 > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
			handler.AppendLiteral("  Already complete in pass 2: ");
			handler.AppendFormatted(item6, "N0");
			stringBuilder6.AppendLine(ref handler);
		}
		double item7 = snapshot[35].totalMs;
		long item8 = snapshot[35].count;
		long item9 = snapshot[36].count;
		long item10 = snapshot[37].count;
		sb.AppendLine();
		sb.AppendLine("TryPushUncoveredDependencies:");
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
		handler.AppendLiteral("  Total time:                ");
		handler.AppendFormatted(item7, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item7 / 1000.0, "F2");
		handler.AppendLiteral("s)");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Calls:                     ");
		handler.AppendFormatted(item8, "N0");
		stringBuilder8.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Dependencies checked:      ");
		handler.AppendFormatted(item9, "N0");
		stringBuilder9.AppendLine(ref handler);
		if (item9 > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder10 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Already covered:           ");
			handler.AppendFormatted(item10, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted((double)item10 / (double)item9 * 100.0, "F1");
			handler.AppendLiteral("%)");
			stringBuilder10.AppendLine(ref handler);
		}
		long item11 = snapshot[84].count;
		long item12 = snapshot[85].count;
		long item13 = snapshot[86].count;
		long item14 = snapshot[87].count;
		long item15 = snapshot[88].count;
		if (item11 + item12 + item13 + item14 + item15 > 0)
		{
			sb.AppendLine("  Covered-by breakdown (cheapest check first):");
			stringBuilder = sb;
			StringBuilder stringBuilder11 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("    Completion cache:        ");
			handler.AppendFormatted(item11, "N0");
			stringBuilder11.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder12 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("    In-flight:               ");
			handler.AppendFormatted(item12, "N0");
			stringBuilder12.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder13 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("    Waiting for own deps:    ");
			handler.AppendFormatted(item13, "N0");
			stringBuilder13.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder14 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("    In queue (region scan):  ");
			handler.AppendFormatted(item14, "N0");
			stringBuilder14.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder15 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("    Not covered (pushed):    ");
			handler.AppendFormatted(item15, "N0");
			stringBuilder15.AppendLine(ref handler);
		}
		long item16 = snapshot[47].count;
		long item17 = snapshot[48].count;
		long num2 = item16 + item17;
		if (num2 > 0)
		{
			sb.AppendLine();
			sb.AppendLine("Extended-deps cache (avoids GetChunk in ExtendedDeps):");
			stringBuilder = sb;
			StringBuilder stringBuilder16 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Hits:                      ");
			handler.AppendFormatted(item16, "N0");
			stringBuilder16.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder17 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Misses:                    ");
			handler.AppendFormatted(item17, "N0");
			stringBuilder17.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder18 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
			handler.AppendLiteral("  Hit rate:                  ");
			handler.AppendFormatted((double)item16 / (double)num2 * 100.0, "F1");
			handler.AppendLiteral("%");
			stringBuilder18.AppendLine(ref handler);
		}
		long item18 = snapshot[89].count;
		long item19 = snapshot[90].count;
		long num3 = item18 + item19;
		if (num3 > 0)
		{
			sb.AppendLine();
			sb.AppendLine("Drain-area verdict cache (avoids the neighbour diamond scan):");
			stringBuilder = sb;
			StringBuilder stringBuilder19 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Hits:                      ");
			handler.AppendFormatted(item18, "N0");
			stringBuilder19.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder20 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Misses:                    ");
			handler.AppendFormatted(item19, "N0");
			stringBuilder20.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder21 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
			handler.AppendLiteral("  Hit rate:                  ");
			handler.AppendFormatted((double)item18 / (double)num3 * 100.0, "F1");
			handler.AppendLiteral("%");
			stringBuilder21.AppendLine(ref handler);
		}
	}

	internal static void AppendRegionFindingAndIdle(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		sb.AppendLine();
		sb.AppendLine("=== REGION FINDING & IDLE ===");
		sb.AppendLine();
		long item = snapshot[21].count;
		long item2 = snapshot[22].count;
		long num = item + item2;
		sb.AppendLine("Work items grabbed:");
		StringBuilder stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler;
		if (num > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder2 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Total:                     ");
			handler.AppendFormatted(num, "N0");
			stringBuilder2.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Processed:                 ");
			handler.AppendFormatted(item, "N0");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Failed (repushed):         ");
			handler.AppendFormatted(item2, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted((double)item2 / (double)num * 100.0, "F1");
			handler.AppendLiteral("%)");
			stringBuilder4.AppendLine(ref handler);
		}
		else
		{
			sb.AppendLine("  (no data yet)");
		}
		long item3 = snapshot[38].count;
		long item4 = snapshot[39].count;
		long item5 = snapshot[41].count;
		long item6 = snapshot[8].count;
		if (item3 + item4 + item5 > 0)
		{
			sb.AppendLine();
			sb.AppendLine("Pre-check (skips claim+prepare for items that would fail):");
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Caught by pre-check:       ");
			handler.AppendFormatted(item3, "N0");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Missed (failed later):     ");
			handler.AppendFormatted(item4, "N0");
			stringBuilder6.AppendLine(ref handler);
			if (item2 > 0)
			{
				stringBuilder = sb;
				StringBuilder stringBuilder7 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
				handler.AppendLiteral("  Catch rate:                ");
				handler.AppendFormatted((double)item3 / (double)item2 * 100.0, "F1");
				handler.AppendLiteral("%");
				stringBuilder7.AppendLine(ref handler);
			}
			stringBuilder = sb;
			StringBuilder stringBuilder8 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(39, 2, stringBuilder);
			handler.AppendLiteral("  Claim conflicts caught:    ");
			handler.AppendFormatted(item5, "N0");
			handler.AppendLiteral(" (missed ");
			handler.AppendFormatted(item6, "N0");
			handler.AppendLiteral(")");
			stringBuilder8.AppendLine(ref handler);
		}
		long item7 = snapshot[1].count;
		long item8 = snapshot[23].count;
		long item9 = snapshot[40].count;
		sb.AppendLine();
		sb.AppendLine("Region scanning:");
		stringBuilder = sb;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  FindAndClaimRegion calls:  ");
		handler.AppendFormatted(item7, "N0");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder10 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder);
		handler.AppendLiteral("  Regions scanned:           ");
		handler.AppendFormatted(item8, "N0");
		handler.AppendFormatted((item7 > 0) ? $" (avg {(double)item8 / (double)item7:F1} per call)" : "");
		stringBuilder10.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder11 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Empty regions cleaned up:  ");
		handler.AppendFormatted(item9, "N0");
		stringBuilder11.AppendLine(ref handler);
		long item10 = snapshot[24].count;
		long item11 = snapshot[25].count;
		long item12 = snapshot[26].count;
		long item13 = snapshot[27].count;
		long num2 = item10 + item11;
		if (num2 > 0)
		{
			sb.AppendLine();
			sb.AppendLine("EarliestWorkUnit cache:");
			stringBuilder = sb;
			StringBuilder stringBuilder12 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Hits:                      ");
			handler.AppendFormatted(item10, "N0");
			stringBuilder12.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder13 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Misses:                    ");
			handler.AppendFormatted(item11, "N0");
			stringBuilder13.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder14 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder);
			handler.AppendLiteral("  Hit rate:                  ");
			handler.AppendFormatted((double)item10 / (double)num2 * 100.0, "F1");
			handler.AppendLiteral("%");
			stringBuilder14.AppendLine(ref handler);
			if (item11 > 0)
			{
				stringBuilder = sb;
				StringBuilder stringBuilder15 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(45, 2, stringBuilder);
				handler.AppendLiteral("  Work lists scanned:        ");
				handler.AppendFormatted(item12, "N0");
				handler.AppendLiteral(" (avg ");
				handler.AppendFormatted((double)item12 / (double)item11, "F1");
				handler.AppendLiteral(" per miss)");
				stringBuilder15.AppendLine(ref handler);
			}
			stringBuilder = sb;
			StringBuilder stringBuilder16 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
			handler.AppendLiteral("  Locks acquired:            ");
			handler.AppendFormatted(item13, "N0");
			stringBuilder16.AppendLine(ref handler);
		}
		AppendFindRegionNullBreakdown(sb, snapshot);
		AppendWorkerIdleReasons(sb, snapshot);
		var (value, value2, value3) = GetCacheSizes();
		sb.AppendLine();
		sb.AppendLine("Cache sizes:");
		stringBuilder = sb;
		StringBuilder stringBuilder17 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Completion cache entries:  ");
		handler.AppendFormatted(value, "N0");
		stringBuilder17.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder18 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Active regions:            ");
		handler.AppendFormatted(value2, "N0");
		stringBuilder18.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder19 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Total regions:             ");
		handler.AppendFormatted(value3, "N0");
		stringBuilder19.AppendLine(ref handler);
	}

	private static void AppendFindRegionNullBreakdown(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		long item = snapshot[63].count;
		sb.AppendLine();
		sb.AppendLine("FindRegionWithWork returned null:");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Total null returns:        ");
		handler.AppendFormatted(item, "N0");
		stringBuilder2.AppendLine(ref handler);
		if (item != 0L)
		{
			long item2 = snapshot[64].count;
			long item3 = snapshot[65].count;
			long item4 = snapshot[66].count;
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  No active regions:         ");
			handler.AppendFormatted(item2, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item2 / (double)item, "F1");
			handler.AppendLiteral("%)");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  All regions empty:         ");
			handler.AppendFormatted(item4, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item4 / (double)item, "F1");
			handler.AppendLiteral("%)");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  All slots full (3/region): ");
			handler.AppendFormatted(item3, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item3 / (double)item, "F1");
			handler.AppendLiteral("%)");
			stringBuilder5.AppendLine(ref handler);
			long num = item2 + item4 + item3;
			long num2 = item - num;
			if (num2 > 0)
			{
				stringBuilder = sb;
				StringBuilder stringBuilder6 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
				handler.AppendLiteral("  Other / race conditions:   ");
				handler.AppendFormatted(num2, "N0");
				handler.AppendLiteral(" (");
				handler.AppendFormatted(100.0 * (double)num2 / (double)item, "F1");
				handler.AppendLiteral("%)");
				stringBuilder6.AppendLine(ref handler);
			}
			if ((double)item3 > (double)item * 0.5)
			{
				sb.AppendLine("  [flag] slots-full dominates — MaxThreadsPerRegion may be limiting throughput");
			}
		}
	}

	private static void AppendWorkerIdleReasons(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		long item = snapshot[67].count;
		long item2 = snapshot[68].count;
		long item3 = snapshot[69].count;
		long item4 = snapshot[70].count;
		long num = item + item2 + item3 + item4;
		sb.AppendLine();
		sb.AppendLine("Worker idle reasons:");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Total idle events:         ");
		handler.AppendFormatted(num, "N0");
		stringBuilder2.AppendLine(ref handler);
		if (num != 0L)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Work exists but blocked:   ");
			handler.AppendFormatted(item4, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item4 / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Items in-flight:           ");
			handler.AppendFormatted(item2, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item2 / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Items waiting on deps:     ");
			handler.AppendFormatted(item, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  No work anywhere:          ");
			handler.AppendFormatted(item3, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item3 / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder6.AppendLine(ref handler);
			if ((double)item4 > (double)num * 0.5)
			{
				sb.AppendLine("  [flag] work exists but threads can't claim slots (all slots full)");
			}
			if ((double)item > (double)num * 0.5)
			{
				sb.AppendLine("  [flag] items waiting on deps with nothing running to unblock them");
			}
			if ((double)item2 > (double)num * 0.5)
			{
				sb.AppendLine("  [flag] long-running in-flight items blocking progress");
			}
		}
	}

	internal static void AppendRegionMapCache(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		sb.AppendLine();
		sb.AppendLine("=== REGION MAP CACHE ===");
		sb.AppendLine();
		long item = snapshot[49].count;
		long item2 = snapshot[50].count;
		long num = item + item2;
		sb.AppendLine("Cache performance:");
		StringBuilder stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler;
		if (num > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder2 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Hits:                      ");
			handler.AppendFormatted(item, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder2.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
			handler.AppendLiteral("  Misses (full gen):         ");
			handler.AppendFormatted(item2, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item2 / (double)num, "F1");
			handler.AppendLiteral("%)");
			stringBuilder3.AppendLine(ref handler);
			if ((double)item2 / (double)num > 0.1)
			{
				sb.AppendLine("  [flag] miss rate elevated (>10%)");
			}
		}
		else
		{
			sb.AppendLine("  (no accesses yet)");
		}
		long item3 = snapshot[56].count;
		long item4 = snapshot[57].count;
		long item5 = snapshot[58].count;
		long item6 = snapshot[59].count;
		long item7 = snapshot[60].count;
		if (item3 + item4 + item5 + item6 + item7 > 0)
		{
			sb.AppendLine();
			sb.AppendLine("Cache misses by map type:");
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("  Landform:  ");
			handler.AppendFormatted(item3, "N0");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("  Upheaval:  ");
			handler.AppendFormatted(item4, "N0");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("  Ocean:     ");
			handler.AppendFormatted(item5, "N0");
			stringBuilder6.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder7 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("  Coastal:   ");
			handler.AppendFormatted(item6, "N0");
			stringBuilder7.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder8 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("  Climate:   ");
			handler.AppendFormatted(item7, "N0");
			stringBuilder8.AppendLine(ref handler);
		}
		double item8 = snapshot[51].totalMs;
		long item9 = snapshot[51].count;
		double item10 = snapshot[52].totalMs;
		long item11 = snapshot[52].count;
		sb.AppendLine();
		sb.AppendLine("Timing:");
		stringBuilder = sb;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(47, 4, stringBuilder);
		handler.AppendLiteral("  Lock wait:                 ");
		handler.AppendFormatted(item8, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item8 / 1000.0, "F2");
		handler.AppendLiteral("s) over ");
		handler.AppendFormatted(item9, "N0");
		handler.AppendLiteral(" waits");
		handler.AppendFormatted((item9 > 0) ? $", avg {item8 / (double)item9:F3}ms" : "");
		stringBuilder9.AppendLine(ref handler);
		if (item8 > 1000.0 || (item9 > 0 && item8 / (double)item9 > 5.0))
		{
			sb.AppendLine("  [flag] high lock contention");
		}
		stringBuilder = sb;
		StringBuilder stringBuilder10 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(53, 4, stringBuilder);
		handler.AppendLiteral("  Generation:                ");
		handler.AppendFormatted(item10, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item10 / 1000.0, "F2");
		handler.AppendLiteral("s) over ");
		handler.AppendFormatted(item11, "N0");
		handler.AppendLiteral(" generations");
		handler.AppendFormatted((item11 > 0) ? $", avg {item10 / (double)item11:F3}ms" : "");
		stringBuilder10.AppendLine(ref handler);
		AppendTerrainContext(sb, snapshot);
		AppendRegionMapPerTypeGeneration(sb, snapshot);
	}

	private static void AppendTerrainContext(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		double item = snapshot[53].totalMs;
		long item2 = snapshot[53].count;
		long item3 = snapshot[55].count;
		long num = item2 + item3;
		sb.AppendLine();
		sb.AppendLine("Terrain context creation:");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
		handler.AppendLiteral("  Cache hits:                ");
		handler.AppendFormatted(item3, "N0");
		handler.AppendLiteral(" (");
		handler.AppendFormatted((num > 0) ? (100.0 * (double)item3 / (double)num) : 0.0, "F1");
		handler.AppendLiteral("%)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Cache misses (created):    ");
		handler.AppendFormatted(item2, "N0");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(35, 3, stringBuilder);
		handler.AppendLiteral("  Total time:                ");
		handler.AppendFormatted(item, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item / 1000.0, "F2");
		handler.AppendLiteral("s)");
		handler.AppendFormatted((item2 > 0) ? $", avg {item / (double)item2:F3}ms" : "");
		stringBuilder4.AppendLine(ref handler);
		if (item2 > 0 && item / (double)item2 > 10.0)
		{
			sb.AppendLine("  [flag] slow context creation (>10ms avg)");
		}
	}

	private static void AppendRegionMapPerTypeGeneration(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		double item = snapshot[61].totalMs;
		long item2 = snapshot[61].count;
		double item3 = snapshot[62].totalMs;
		long item4 = snapshot[62].count;
		double item5 = snapshot[81].totalMs;
		long item6 = snapshot[81].count;
		double item7 = snapshot[82].totalMs;
		long item8 = snapshot[82].count;
		double item9 = snapshot[83].totalMs;
		long item10 = snapshot[83].count;
		if (item2 + item4 + item6 + item8 + item10 != 0L)
		{
			sb.AppendLine();
			sb.AppendLine("Generation by map type (upheaval+climate on thread-local generators, rest under the shared lock):");
			if (item2 > 0)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 3, stringBuilder);
				handler.AppendLiteral("  Coastal (blur 31): ");
				handler.AppendFormatted(item, "F2");
				handler.AppendLiteral("ms total, ");
				handler.AppendFormatted(item2, "N0");
				handler.AppendLiteral(" gens, ");
				handler.AppendFormatted(item / (double)item2, "F2");
				handler.AppendLiteral("ms avg");
				stringBuilder2.AppendLine(ref handler);
			}
			if (item4 > 0)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder3 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 3, stringBuilder);
				handler.AppendLiteral("  Landform:          ");
				handler.AppendFormatted(item3, "F2");
				handler.AppendLiteral("ms total, ");
				handler.AppendFormatted(item4, "N0");
				handler.AppendLiteral(" gens, ");
				handler.AppendFormatted(item3 / (double)item4, "F2");
				handler.AppendLiteral("ms avg");
				stringBuilder3.AppendLine(ref handler);
			}
			if (item8 > 0)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder4 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 3, stringBuilder);
				handler.AppendLiteral("  Ocean:             ");
				handler.AppendFormatted(item7, "F2");
				handler.AppendLiteral("ms total, ");
				handler.AppendFormatted(item8, "N0");
				handler.AppendLiteral(" gens, ");
				handler.AppendFormatted(item7 / (double)item8, "F2");
				handler.AppendLiteral("ms avg");
				stringBuilder4.AppendLine(ref handler);
			}
			if (item10 > 0)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder5 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 3, stringBuilder);
				handler.AppendLiteral("  Climate:           ");
				handler.AppendFormatted(item9, "F2");
				handler.AppendLiteral("ms total, ");
				handler.AppendFormatted(item10, "N0");
				handler.AppendLiteral(" gens, ");
				handler.AppendFormatted(item9 / (double)item10, "F2");
				handler.AppendLiteral("ms avg");
				stringBuilder5.AppendLine(ref handler);
			}
			if (item6 > 0)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder6 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 3, stringBuilder);
				handler.AppendLiteral("  Upheaval:          ");
				handler.AppendFormatted(item5, "F2");
				handler.AppendLiteral("ms total, ");
				handler.AppendFormatted(item6, "N0");
				handler.AppendLiteral(" gens, ");
				handler.AppendFormatted(item5 / (double)item6, "F2");
				handler.AppendLiteral("ms avg");
				stringBuilder6.AppendLine(ref handler);
			}
		}
	}

	internal static void AppendSpeculativePrewarming(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] snapshot)
	{
		long item = snapshot[71].count;
		long item2 = snapshot[72].count;
		long item3 = snapshot[73].count;
		long item4 = snapshot[74].count;
		long item5 = snapshot[75].count;
		long item6 = snapshot[76].count;
		sb.AppendLine();
		sb.AppendLine("=== SPECULATIVE PREWARMING ===");
		sb.AppendLine();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Targets produced:             ");
		handler.AppendFormatted(item, "N0");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Slope samples executed:       ");
		handler.AppendFormatted(item2, "N0");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Skipped (already in-flight):  ");
		handler.AppendFormatted(item3, "N0");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Skipped (not ready-to-run):   ");
		handler.AppendFormatted(item4, "N0");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Skipped (outside envelope):   ");
		handler.AppendFormatted(item5, "N0");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Consumed by demand:           ");
		handler.AppendFormatted(item6, "N0");
		stringBuilder7.AppendLine(ref handler);
		if (item2 > 0)
		{
			double num = (double)item6 / (double)item2 * 100.0;
			stringBuilder = sb;
			StringBuilder stringBuilder8 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(74, 1, stringBuilder);
			handler.AppendLiteral("  Hit rate:                     ");
			handler.AppendFormatted(num, "F1");
			handler.AppendLiteral("% of speculative chunks consumed by demand");
			stringBuilder8.AppendLine(ref handler);
			if (num < 10.0)
			{
				sb.AppendLine("  [flag] low hit rate — tune SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS and/or SPECULATIVE_PRODUCE_INTERVAL_MS");
			}
		}
		long item7 = snapshot[77].count;
		long item8 = snapshot[78].count;
		long item9 = snapshot[79].count;
		long item10 = snapshot[80].count;
		stringBuilder = sb;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Producer skip - already made: ");
		handler.AppendFormatted(item7, "N0");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder10 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Producer skip - demand-active:");
		handler.AppendFormatted(item8, "N0");
		stringBuilder10.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder11 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Producer skip - not ready:    ");
		handler.AppendFormatted(item9, "N0");
		stringBuilder11.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder12 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Drift-bias skip - behind:     ");
		handler.AppendFormatted(item10, "N0");
		stringBuilder12.AppendLine(ref handler);
	}

	internal static void AppendGcAndStutter(StringBuilder sb)
	{
		sb.AppendLine();
		sb.AppendLine("=== GC & STUTTER ===");
		sb.AppendLine();
		var (value, num, num2) = GetGCCollections();
		sb.AppendLine("GC collections (since profiler reset):");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Gen 0 (fast, small objects):  ");
		handler.AppendFormatted(value, "N0");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Gen 1 (medium):               ");
		handler.AppendFormatted(num, "N0");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder);
		handler.AppendLiteral("  Gen 2 (full GC):              ");
		handler.AppendFormatted(num2, "N0");
		stringBuilder4.AppendLine(ref handler);
		if (num2 > 0)
		{
			sb.AppendLine("  [flag] gen2 collections — likely source of major stutters");
		}
		else if (num > 10)
		{
			sb.AppendLine("  [flag] high gen1 collections — allocation pressure");
		}
		sb.AppendLine();
		sb.AppendLine("Operations exceeding frame thresholds (16ms/50ms/100ms):");
		(WorkCoordinatorOperation, double, long, long, long)[] stutterSnapshot = GetStutterSnapshot();
		WorkCoordinatorOperation[] array = new WorkCoordinatorOperation[13]
		{
			WorkCoordinatorOperation.PrepareWorkItem,
			WorkCoordinatorOperation.FindAndClaimRegion,
			WorkCoordinatorOperation.WorkerIdle,
			WorkCoordinatorOperation.ProcessOneWorkItemOverhead,
			WorkCoordinatorOperation.SignalCompletions,
			WorkCoordinatorOperation.RegisterDepsFirstPass,
			WorkCoordinatorOperation.RegisterDepsSecondPass,
			WorkCoordinatorOperation.TryPushUncoveredDeps,
			WorkCoordinatorOperation.PrepareWorkItemGetChunk,
			WorkCoordinatorOperation.PrepareWorkItemWorkUnitLogic,
			WorkCoordinatorOperation.PrepareWorkItemNeighborDeps,
			WorkCoordinatorOperation.PrepareWorkItemExtendedDeps,
			WorkCoordinatorOperation.PrepareWorkItemSlopeSampleCreate
		};
		bool flag = false;
		WorkCoordinatorOperation[] array2 = array;
		foreach (WorkCoordinatorOperation workCoordinatorOperation in array2)
		{
			(WorkCoordinatorOperation, double, long, long, long) tuple2 = stutterSnapshot[(int)workCoordinatorOperation];
			double item = tuple2.Item2;
			long item2 = tuple2.Item3;
			long item3 = tuple2.Item4;
			long item4 = tuple2.Item5;
			if (item2 != 0L || !(item <= 10.0))
			{
				flag = true;
				string value2;
				if (item4 > 0)
				{
					value2 = "  [major]";
				}
				else
				{
					value2 = ((item3 > 0) ? "  [stutter]" : "");
				}
				stringBuilder = sb;
				StringBuilder stringBuilder5 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(35, 6, stringBuilder);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(workCoordinatorOperation);
				handler.AppendLiteral(": max ");
				handler.AppendFormatted(item, "F2");
				handler.AppendLiteral("ms, 16ms+ ");
				handler.AppendFormatted(item2, "N0");
				handler.AppendLiteral(", 50ms+ ");
				handler.AppendFormatted(item3, "N0");
				handler.AppendLiteral(", 100ms+ ");
				handler.AppendFormatted(item4, "N0");
				handler.AppendFormatted(value2);
				stringBuilder5.AppendLine(ref handler);
			}
		}
		if (!flag)
		{
			sb.AppendLine("  (none significant)");
		}
	}
}
