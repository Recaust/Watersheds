using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.Profiling;

public static class GlobalWorkUnitProfiler
{
	private static readonly int StageCount = Enum.GetValues<WorkUnitStageType>().Length;

	private static readonly long[] AccumulatedTicks = new long[StageCount];

	private static readonly long[] ExecutionCounts = new long[StageCount];

	[Conditional("DEBUG")]
	public static void RecordExecution(int workUnit, TimeSpan duration)
	{
		WorkUnitStageType item = WorkUnitDefinitions.ParseWorkUnit(workUnit).stageType;
		if (item != WorkUnitStageType.Invalid)
		{
			int num = (int)item;
			Interlocked.Add(ref AccumulatedTicks[num], duration.Ticks);
			Interlocked.Increment(ref ExecutionCounts[num]);
		}
	}

	[Conditional("DEBUG")]
	public static void SubtractFromExecution(WorkUnitStageType stageType, TimeSpan duration)
	{
		if (stageType != WorkUnitStageType.Invalid)
		{
			Interlocked.Add(ref AccumulatedTicks[(int)stageType], -duration.Ticks);
		}
	}

	public static (WorkUnitStageType stageType, double totalMs, long count)[] GetSnapshot()
	{
		(WorkUnitStageType, double, long)[] array = new (WorkUnitStageType, double, long)[StageCount];
		for (int i = 0; i < StageCount; i++)
		{
			long value = Volatile.Read(in AccumulatedTicks[i]);
			long item = Volatile.Read(in ExecutionCounts[i]);
			array[i] = ((WorkUnitStageType)i, TimeSpan.FromTicks(value).TotalMilliseconds, item);
		}
		return array;
	}

	public static void Reset()
	{
		for (int i = 0; i < StageCount; i++)
		{
			Interlocked.Exchange(ref AccumulatedTicks[i], 0L);
			Interlocked.Exchange(ref ExecutionCounts[i], 0L);
		}
	}

	public static string GetReport()
	{
		(WorkUnitStageType, double, long)[] snapshot = GetSnapshot();
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("Global Work Unit Timing Summary:");
		stringBuilder.AppendLine("================================");
		stringBuilder.AppendLine();
		double num = 0.0;
		long num2 = 0L;
		(WorkUnitStageType, double, long)[] array = snapshot;
		StringBuilder stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler;
		for (int i = 0; i < array.Length; i++)
		{
			var (value, num3, num4) = array[i];
			if (num4 != 0L)
			{
				num += num3;
				num2 += num4;
				double value2 = num3 / (double)num4;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder2);
				handler.AppendFormatted(value);
				handler.AppendLiteral(":");
				stringBuilder3.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
				handler.AppendLiteral("  Total: ");
				handler.AppendFormatted(num3, "F2");
				handler.AppendLiteral("ms (");
				handler.AppendFormatted(num3 / 1000.0, "F2");
				handler.AppendLiteral("s)");
				stringBuilder4.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder2);
				handler.AppendLiteral("  Executions: ");
				handler.AppendFormatted(num4, "N0");
				stringBuilder5.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
				handler.AppendLiteral("  Average: ");
				handler.AppendFormatted(value2, "F2");
				handler.AppendLiteral("ms");
				stringBuilder6.AppendLine(ref handler);
				stringBuilder.AppendLine();
			}
		}
		stringBuilder.AppendLine("================================");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder2);
		handler.AppendLiteral("Grand Total: ");
		handler.AppendFormatted(num, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(num / 1000.0, "F2");
		handler.AppendLiteral("s)");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("Total Executions: ");
		handler.AppendFormatted(num2, "N0");
		stringBuilder8.AppendLine(ref handler);
		return stringBuilder.ToString();
	}
}
