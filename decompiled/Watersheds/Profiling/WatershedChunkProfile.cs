using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace Watersheds.Profiling;

public class WatershedChunkProfile
{
	private readonly ConcurrentBag<WorkUnitProfile> profiles = new ConcurrentBag<WorkUnitProfile>();

	[Conditional("DEBUG")]
	public void AddProfile(int workUnit, TimeSpan duration, DateTime startTime, bool failed = false)
	{
		profiles.Add(new WorkUnitProfile(workUnit, duration, startTime, failed));
	}

	public string GetDetailedReport()
	{
		if (profiles.IsEmpty)
		{
			return "No profiling data available.";
		}
		List<WorkUnitProfile> list = profiles.ToList();
		IOrderedEnumerable<IGrouping<int, WorkUnitProfile>> orderedEnumerable = from p in list
			group p by p.WorkUnit into g
			orderby g.Key
			select g;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("Work Unit Execution Profile:");
		stringBuilder.AppendLine("============================");
		StringBuilder stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler;
		foreach (IGrouping<int, WorkUnitProfile> item in orderedEnumerable)
		{
			int num = item.Count();
			string value = ((num > 1) ? $" ({num} executions)" : "");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 3, stringBuilder2);
			handler.AppendLiteral("\nWork Unit ");
			handler.AppendFormatted(item.Key);
			handler.AppendLiteral(": ");
			handler.AppendFormatted(item.First().StageName);
			handler.AppendFormatted(value);
			stringBuilder3.AppendLine(ref handler);
			stringBuilder.AppendLine("------------------");
			IOrderedEnumerable<WorkUnitProfile> orderedEnumerable2 = item.OrderBy((WorkUnitProfile p) => p.StartTime);
			int num2 = 1;
			foreach (WorkUnitProfile item2 in orderedEnumerable2)
			{
				string value2 = ((num > 1) ? $"  Execution {num2}: " : "  ");
				string value3 = (item2.Failed ? " [FAILED]" : "");
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(2, 3, stringBuilder2);
				handler.AppendFormatted(value2);
				handler.AppendFormatted(item2.Duration.TotalMilliseconds, "F2");
				handler.AppendLiteral("ms");
				handler.AppendFormatted(value3);
				stringBuilder4.AppendLine(ref handler);
				num2++;
			}
			if (num > 1)
			{
				double num3 = item.Sum((WorkUnitProfile p) => p.Duration.TotalMilliseconds);
				double value4 = num3 / (double)num;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(24, 2, stringBuilder2);
				handler.AppendLiteral("  Total: ");
				handler.AppendFormatted(num3, "F2");
				handler.AppendLiteral("ms, Average: ");
				handler.AppendFormatted(value4, "F2");
				handler.AppendLiteral("ms");
				stringBuilder5.AppendLine(ref handler);
			}
		}
		double value5 = list.Sum((WorkUnitProfile p) => p.Duration.TotalMilliseconds);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(51, 1, stringBuilder2);
		handler.AppendLiteral("\nTotal Execution Time (including re-executions): ");
		handler.AppendFormatted(value5, "F2");
		handler.AppendLiteral("ms");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(27, 1, stringBuilder2);
		handler.AppendLiteral("Total Work Units Executed: ");
		handler.AppendFormatted(list.Count);
		stringBuilder7.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("Unique Work Units: ");
		handler.AppendFormatted(orderedEnumerable.Count());
		stringBuilder8.AppendLine(ref handler);
		int num4 = Enumerable.Count(list, (WorkUnitProfile p) => p.Failed);
		if (num4 > 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
			handler.AppendLiteral("Failed Executions: ");
			handler.AppendFormatted(num4);
			stringBuilder9.AppendLine(ref handler);
		}
		return stringBuilder.ToString();
	}

	public double GetTotalTime()
	{
		return profiles.Sum((WorkUnitProfile p) => p.Duration.TotalMilliseconds);
	}
}
