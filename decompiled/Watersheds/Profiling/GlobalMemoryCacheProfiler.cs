using System;
using System.Text;
using System.Threading;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Storage;

namespace Watersheds.Profiling;

public static class GlobalMemoryCacheProfiler
{
	private static readonly long[] chunkDbReloads = new long[3];

	private static readonly long[] chunkCapacityEvictions = new long[3];

	private static readonly long[] chunkWavefrontRetires = new long[3];

	private static readonly long[] chunkIdleRetires = new long[3];

	private static readonly long[] streamMapRetires = new long[3];

	private static readonly long[] streamMapCapacityDrops = new long[3];

	private static readonly long[] streamMapRebuilds = new long[3];

	private static readonly long[] streamMapRebuildMs = new long[3];

	private static readonly long[] streamMapDiskLoads = new long[3];

	private static long chunkFlushBatchCommits;

	private static long chunkFlushRowsWritten;

	private static long chunkFlushRowsStillResident;

	private static readonly long[] chunkCacheOverCapacity = new long[3];

	private static readonly long[] pressureMsByLevel = new long[3];

	private static long currentPressureLevel;

	private static long prewarmingSkippedUnderPressure;

	private static long workStartsHeldBack;

	private static long workingSetDoesNotFit;

	private static long startedAtTicks = DateTime.UtcNow.Ticks;

	private const long ThrashReloadsPerWindow = 1000L;

	private const double ThrashRatioLow = 0.7;

	private const double ThrashRatioHigh = 1.3;

	private static long thrashWindowStartTicks = DateTime.UtcNow.Ticks;

	private static long thrashWindowStartReloads;

	private static long thrashWindowStartEvictions;

	private static int thrashWindowInUse;

	public static void RecordChunkDbReload(ChunkScale scale)
	{
		Interlocked.Increment(ref chunkDbReloads[(int)scale]);
	}

	public static void RecordChunkDrop(ChunkScale scale, ChunkDropReason reason)
	{
		switch (reason)
		{
		case ChunkDropReason.WavefrontPassed:
			Interlocked.Increment(ref chunkWavefrontRetires[(int)scale]);
			break;
		case ChunkDropReason.Idle:
			Interlocked.Increment(ref chunkIdleRetires[(int)scale]);
			break;
		default:
			Interlocked.Increment(ref chunkCapacityEvictions[(int)scale]);
			break;
		}
	}

	public static void RecordStreamMapRetires(ChunkScale scale, int count)
	{
		Interlocked.Add(ref streamMapRetires[(int)scale], count);
	}

	public static void RecordStreamMapCapacityDrop(ChunkScale scale)
	{
		Interlocked.Increment(ref streamMapCapacityDrops[(int)scale]);
	}

	public static void RecordStreamMapRebuild(ChunkScale scale, double elapsedMs)
	{
		Interlocked.Increment(ref streamMapRebuilds[(int)scale]);
		Interlocked.Add(ref streamMapRebuildMs[(int)scale], (long)elapsedMs);
	}

	public static void RecordStreamMapDiskLoad(ChunkScale scale)
	{
		Interlocked.Increment(ref streamMapDiskLoads[(int)scale]);
	}

	public static void RecordChunkFlushBatch(int rowCount)
	{
		Interlocked.Increment(ref chunkFlushBatchCommits);
		Interlocked.Add(ref chunkFlushRowsWritten, rowCount);
	}

	public static void RecordChunkFlushRowStillResident()
	{
		Interlocked.Increment(ref chunkFlushRowsStillResident);
	}

	public static void RecordChunkCacheOverCapacity(ChunkScale scale, int overBudgetKiB)
	{
		Interlocked.Exchange(ref chunkCacheOverCapacity[(int)scale], overBudgetKiB);
	}

	public static void RecordPressureWindow(GenerationPressureLevel level, long elapsedMs)
	{
		if (elapsedMs > 0)
		{
			Interlocked.Add(ref pressureMsByLevel[(int)level], elapsedMs);
		}
	}

	public static void RecordPressureLevel(GenerationPressureLevel level)
	{
		Interlocked.Exchange(ref currentPressureLevel, (long)level);
	}

