using System;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.Profiling;

public class WorkUnitProfile(int workUnit, TimeSpan duration, DateTime startTime, bool failed = false)
{
	public int WorkUnit { get; } = workUnit;

	public TimeSpan Duration { get; } = duration;

	public DateTime StartTime { get; } = startTime;

	public bool Failed { get; } = failed;

	public string StageName => GetStageName(WorkUnit);

	public int Iteration => GetIteration(WorkUnit);

	public bool IsLargeScale => WorkUnitDefinitions.IsLargeScaleWorkUnit(WorkUnit);

	private static string GetStageName(int workUnit)
	{
		return WorkUnitDefinitions.ParseWorkUnit(workUnit).stageType.ToString();
	}

	private static int GetIteration(int workUnit)
	{
		return WorkUnitDefinitions.ParseWorkUnit(workUnit).iteration;
	}

	public override string ToString()
	{
		return $"WU {WorkUnit} ({StageName} iter {Iteration}): {Duration.TotalMilliseconds:F2}ms{(Failed ? " [FAILED]" : "")}";
	}
}
