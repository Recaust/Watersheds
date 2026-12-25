using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Threading;

namespace Watersheds.Profiling;

public static class GlobalTerrainSampleProfiler
{
	public enum SampleReason
	{
		Pipeline,
		GateFrontierFlood
	}

	public enum FrontierClassification
	{
		OutOfBounds,
		OceanMap,
		River,
		CacheHit,
		FullSample
	}

	public enum ConeFilterOutcome
	{
		Lowered,
		KeptInS,
		KeptFailOpenUnknown
	}

	public enum GateFloodOutcome
	{
		Success,
		FailedExhausted,
		FailedBudgetLimited
	}

	private sealed class ColumnSearchStats
	{
		public long BracketedColumns;

		public long BandWidthSum;

		public long BracketedEvalsSum;

		public long LinearStreamColumns;

		public long LinearStreamEvalsSum;

		public long LinearOtherColumns;

		public long LinearOtherEvalsSum;

		public readonly long[] BandWidthHistogram = new long[13];

		public readonly long[] BracketedEvalsHistogram = new long[13];
	}

	public sealed class ColumnSearchSnapshot
	{
		public long BracketedColumns;

		public long BandWidthSum;

		public long BracketedEvalsSum;

		public long LinearStreamColumns;

		public long LinearStreamEvalsSum;

		public long LinearOtherColumns;

		public long LinearOtherEvalsSum;

		public readonly long[] BandWidthHistogram = new long[13];

		public readonly long[] BracketedEvalsHistogram = new long[13];
	}

	private const int ReasonCount = 2;

	private const int FrontierClassificationCount = 5;

	private const int ConeFilterOutcomeCount = 3;

	private const int GateFloodOutcomeCount = 3;

	[ThreadStatic]
	private static long[] _threadSampleCounts;

	private static readonly ConcurrentBag<long[]> AllThreadSampleCounts = new ConcurrentBag<long[]>();

	[ThreadStatic]
	private static SampleReason _currentReason;

	private static long _generatedChunkCount;

	private static readonly long[] FrontierClassifications = new long[5];

	private static long _smallStreamPossible;

	private static long _smallPruned;

	private static long _largeStreamPossible;

	private static long _largePruned;

	private static readonly long[] ConeFilterOutcomes = new long[3];

	private static readonly long[] GateFloodOutcomes = new long[3];

	private static long _gateByproductTrueVerdicts;

	private static long _gateByproductFalseVerdicts;

	private static long _apronComputed;

	private static long _apronCacheHits;

	private static long _apronCellKept;

	private static long _apronCellPruned;

	private static long _apronConsumeFailOpen;

	public const int ColumnSearchHistogramBuckets = 13;

	[ThreadStatic]
	private static ColumnSearchStats _threadColumnSearchStats;

	private static readonly ConcurrentBag<ColumnSearchStats> AllColumnSearchStats = new ConcurrentBag<ColumnSearchStats>();

	[Conditional("DEBUG")]
	public static void RecordHeightSample()
	{
		long[] array = _threadSampleCounts;
		if (array == null)
		{
			array = (_threadSampleCounts = new long[2]);
			AllThreadSampleCounts.Add(array);
		}
		array[(int)_currentReason]++;
	}

	[Conditional("DEBUG")]
	public static void SetReason(SampleReason reason)
	{
		_currentReason = reason;
	}

	[Conditional("DEBUG")]
	public static void ClearReason()
	{
		_currentReason = SampleReason.Pipeline;
	}

	[Conditional("DEBUG")]
	public static void RecordGeneratedChunk()
	{
		Interlocked.Increment(ref _generatedChunkCount);
	}

	[Conditional("DEBUG")]
	public static void RecordFrontierClassification(FrontierClassification classification)
	{
		Interlocked.Increment(ref FrontierClassifications[(int)classification]);
	}