	public static void RecordPrewarmingSkippedUnderPressure()
	{
		Interlocked.Increment(ref prewarmingSkippedUnderPressure);
	}

	public static void RecordWorkStartHeldBack()
	{
		Interlocked.Increment(ref workStartsHeldBack);
	}

	public static void RecordWorkingSetDoesNotFit()
	{
		Interlocked.Exchange(ref workingSetDoesNotFit, 1L);
	}

	public static void Reset()
	{
		for (int i = 0; i < 3; i++)
		{
			Interlocked.Exchange(ref chunkDbReloads[i], 0L);
			Interlocked.Exchange(ref chunkCapacityEvictions[i], 0L);
			Interlocked.Exchange(ref chunkWavefrontRetires[i], 0L);
			Interlocked.Exchange(ref chunkIdleRetires[i], 0L);
			Interlocked.Exchange(ref streamMapRetires[i], 0L);
			Interlocked.Exchange(ref streamMapCapacityDrops[i], 0L);
			Interlocked.Exchange(ref streamMapRebuilds[i], 0L);
			Interlocked.Exchange(ref streamMapRebuildMs[i], 0L);
			Interlocked.Exchange(ref streamMapDiskLoads[i], 0L);
			Interlocked.Exchange(ref chunkCacheOverCapacity[i], 0L);
		}
		for (int j = 0; j < pressureMsByLevel.Length; j++)
		{
			Interlocked.Exchange(ref pressureMsByLevel[j], 0L);
		}
		Interlocked.Exchange(ref chunkFlushBatchCommits, 0L);
		Interlocked.Exchange(ref chunkFlushRowsWritten, 0L);
		Interlocked.Exchange(ref chunkFlushRowsStillResident, 0L);
		Interlocked.Exchange(ref prewarmingSkippedUnderPressure, 0L);
		Interlocked.Exchange(ref workStartsHeldBack, 0L);
		Interlocked.Exchange(ref startedAtTicks, DateTime.UtcNow.Ticks);
		ResetThrashWindow();
	}

