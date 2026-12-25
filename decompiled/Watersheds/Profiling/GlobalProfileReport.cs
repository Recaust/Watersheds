using System.Text;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.Profiling;

public static class GlobalProfileReport
{
	public static string Build()
	{
		(WorkCoordinatorOperation, double, long)[] snapshot = GlobalWorkCoordinatorProfiler.GetSnapshot();
		StringBuilder stringBuilder = new StringBuilder();
		AppendSummary(stringBuilder, snapshot);
		stringBuilder.AppendLine();
		stringBuilder.Append(GlobalWorkUnitProfiler.GetReport());
		GlobalWorkCoordinatorProfiler.AppendCoordinatorOverhead(stringBuilder, snapshot);
		GlobalWorkCoordinatorProfiler.AppendDependencies(stringBuilder, snapshot);
		GlobalWorkCoordinatorProfiler.AppendRegionFindingAndIdle(stringBuilder, snapshot);
		GlobalWorkCoordinatorProfiler.AppendRegionMapCache(stringBuilder, snapshot);
		GlobalWorkCoordinatorProfiler.AppendSpeculativePrewarming(stringBuilder, snapshot);
		GlobalStreamMapProfiler.AppendReport(stringBuilder);
		GlobalMemoryCacheProfiler.AppendReport(stringBuilder);
		stringBuilder.Append(GlobalTerrainSampleProfiler.GetReport());
		GlobalWorkCoordinatorProfiler.AppendGcAndStutter(stringBuilder);
		return stringBuilder.ToString();
	}

	private static void AppendSummary(StringBuilder sb, (WorkCoordinatorOperation operation, double totalMs, long count)[] coord)
	{
		sb.AppendLine();
		sb.AppendLine("=== SUMMARY ===");
		sb.AppendLine();
		double num = GlobalWorkCoordinatorProfiler.TotalCoordinatorOverheadMs(coord);
		double num2 = WorkUnitGrandTotalMs();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
		handler.AppendLiteral("  Work-unit execution:       ");
		handler.AppendFormatted(num2, "F0");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num2 / 1000.0, "F1");
		handler.AppendLiteral("s)");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
		handler.AppendLiteral("  Coordinator overhead:      ");
		handler.AppendFormatted(num, "F0");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num / 1000.0, "F1");
		handler.AppendLiteral("s)");
		stringBuilder3.AppendLine(ref handler);
		long item = coord[21].count;
		long item2 = coord[22].count;
		long num3 = item + item2;
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder);
		handler.AppendLiteral("  Work items processed:      ");
		handler.AppendFormatted(item, "N0");
		stringBuilder4.Append(ref handler);
		sb.AppendLine((num3 > 0) ? $" ({100.0 * (double)item2 / (double)num3:F1}% grabbed-but-failed)" : "");
		AppendRate(sb, "  Region claim rate:         ", coord[10].count, coord[9].count);
		AppendRate(sb, "  EarliestWorkUnit cache:    ", coord[24].count, coord[24].count + coord[25].count);
		AppendRate(sb, "  Region map cache:          ", coord[49].count, coord[49].count + coord[50].count);
		(long pipelineSamples, long gateFloodSamples, long generatedChunks, long[] frontierClassifications) snapshot = GlobalTerrainSampleProfiler.GetSnapshot();
		long item3 = snapshot.pipelineSamples;
		long item4 = snapshot.gateFloodSamples;
		long item5 = snapshot.generatedChunks;
		long num4 = item3 + item4;
		if (item5 > 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(45, 3, stringBuilder);
			handler.AppendLiteral("  Terrain samples / chunk:   ");
			handler.AppendFormatted((double)num4 / (double)item5, "F1");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(num4, "N0");
			handler.AppendLiteral(" over ");
			handler.AppendFormatted(item5, "N0");
			handler.AppendLiteral(" chunks)");
			stringBuilder5.AppendLine(ref handler);
		}
		(double totalMs, long totalCount) totals = GlobalStreamMapProfiler.GetTotals();
		double item6 = totals.totalMs;
		long item7 = totals.totalCount;
		double num5 = num2 + item6;
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(39, 2, stringBuilder);
		handler.AppendLiteral("  Stream-map generation:     ");
		handler.AppendFormatted(item6, "F0");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item7, "N0");
		handler.AppendLiteral(" maps)");
		stringBuilder6.Append(ref handler);
		sb.AppendLine((num5 > 0.0) ? $", {100.0 * item6 / num5:F1}% of gen" : "");
		(int gen0, int gen1, int gen2) gCCollections = GlobalWorkCoordinatorProfiler.GetGCCollections();
		int item8 = gCCollections.gen0;
		int item9 = gCCollections.gen1;
		int item10 = gCCollections.gen2;
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(48, 3, stringBuilder);
		handler.AppendLiteral("  GC collections:            gen0 ");
		handler.AppendFormatted(item8, "N0");
		handler.AppendLiteral(", gen1 ");
		handler.AppendFormatted(item9, "N0");
		handler.AppendLiteral(", gen2 ");
		handler.AppendFormatted(item10, "N0");
		stringBuilder7.AppendLine(ref handler);
	}

	private static void AppendRate(StringBuilder sb, string label, long hits, long total)
	{
		sb.Append(label);
		sb.AppendLine((total > 0) ? $"{100.0 * (double)hits / (double)total:F1}% ({hits:N0}/{total:N0})" : "n/a");
	}

	private static double WorkUnitGrandTotalMs()
	{
		double num = 0.0;
		(WorkUnitStageType, double, long)[] snapshot = GlobalWorkUnitProfiler.GetSnapshot();
		for (int i = 0; i < snapshot.Length; i++)
		{
			(WorkUnitStageType, double, long) tuple = snapshot[i];
			num += tuple.Item2;
		}
		return num;
	}
}