	[Conditional("DEBUG")]
	public static void RecordReachabilityVerdict(bool isStreamPossible, bool isLargeScale)
	{
		if (isLargeScale)
		{
			if (isStreamPossible)
			{
				Interlocked.Increment(ref _largeStreamPossible);
			}
			else
			{
				Interlocked.Increment(ref _largePruned);
			}
		}
		else if (isStreamPossible)
		{
			Interlocked.Increment(ref _smallStreamPossible);
		}
		else
		{
			Interlocked.Increment(ref _smallPruned);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordConeFilter(ConeFilterOutcome outcome)
	{
		Interlocked.Increment(ref ConeFilterOutcomes[(int)outcome]);
	}

	[Conditional("DEBUG")]
	public static void RecordGateFloodOutcome(GateFloodOutcome outcome)
	{
		Interlocked.Increment(ref GateFloodOutcomes[(int)outcome]);
	}

	[Conditional("DEBUG")]
	public static void RecordGateVerdictByproducts(int trueVerdicts, int falseVerdicts)
	{
		if (trueVerdicts > 0)
		{
			Interlocked.Add(ref _gateByproductTrueVerdicts, trueVerdicts);
		}
		if (falseVerdicts > 0)
		{
			Interlocked.Add(ref _gateByproductFalseVerdicts, falseVerdicts);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordApronComputeOutcome(bool computed)
	{
		if (computed)
		{
			Interlocked.Increment(ref _apronComputed);
		}
		else
		{
			Interlocked.Increment(ref _apronCacheHits);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordApronCell(bool pruned)
	{
		if (pruned)
		{
			Interlocked.Increment(ref _apronCellPruned);
		}
		else
		{
			Interlocked.Increment(ref _apronCellKept);
		}
	}

	[Conditional("DEBUG")]
	public static void RecordApronConsumeFailOpen()
	{
		Interlocked.Increment(ref _apronConsumeFailOpen);
	}

	[Conditional("DEBUG")]
	public static void RecordBracketedColumnSearch(int uncertainBandWidth, int ysEvaluated)
	{
		ColumnSearchStats columnSearchStats = GetColumnSearchStats();
		columnSearchStats.BracketedColumns++;
		columnSearchStats.BandWidthSum += uncertainBandWidth;
		columnSearchStats.BracketedEvalsSum += ysEvaluated;
		columnSearchStats.BandWidthHistogram[ColumnSearchBucket(uncertainBandWidth)]++;
		columnSearchStats.BracketedEvalsHistogram[ColumnSearchBucket(ysEvaluated)]++;
	}

	[Conditional("DEBUG")]
	public static void RecordLinearColumnSearch(int ysEvaluated, bool streamInfluenced)
	{
		ColumnSearchStats columnSearchStats = GetColumnSearchStats();
		if (streamInfluenced)
		{
			columnSearchStats.LinearStreamColumns++;
			columnSearchStats.LinearStreamEvalsSum += ysEvaluated;
		}
		else
		{
			columnSearchStats.LinearOtherColumns++;
			columnSearchStats.LinearOtherEvalsSum += ysEvaluated;
		}
	}

	private static ColumnSearchStats GetColumnSearchStats()
	{
		ColumnSearchStats columnSearchStats = _threadColumnSearchStats;
		if (columnSearchStats == null)
		{
			columnSearchStats = (_threadColumnSearchStats = new ColumnSearchStats());
			AllColumnSearchStats.Add(columnSearchStats);
		}
		return columnSearchStats;
	}

	private static int ColumnSearchBucket(int value)
	{
		if (value > 0)
		{
			return Math.Min(BitOperations.Log2((uint)value) + 1, 12);
		}
		return 0;
	}

	public static string ColumnSearchBucketLabel(int bucket)
	{
		if (bucket <= 0)
		{
			return "0";
		}
		if (bucket < 12)
		{
			int num = 1 << bucket - 1;
			int num2 = (1 << bucket) - 1;
			if (num == num2)
			{
				return $"{num}";
			}
			return $"{num}-{num2}";
		}
		return $"{2048}+";
	}

	public static (long pipelineSamples, long gateFloodSamples, long generatedChunks, long[] frontierClassifications) GetSnapshot()
	{
		long num = 0L;
		long num2 = 0L;
		foreach (long[] allThreadSampleCount in AllThreadSampleCounts)
		{
			num += Volatile.Read(in allThreadSampleCount[0]);
			num2 += Volatile.Read(in allThreadSampleCount[1]);
		}
		long[] array = new long[5];
		for (int i = 0; i < 5; i++)
		{
			array[i] = Volatile.Read(in FrontierClassifications[i]);
		}
		return (pipelineSamples: num, gateFloodSamples: num2, generatedChunks: Volatile.Read(in _generatedChunkCount), frontierClassifications: array);
	}

	public static (long smallStreamPossible, long smallPruned, long largeStreamPossible, long largePruned, long[] coneFilterOutcomes) GetGateSnapshot()
	{
		long[] array = new long[3];
		for (int i = 0; i < 3; i++)
		{
			array[i] = Volatile.Read(in ConeFilterOutcomes[i]);
		}
		return (smallStreamPossible: Volatile.Read(in _smallStreamPossible), smallPruned: Volatile.Read(in _smallPruned), largeStreamPossible: Volatile.Read(in _largeStreamPossible), largePruned: Volatile.Read(in _largePruned), coneFilterOutcomes: array);
	}

	public static (long[] floodOutcomes, long byproductTrue, long byproductFalse) GetGateFloodSnapshot()
	{
		long[] array = new long[3];
		for (int i = 0; i < 3; i++)
		{
			array[i] = Volatile.Read(in GateFloodOutcomes[i]);
		}
		return (floodOutcomes: array, byproductTrue: Volatile.Read(in _gateByproductTrueVerdicts), byproductFalse: Volatile.Read(in _gateByproductFalseVerdicts));
	}

	public static (long apronComputed, long apronCacheHits) GetApronSnapshot()
	{
		return (apronComputed: Volatile.Read(in _apronComputed), apronCacheHits: Volatile.Read(in _apronCacheHits));
	}

	public static (long cellKept, long cellPruned, long consumeFailOpen) GetApronConsumeSnapshot()
	{
		return (cellKept: Volatile.Read(in _apronCellKept), cellPruned: Volatile.Read(in _apronCellPruned), consumeFailOpen: Volatile.Read(in _apronConsumeFailOpen));
	}

	public static ColumnSearchSnapshot GetColumnSearchSnapshot()
	{
		ColumnSearchSnapshot columnSearchSnapshot = new ColumnSearchSnapshot();
		foreach (ColumnSearchStats allColumnSearchStat in AllColumnSearchStats)
		{
			columnSearchSnapshot.BracketedColumns += Volatile.Read(in allColumnSearchStat.BracketedColumns);
			columnSearchSnapshot.BandWidthSum += Volatile.Read(in allColumnSearchStat.BandWidthSum);
			columnSearchSnapshot.BracketedEvalsSum += Volatile.Read(in allColumnSearchStat.BracketedEvalsSum);
			columnSearchSnapshot.LinearStreamColumns += Volatile.Read(in allColumnSearchStat.LinearStreamColumns);
			columnSearchSnapshot.LinearStreamEvalsSum += Volatile.Read(in allColumnSearchStat.LinearStreamEvalsSum);
			columnSearchSnapshot.LinearOtherColumns += Volatile.Read(in allColumnSearchStat.LinearOtherColumns);
			columnSearchSnapshot.LinearOtherEvalsSum += Volatile.Read(in allColumnSearchStat.LinearOtherEvalsSum);
			for (int i = 0; i < 13; i++)
			{
				columnSearchSnapshot.BandWidthHistogram[i] += Volatile.Read(in allColumnSearchStat.BandWidthHistogram[i]);
				columnSearchSnapshot.BracketedEvalsHistogram[i] += Volatile.Read(in allColumnSearchStat.BracketedEvalsHistogram[i]);
			}
		}
		return columnSearchSnapshot;
	}

	public static void Reset()
	{
		foreach (long[] allThreadSampleCount in AllThreadSampleCounts)
		{
			for (int i = 0; i < allThreadSampleCount.Length; i++)
			{
				Interlocked.Exchange(ref allThreadSampleCount[i], 0L);
			}
		}
		Interlocked.Exchange(ref _generatedChunkCount, 0L);
		for (int j = 0; j < 5; j++)
		{
			Interlocked.Exchange(ref FrontierClassifications[j], 0L);
		}
		Interlocked.Exchange(ref _smallStreamPossible, 0L);
		Interlocked.Exchange(ref _smallPruned, 0L);
		Interlocked.Exchange(ref _largeStreamPossible, 0L);
		Interlocked.Exchange(ref _largePruned, 0L);
		for (int k = 0; k < 3; k++)
		{
			Interlocked.Exchange(ref ConeFilterOutcomes[k], 0L);
		}
		for (int l = 0; l < 3; l++)
		{
			Interlocked.Exchange(ref GateFloodOutcomes[l], 0L);
		}
		Interlocked.Exchange(ref _gateByproductTrueVerdicts, 0L);
		Interlocked.Exchange(ref _gateByproductFalseVerdicts, 0L);
		Interlocked.Exchange(ref _apronComputed, 0L);
		Interlocked.Exchange(ref _apronCacheHits, 0L);
		Interlocked.Exchange(ref _apronCellKept, 0L);
		Interlocked.Exchange(ref _apronCellPruned, 0L);
		Interlocked.Exchange(ref _apronConsumeFailOpen, 0L);
		foreach (ColumnSearchStats allColumnSearchStat in AllColumnSearchStats)
		{
			Interlocked.Exchange(ref allColumnSearchStat.BracketedColumns, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.BandWidthSum, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.BracketedEvalsSum, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.LinearStreamColumns, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.LinearStreamEvalsSum, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.LinearOtherColumns, 0L);
			Interlocked.Exchange(ref allColumnSearchStat.LinearOtherEvalsSum, 0L);
			for (int m = 0; m < 13; m++)
			{
				Interlocked.Exchange(ref allColumnSearchStat.BandWidthHistogram[m], 0L);
				Interlocked.Exchange(ref allColumnSearchStat.BracketedEvalsHistogram[m], 0L);
			}
		}
	}

	public static string GetReport()
	{
		(long pipelineSamples, long gateFloodSamples, long generatedChunks, long[] frontierClassifications) snapshot = GetSnapshot();
		long item = snapshot.pipelineSamples;
		long item2 = snapshot.gateFloodSamples;
		long item3 = snapshot.generatedChunks;
		long[] item4 = snapshot.frontierClassifications;
		long num = item + item2;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("=== TERRAIN SAMPLING (height-column evaluations) ===");
		stringBuilder.AppendLine();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("  Total height-column samples:   ");
		handler.AppendFormatted(num, "N0");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("  Generated game chunks:         ");
		handler.AppendFormatted(item3, "N0");
		stringBuilder4.AppendLine(ref handler);
		if (item3 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 1, stringBuilder2);
			handler.AppendLiteral("  *** SAMPLES / CHUNK:           ");
			handler.AppendFormatted((double)num / (double)item3, "F1");
			handler.AppendLiteral(" ***");
			stringBuilder5.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("  (no generated chunks recorded yet)");
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Attribution:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("    Pipeline (incl. apron):      ");
		handler.AppendFormatted(item, "N0");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("    Gate frontier flood:         ");
		handler.AppendFormatted(item2, "N0");
		stringBuilder7.AppendLine(ref handler);
		if (num > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
			handler.AppendLiteral("    Gate flood share:            ");
			handler.AppendFormatted(100.0 * (double)item2 / (double)num, "F1");
			handler.AppendLiteral("%");
			stringBuilder8.AppendLine(ref handler);
		}
		stringBuilder.AppendLine();
		long num2 = item4[0];
		long num3 = item4[1];
		long num4 = item4[2];
		long num5 = item4[3];
		long num6 = item4[4];
		long num7 = num2 + num3 + num4 + num5 + num6;
		stringBuilder.AppendLine("  Gate frontier classification:");
		if (num7 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("    Out-of-bounds (free):        ");
			handler.AppendFormatted(num2, "N0");
			stringBuilder9.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder10 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("    Ocean map (free):            ");
			handler.AppendFormatted(num3, "N0");
			stringBuilder10.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("    River (free):                ");
			handler.AppendFormatted(num4, "N0");
			stringBuilder11.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder12 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("    Cache hit (free):            ");
			handler.AppendFormatted(num5, "N0");
			stringBuilder12.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder13 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("    Full sample (paid):          ");
			handler.AppendFormatted(num6, "N0");
			stringBuilder13.AppendLine(ref handler);
			double value = 100.0 * (double)(num7 - num6) / (double)num7;
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder14 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
			handler.AppendLiteral("    % classified WITHOUT sample: ");
			handler.AppendFormatted(value, "F1");
			handler.AppendLiteral("%");
			stringBuilder14.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("    (no frontier classifications recorded yet — gate inactive)");
		}
		var (num8, num9, num10, num11, array) = GetGateSnapshot();
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Reachability tiers (chunks classified by the gate):");
		long num12 = num8 + num9;
		long num13 = num10 + num11;
		if (num12 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder15 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Small in-S (full pipeline):  ");
			handler.AppendFormatted(num8, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num8 / (double)num12, "F1");
			handler.AppendLiteral("%)");
			stringBuilder15.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder16 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Small pruned (to floor):     ");
			handler.AppendFormatted(num9, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num9 / (double)num12, "F1");
			handler.AppendLiteral("%)");
			stringBuilder16.AppendLine(ref handler);
		}
		if (num13 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder17 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Large in-S (full pipeline):  ");
			handler.AppendFormatted(num10, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num10 / (double)num13, "F1");
			handler.AppendLiteral("%)");
			stringBuilder17.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder18 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Large pruned (to floor):     ");
			handler.AppendFormatted(num11, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num11 / (double)num13, "F1");
			handler.AppendLiteral("%)");
			stringBuilder18.AppendLine(ref handler);
		}
		if (num12 == 0L && num13 == 0L)
		{
			stringBuilder.AppendLine("    (no reachability verdicts recorded yet — gate inactive)");
		}
		long num14 = array[0];
		long num15 = array[1];
		long num16 = array[2];
		long num17 = num14 + num15 + num16;
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Cone (breadth) filter on prunable extended deps:");
		if (num17 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder19 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Lowered (pruning fired):     ");
			handler.AppendFormatted(num14, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num14 / (double)num17, "F1");
			handler.AppendLiteral("%)");
			stringBuilder19.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder20 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Kept (dep in-S):             ");
			handler.AppendFormatted(num15, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num15 / (double)num17, "F1");
			handler.AppendLiteral("%)");
			stringBuilder20.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder21 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Kept (unknown, failed open): ");
			handler.AppendFormatted(num16, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num16 / (double)num17, "F1");
			handler.AppendLiteral("%)");
			stringBuilder21.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("    (no prunable extended deps evaluated yet)");
		}
		(long[] floodOutcomes, long byproductTrue, long byproductFalse) gateFloodSnapshot = GetGateFloodSnapshot();
		long[] item5 = gateFloodSnapshot.floodOutcomes;
		long item6 = gateFloodSnapshot.byproductTrue;
		long item7 = gateFloodSnapshot.byproductFalse;
		long num18 = item5[0];
		long num19 = item5[1];
		long num20 = item5[2];
		long num21 = num18 + num19 + num20;
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Gate verdict floods and byproducts (feed the cone filter's memo):");
		if (num21 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder22 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Flood success (in-S):        ");
			handler.AppendFormatted(num18, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num18 / (double)num21, "F1");
			handler.AppendLiteral("%)");
			stringBuilder22.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder23 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Failed, basin exhausted:     ");
			handler.AppendFormatted(num19, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num19 / (double)num21, "F1");
			handler.AppendLiteral("%)");
			stringBuilder23.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder24 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(62, 2, stringBuilder2);
			handler.AppendLiteral("    Failed, budget-limited:      ");
			handler.AppendFormatted(num20, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)num20 / (double)num21, "F1");
			handler.AppendLiteral("%, no byproducts derivable)");
			stringBuilder24.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder25 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(48, 2, stringBuilder2);
			handler.AppendLiteral("    Byproduct TRUE verdicts:     ");
			handler.AppendFormatted(item6, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted((num18 > 0) ? ((double)item6 / (double)num18) : 0.0, "F1");
			handler.AppendLiteral(" per success)");
			stringBuilder25.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder26 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(58, 2, stringBuilder2);
			handler.AppendLiteral("    Byproduct FALSE verdicts:    ");
			handler.AppendFormatted(item7, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted((num19 > 0) ? ((double)item7 / (double)num19) : 0.0, "F1");
			handler.AppendLiteral(" per exhausted failure)");
			stringBuilder26.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("    (no verdict floods recorded yet — all ceiling checks hit the memo)");
		}
		(long apronComputed, long apronCacheHits) apronSnapshot = GetApronSnapshot();
		long item8 = apronSnapshot.apronComputed;
		long item9 = apronSnapshot.apronCacheHits;
		long num22 = item8 + item9;
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Barrier-aware apron precompute (step 2a):");
		if (num22 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder27 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Computed (fresh flood):      ");
			handler.AppendFormatted(item8, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item8 / (double)num22, "F1");
			handler.AppendLiteral("%)");
			stringBuilder27.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder28 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
			handler.AppendLiteral("    Cache hit (amortised):       ");
			handler.AppendFormatted(item9, "N0");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(100.0 * (double)item9 / (double)num22, "F1");
			handler.AppendLiteral("%)");
			stringBuilder28.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("    (no apron precomputes recorded — gate inactive)");
		}
		(long cellKept, long cellPruned, long consumeFailOpen) apronConsumeSnapshot = GetApronConsumeSnapshot();
		long item10 = apronConsumeSnapshot.cellKept;
		long item11 = apronConsumeSnapshot.cellPruned;
		long item12 = apronConsumeSnapshot.consumeFailOpen;
		long num23 = item10 + item11;
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  Barrier-aware apron consumer (step 2b):");
		if (num23 > 0 || item12 > 0)
		{
			if (num23 > 0)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder29 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
				handler.AppendLiteral("    Cells kept (reachable):      ");
				handler.AppendFormatted(item10, "N0");
				handler.AppendLiteral(" (");
				handler.AppendFormatted(100.0 * (double)item10 / (double)num23, "F1");
				handler.AppendLiteral("%)");
				stringBuilder29.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder30 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
				handler.AppendLiteral("    Cells pruned (behind wall):  ");
				handler.AppendFormatted(item11, "N0");
				handler.AppendLiteral(" (");
				handler.AppendFormatted(100.0 * (double)item11 / (double)num23, "F1");
				handler.AppendLiteral("%)");
				stringBuilder30.AppendLine(ref handler);
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder31 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
			handler.AppendLiteral("    Fail-open (no mask, diamond): ");
			handler.AppendFormatted(item12, "N0");
			stringBuilder31.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("    (no apron deps consumed yet)");
		}
		AppendColumnSearchSection(stringBuilder);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("(Sample count is a perf metric, not a determinism oracle — it varies with");
		stringBuilder.AppendLine(" cache state and visit order; world output stays deterministic. Compare means.)");
		return stringBuilder.ToString();
	}

	private static void AppendColumnSearchSection(StringBuilder sb)
	{
		ColumnSearchSnapshot columnSearchSnapshot = GetColumnSearchSnapshot();
		long num = columnSearchSnapshot.BracketedColumns + columnSearchSnapshot.LinearStreamColumns + columnSearchSnapshot.LinearOtherColumns;
		sb.AppendLine();
		sb.AppendLine("  Column height search (bracketed vs linear fallback):");
		if (num == 0L)
		{
			sb.AppendLine("    (no column height searches recorded yet)");
			return;
		}
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder);
		handler.AppendLiteral("    Bracketed columns:           ");
		handler.AppendFormatted(columnSearchSnapshot.BracketedColumns, "N0");
		handler.AppendLiteral(" (");
		handler.AppendFormatted(100.0 * (double)columnSearchSnapshot.BracketedColumns / (double)num, "F1");
		handler.AppendLiteral("%)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder);
		handler.AppendLiteral("    Linear fallback (stream):    ");
		handler.AppendFormatted(columnSearchSnapshot.LinearStreamColumns, "N0");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder);
		handler.AppendLiteral("    Linear fallback (other):     ");
		handler.AppendFormatted(columnSearchSnapshot.LinearOtherColumns, "N0");
		stringBuilder4.AppendLine(ref handler);
		if (columnSearchSnapshot.BracketedColumns > 0)
		{
			double value = (double)columnSearchSnapshot.BandWidthSum / (double)columnSearchSnapshot.BracketedColumns;
			double value2 = (double)columnSearchSnapshot.BracketedEvalsSum / (double)columnSearchSnapshot.BracketedColumns;
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(48, 1, stringBuilder);
			handler.AppendLiteral("    Uncertain band width:        mean ");
			handler.AppendFormatted(value, "F1");
			handler.AppendLiteral(" Ys/column");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder = sb;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(48, 1, stringBuilder);
			handler.AppendLiteral("    Band Ys evaluated:           mean ");
			handler.AppendFormatted(value2, "F1");
			handler.AppendLiteral(" Ys/column");
			stringBuilder6.AppendLine(ref handler);
			if (columnSearchSnapshot.BandWidthSum > 0)
			{
				stringBuilder = sb;
				StringBuilder stringBuilder7 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(75, 1, stringBuilder);
				handler.AppendLiteral("    Evaluated share of band:     ");
				handler.AppendFormatted(100.0 * (double)columnSearchSnapshot.BracketedEvalsSum / (double)columnSearchSnapshot.BandWidthSum, "F1");
				handler.AppendLiteral("% (what an in-band search could still cut)");
				stringBuilder7.AppendLine(ref handler);
			}
		}
		if (columnSearchSnapshot.LinearStreamColumns > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder8 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(48, 1, stringBuilder);
			handler.AppendLiteral("    Linear (stream) Ys eval'd:   mean ");
			handler.AppendFormatted((double)columnSearchSnapshot.LinearStreamEvalsSum / (double)columnSearchSnapshot.LinearStreamColumns, "F1");
			handler.AppendLiteral(" Ys/column");
			stringBuilder8.AppendLine(ref handler);
		}
		if (columnSearchSnapshot.LinearOtherColumns > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder9 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(48, 1, stringBuilder);
			handler.AppendLiteral("    Linear (other) Ys eval'd:    mean ");
			handler.AppendFormatted((double)columnSearchSnapshot.LinearOtherEvalsSum / (double)columnSearchSnapshot.LinearOtherColumns, "F1");
			handler.AppendLiteral(" Ys/column");
			stringBuilder9.AppendLine(ref handler);
		}
		AppendColumnSearchHistogram(sb, "Uncertain band width distribution (Ys)", columnSearchSnapshot.BandWidthHistogram, columnSearchSnapshot.BracketedColumns);
		AppendColumnSearchHistogram(sb, "Band Ys evaluated distribution (Ys)", columnSearchSnapshot.BracketedEvalsHistogram, columnSearchSnapshot.BracketedColumns);
	}

	private static void AppendColumnSearchHistogram(StringBuilder sb, string title, long[] histogram, long total)
	{
		if (total <= 0)
		{
			return;
		}
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder);
		handler.AppendLiteral("    ");
		handler.AppendFormatted(title);
		handler.AppendLiteral(":");
		stringBuilder2.AppendLine(ref handler);
		long num = 0L;
		for (int i = 0; i < 13; i++)
		{
			num += histogram[i];
			if (histogram[i] != 0L)
			{
				string value = ColumnSearchBucketLabel(i);
				stringBuilder = sb;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(19, 4, stringBuilder);
				handler.AppendLiteral("      ");
				handler.AppendFormatted<string>(value, 9);
				handler.AppendLiteral(": ");
				handler.AppendFormatted(histogram[i], 13, "N0");
				handler.AppendLiteral(" (");
				handler.AppendFormatted(100.0 * (double)histogram[i] / (double)total, 5, "F1");
				handler.AppendLiteral("%, cum ");
				handler.AppendFormatted(100.0 * (double)num / (double)total, 5, "F1");
				handler.AppendLiteral("%)");
				stringBuilder3.AppendLine(ref handler);
			}
		}
	}
}