	public static MemoryCacheSnapshot GetSnapshot()
	{
		ScaleMemoryCacheCounters[] array = new ScaleMemoryCacheCounters[3];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new ScaleMemoryCacheCounters
			{
				Scale = (ChunkScale)i,
				ChunkDbReloads = Volatile.Read(in chunkDbReloads[i]),
				ChunkCapacityEvictions = Volatile.Read(in chunkCapacityEvictions[i]),
				ChunkWavefrontRetires = Volatile.Read(in chunkWavefrontRetires[i]),
				ChunkIdleRetires = Volatile.Read(in chunkIdleRetires[i]),
				StreamMapRetires = Volatile.Read(in streamMapRetires[i]),
				StreamMapCapacityDrops = Volatile.Read(in streamMapCapacityDrops[i]),
				StreamMapRebuilds = Volatile.Read(in streamMapRebuilds[i]),
				StreamMapRebuildMs = Volatile.Read(in streamMapRebuildMs[i]),
				StreamMapDiskLoads = Volatile.Read(in streamMapDiskLoads[i]),
				ChunkCacheOverCapacity = Volatile.Read(in chunkCacheOverCapacity[i])
			};
		}
		return new MemoryCacheSnapshot
		{
			ByScale = array,
			ElapsedMinutes = ElapsedMinutesSinceReset(),
			ChunkFlushBatchCommits = Volatile.Read(in chunkFlushBatchCommits),
			ChunkFlushRowsWritten = Volatile.Read(in chunkFlushRowsWritten),
			ChunkFlushRowsStillResident = Volatile.Read(in chunkFlushRowsStillResident)
		};
	}

	private static double ElapsedMinutesSinceReset()
	{
		double num = (double)(DateTime.UtcNow.Ticks - Volatile.Read(in startedAtTicks)) / 600000000.0;
		if (!(num > 0.0))
		{
			return 0.0;
		}
		return num;
	}

	public static string TryBuildThrashWarning()
	{
		if (Interlocked.Exchange(ref thrashWindowInUse, 1) == 1)
		{
			return null;
		}
		try
		{
			long num = 0L;
			long num2 = 0L;
			for (int i = 0; i < 3; i++)
			{
				num += Volatile.Read(in chunkDbReloads[i]);
				num2 += Volatile.Read(in chunkCapacityEvictions[i]);
			}
			long num3 = DateTime.UtcNow.Ticks - Volatile.Read(in thrashWindowStartTicks);
			long num4 = num - Volatile.Read(in thrashWindowStartReloads);
			long num5 = num2 - Volatile.Read(in thrashWindowStartEvictions);
			Interlocked.Exchange(ref thrashWindowStartTicks, DateTime.UtcNow.Ticks);
			Interlocked.Exchange(ref thrashWindowStartReloads, num);
			Interlocked.Exchange(ref thrashWindowStartEvictions, num2);
			if (num4 <= 1000 || num3 <= 0)
			{
				return null;
			}
			double num6 = (double)num5 / (double)num4;
			if ((num6 < 0.7 || num6 > 1.3) ? true : false)
			{
				return null;
			}
			double num7 = (double)num3 / 600000000.0;
			return $"[Watersheds] Chunk cache thrash detected: {(double)num4 / num7:F0}/min reloads vs {(double)num5 / num7:F0}/min evictions - resident budget is below the generation working set";
		}
		finally
		{
			Interlocked.Exchange(ref thrashWindowInUse, 0);
		}
	}

	private static void ResetThrashWindow()
	{
		Interlocked.Exchange(ref thrashWindowStartTicks, DateTime.UtcNow.Ticks);
		Interlocked.Exchange(ref thrashWindowStartReloads, 0L);
		Interlocked.Exchange(ref thrashWindowStartEvictions, 0L);
	}

	public static string GetReport()
	{
		StringBuilder stringBuilder = new StringBuilder();
		AppendReport(stringBuilder);
		return stringBuilder.ToString();
	}

	public static void AppendReport(StringBuilder sb)
	{
		MemoryCacheSnapshot snapshot = GetSnapshot();
		sb.AppendLine();
		sb.AppendLine("=== MEMORY CACHES ===");
		sb.AppendLine();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(31, 1, stringBuilder);
		handler.AppendLiteral("  Window: ");
		handler.AppendFormatted(snapshot.ElapsedMinutes, "F1");
		handler.AppendLiteral(" min since last reset");
		stringBuilder2.AppendLine(ref handler);
		sb.AppendLine();
		sb.AppendLine("  scale     chunk reloads  (per min)   over KiB   map rebuilds  rebuild s   map disk loads   maps: behind frontier / for space");
		sb.AppendLine("  --------  -------------  ----------   --------   ------------  ---------   --------------   ---------------------------------");
		ScaleMemoryCacheCounters[] byScale = snapshot.ByScale;
		for (int i = 0; i < byScale.Length; i++)
		{
			ScaleMemoryCacheCounters scaleMemoryCacheCounters = byScale[i];
			double value = ((snapshot.ElapsedMinutes > 0.0) ? ((double)scaleMemoryCacheCounters.ChunkDbReloads / snapshot.ElapsedMinutes) : 0.0);
			string value2 = $"{scaleMemoryCacheCounters.StreamMapRetires:N0} / {scaleMemoryCacheCounters.StreamMapCapacityDrops:N0}";
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(20, 8, stringBuilder);
			handler.AppendLiteral("  ");
			handler.AppendFormatted<string>(scaleMemoryCacheCounters.Scale.DbName(), -8);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(scaleMemoryCacheCounters.ChunkDbReloads, 13, "N0");
			handler.AppendLiteral("  ");
			handler.AppendFormatted(value, 10, "F1");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(scaleMemoryCacheCounters.ChunkCacheOverCapacity, 8, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(scaleMemoryCacheCounters.StreamMapRebuilds, 12, "N0");
			handler.AppendLiteral("  ");
			handler.AppendFormatted((double)scaleMemoryCacheCounters.StreamMapRebuildMs / 1000.0, 9, "F1");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(scaleMemoryCacheCounters.StreamMapDiskLoads, 14, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted<string>(value2, 33);
			stringBuilder3.AppendLine(ref handler);
		}
		sb.AppendLine();
		sb.AppendLine("  Chunks written out and dropped, by what sent them out:");
		sb.AppendLine();
		sb.AppendLine("  scale     cache was full   behind frontier   nothing asked in ages   all drops   full drops per reload");
		sb.AppendLine("  --------  --------------   ---------------   ---------------------   ---------   ---------------------");
		ScaleMemoryCacheCounters[] byScale2 = snapshot.ByScale;
		for (int j = 0; j < byScale2.Length; j++)
		{
			ScaleMemoryCacheCounters scaleMemoryCacheCounters2 = byScale2[j];
			long value3 = scaleMemoryCacheCounters2.ChunkCapacityEvictions + scaleMemoryCacheCounters2.ChunkWavefrontRetires + scaleMemoryCacheCounters2.ChunkIdleRetires;
			string value4 = ((scaleMemoryCacheCounters2.ChunkDbReloads > 0) ? $"{(double)scaleMemoryCacheCounters2.ChunkCapacityEvictions / (double)scaleMemoryCacheCounters2.ChunkDbReloads:F2}" : "n/a");
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(16, 6, stringBuilder);
			handler.AppendLiteral("  ");
			handler.AppendFormatted<string>(scaleMemoryCacheCounters2.Scale.DbName(), -8);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(scaleMemoryCacheCounters2.ChunkCapacityEvictions, 14, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(scaleMemoryCacheCounters2.ChunkWavefrontRetires, 15, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(scaleMemoryCacheCounters2.ChunkIdleRetires, 21, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted(value3, 9, "N0");
			handler.AppendLiteral("   ");
			handler.AppendFormatted<string>(value4, 21);
			stringBuilder4.AppendLine(ref handler);
		}
		AppendDropReadingGuide(sb, snapshot);
		AppendPressureReport(sb);
	}

	private static void AppendDropReadingGuide(StringBuilder sb, MemoryCacheSnapshot snapshot)
	{
		long totalChunkDbReloads = snapshot.TotalChunkDbReloads;
		long totalChunkCapacityEvictions = snapshot.TotalChunkCapacityEvictions;
		long totalChunkDrops = snapshot.TotalChunkDrops;
		double value = ((snapshot.ElapsedMinutes > 0.0) ? ((double)totalChunkDbReloads / snapshot.ElapsedMinutes) : 0.0);
		sb.AppendLine();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(55, 3, stringBuilder);
		handler.AppendLiteral("  All scales:                ");
		handler.AppendFormatted(totalChunkDrops, "N0");
		handler.AppendLiteral(" dropped, ");
		handler.AppendFormatted(totalChunkDbReloads, "N0");
		handler.AppendLiteral(" reloaded (");
		handler.AppendFormatted(value, "F0");
		handler.AppendLiteral("/min)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(63, 2, stringBuilder);
		handler.AppendLiteral("  Chunk eviction batches:    ");
		handler.AppendFormatted(snapshot.ChunkFlushBatchCommits, "N0");
		handler.AppendLiteral(" transactions, ");
		handler.AppendFormatted(snapshot.ChunkFlushRowsWritten, "N0");
		handler.AppendLiteral(" chunks written out");
		stringBuilder3.AppendLine(ref handler);
		if (snapshot.ChunkFlushRowsStillResident > 0)
		{
			double value2 = ((snapshot.ChunkFlushRowsWritten > 0) ? ((double)snapshot.ChunkFlushRowsStillResident / (double)snapshot.ChunkFlushRowsWritten) : 0.0);
			sb.AppendLine($"    of those, kept anyway:   {snapshot.ChunkFlushRowsStillResident:N0} ({value2:P0}) " + "- something claimed the chunk between the write and the drop");
		}
		sb.AppendLine();
		sb.AppendLine("  What this reads as:");
		if (totalChunkDrops == 0L && totalChunkDbReloads == 0L)
		{
			sb.AppendLine("    Nothing has been dropped or reloaded yet, so there is nothing to read here.");
		}
		else
		{
			if (totalChunkDbReloads > 1000 && totalChunkCapacityEvictions > 0)
			{
				double num = (double)totalChunkCapacityEvictions / (double)totalChunkDbReloads;
				if (num >= 0.7 && num <= 1.3)
				{
					sb.AppendLine("    THRASH. Nearly every chunk dropped for space is being read straight back in, so the memory");
					sb.AppendLine("    handed back is bought at the price of loading it again. Run /watersheds cachesizes and read");
					sb.AppendLine("    the safety net: if it is firing, check whether it asks for more than the caches ever hold.");
					goto IL_02b3;
				}
			}
			if (totalChunkCapacityEvictions > snapshot.TotalChunkWavefrontRetires && totalChunkCapacityEvictions > 0)
			{
				sb.AppendLine("    Most chunks are going because something wanted the memory back, not because generation had");
				sb.AppendLine("    finished with them. That is the expensive way round: run /watersheds cachesizes to see what");
				sb.AppendLine("    has been asking and how much there was to give.");
			}
			else if (snapshot.TotalChunkWavefrontRetires > 0 && totalChunkDbReloads > snapshot.TotalChunkWavefrontRetires)
			{
				sb.AppendLine("    Chunks are mostly being retired behind the frontier, which is the cheap way, but they are");
				sb.AppendLine("    coming back more often than they are dropped. Raise EXTRA_KEEP_RADIUS_IN_MASSIVE_CHUNKS so");
				sb.AppendLine("    the band keeps them until generation really is done with them.");
			}
			else
			{
				sb.AppendLine("    Healthy. Chunks are being retired behind the frontier and are not coming back.");
			}
		}
		goto IL_02b3;
		IL_02b3:
		sb.AppendLine();
		sb.AppendLine("  (over KiB above zero means chunks in use are blocking eviction, so the cache cannot get back to its budget)");
	}

	private static void AppendPressureReport(StringBuilder sb)
	{
		long num = Volatile.Read(in pressureMsByLevel[0]);
		long num2 = Volatile.Read(in pressureMsByLevel[1]);
		long num3 = Volatile.Read(in pressureMsByLevel[2]);
		long totalMs = num + num2 + num3;
		sb.AppendLine();
		sb.AppendLine("  --- Slowing down when memory is tight ---");
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Right now:                 ");
		handler.AppendFormatted((GenerationPressureLevel)Volatile.Read(in currentPressureLevel));
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
		handler.AppendLiteral("  Time comfortable:          ");
		handler.AppendFormatted((double)num / 1000.0, 10, "F1");
		handler.AppendLiteral(" s  ");
		handler.AppendFormatted(Share(num, totalMs));
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder);
		handler.AppendLiteral("  Time tight (no prewarm):   ");
		handler.AppendFormatted((double)num2 / 1000.0, 10, "F1");
		handler.AppendLiteral(" s  ");
		handler.AppendFormatted(Share(num2, totalMs));
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(34, 2, stringBuilder);
		handler.AppendLiteral("  Time critical (few threads):");
		handler.AppendFormatted((double)num3 / 1000.0, 9, "F1");
		handler.AppendLiteral(" s  ");
		handler.AppendFormatted(Share(num3, totalMs));
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Prewarm asks refused:      ");
		handler.AppendFormatted(Volatile.Read(in prewarmingSkippedUnderPressure), 10, "N0");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Work starts held back:     ");
		handler.AppendFormatted(Volatile.Read(in workStartsHeldBack), 10, "N0");
		stringBuilder7.AppendLine(ref handler);
		sb.AppendLine("  (the two counts above are how often a thread ASKED and was turned away, and idle threads ask often -");
		sb.AppendLine("   the time figures are the ones to read; zero of either means memory never got in generation's way)");
		if (Volatile.Read(in workingSetDoesNotFit) != 0L)
		{
			sb.AppendLine("  Generating one chunk here needs more memory at once than the caches have room for, so this");
			sb.AppendLine("  session runs slowed down the whole time. Worlds made with a smaller MaxStreamLength need less.");
		}
	}

	private static string Share(long partMs, long totalMs)
	{
		if (totalMs <= 0)
		{
			return "";
		}
		return $"({(double)partMs / (double)totalMs:P0})";
	}
}
