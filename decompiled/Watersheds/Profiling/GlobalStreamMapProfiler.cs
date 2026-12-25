using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using Watersheds.WorldGen;
using Watersheds.WorldGen.StreamSystems.StreamMapping;

namespace Watersheds.Profiling;

public static class GlobalStreamMapProfiler
{
	private enum SubPhase
	{
		ChunkPoints,
		BaseBezier,
		Meandering,
		MeanderSine,
		MeanderBitangent,
		MeanderOxbow,
		MeanderSmoothing,
		MeanderBlendSteps,
		MeanderResample,
		Distances,
		Stamping,
		MouthLayer,
		TerrainSampling,
		BlendParallelLoop,
		BlendMainSampling,
		BlendLayerCreation,
		LockstepMeandering,
		LockstepSine,
		LockstepBitangent,
		LockstepOxbow,
		LockstepSmoothing,
		LockstepBlendSteps,
		LockstepResample
	}

	private const int PhaseCount = 2;

	private const int ScaleBucketCount = 6;

	private static readonly long[] ScaleTicks = new long[6];

	private static readonly long[] ScaleCounts = new long[6];

	private static readonly long[] SubPhaseTicks = new long[Enum.GetValues<SubPhase>().Length];

	private static long TileMaterializationTicks;

	private static long TileMaterializationCount;

	[Conditional("DEBUG")]
	public static void RecordTileMaterialization(long ticks)
	{
		Interlocked.Add(ref TileMaterializationTicks, ticks);
		Interlocked.Increment(ref TileMaterializationCount);
	}

	private static int ScaleBucket(ChunkScale scale, bool onDemand)
	{
		return (int)scale * 2 + (onDemand ? 1 : 0);
	}

	private static long MsToTicks(double ms)
	{
		if (!(ms <= 0.0))
		{
			return (long)(ms * 10000.0);
		}
		return 0L;
	}

	private static double TicksToMs(long ticks)
	{
		return (double)ticks / 10000.0;
	}

	[Conditional("DEBUG")]
	public static void RecordGeneration(ChunkScale scale, bool onDemand, ProfilingData profiling)
	{
		if (profiling == null)
		{
			return;
		}
		int num = ScaleBucket(scale, onDemand);
		double ms = profiling.MainStreamProcessingTimeMs + profiling.BlendLayersTimeMs + profiling.LockstepMeanderingTimeMs;
		Interlocked.Add(ref ScaleTicks[num], MsToTicks(ms));
		Interlocked.Increment(ref ScaleCounts[num]);
		AddSub(SubPhase.LockstepMeandering, profiling.LockstepMeanderingTimeMs);
		MeanderingProfilingData lockstepMeanderingDetail = profiling.LockstepMeanderingDetail;
		if (lockstepMeanderingDetail != null)
		{
			AddSub(SubPhase.LockstepSine, lockstepMeanderingDetail.SineGenerationTimeMs);
			AddSub(SubPhase.LockstepBitangent, lockstepMeanderingDetail.BitangentDisplacementTimeMs);
			AddSub(SubPhase.LockstepOxbow, lockstepMeanderingDetail.OxbowCutoffTimeMs);
			AddSub(SubPhase.LockstepSmoothing, lockstepMeanderingDetail.SmoothingTimeMs);
			AddSub(SubPhase.LockstepBlendSteps, lockstepMeanderingDetail.BlendStepsTimeMs);
			AddSub(SubPhase.LockstepResample, lockstepMeanderingDetail.ResampleTimeMs);
		}
		BlendLayersProfilingData blendLayersDetail = profiling.BlendLayersDetail;
		if (blendLayersDetail != null)
		{
			AddSub(SubPhase.BlendParallelLoop, blendLayersDetail.ParallelBlendingLoopTimeMs);
			AddSub(SubPhase.BlendMainSampling, blendLayersDetail.MainStreamSamplingTimeMs);
			AddSub(SubPhase.BlendLayerCreation, blendLayersDetail.LayerCreationTimeMs);
		}
		StreamProfilingData mainStreamDetail = profiling.MainStreamDetail;
		if (mainStreamDetail == null)
		{
			return;
		}
		AddSub(SubPhase.ChunkPoints, mainStreamDetail.ChunkPointsTimeMs);
		AddSub(SubPhase.Distances, mainStreamDetail.DistanceCalculationTimeMs);
		AddSub(SubPhase.TerrainSampling, mainStreamDetail.TerrainSamplingTimeMs);
		CurveGenerationProfilingData curveGeneration = mainStreamDetail.CurveGeneration;
		if (curveGeneration != null)
		{
			AddSub(SubPhase.BaseBezier, curveGeneration.BezierComputationTimeMs);
			MeanderingProfilingData meandering = curveGeneration.Meandering;
			if (meandering != null)
			{
				AddSub(SubPhase.Meandering, meandering.IterationTimesMs?.Sum() ?? 0.0);
				AddSub(SubPhase.MeanderSine, meandering.SineGenerationTimeMs);
				AddSub(SubPhase.MeanderBitangent, meandering.BitangentDisplacementTimeMs);
				AddSub(SubPhase.MeanderOxbow, meandering.OxbowCutoffTimeMs);
				AddSub(SubPhase.MeanderSmoothing, meandering.SmoothingTimeMs);
				AddSub(SubPhase.MeanderBlendSteps, meandering.BlendStepsTimeMs);
				AddSub(SubPhase.MeanderResample, meandering.ResampleTimeMs);
			}
		}
		LayerComputationProfilingData layerComputation = mainStreamDetail.LayerComputation;
		if (layerComputation != null)
		{
			AddSub(SubPhase.Stamping, layerComputation.StampingTimeMs);
			AddSub(SubPhase.MouthLayer, layerComputation.StreamMouthLayerTimeMs);
		}
	}

	private static void AddSub(SubPhase phase, double ms)
	{
		long num = MsToTicks(ms);
		if (num != 0L)
		{
			Interlocked.Add(ref SubPhaseTicks[(int)phase], num);
		}
	}

	public static void Reset()
	{
		for (int i = 0; i < 6; i++)
		{
			Interlocked.Exchange(ref ScaleTicks[i], 0L);
			Interlocked.Exchange(ref ScaleCounts[i], 0L);
		}
		for (int j = 0; j < SubPhaseTicks.Length; j++)
		{
			Interlocked.Exchange(ref SubPhaseTicks[j], 0L);
		}
		Interlocked.Exchange(ref TileMaterializationTicks, 0L);
		Interlocked.Exchange(ref TileMaterializationCount, 0L);
	}

	public static (double totalMs, long totalCount) GetTotals()
	{
		long num = 0L;
		long num2 = 0L;
		for (int i = 0; i < 6; i++)
		{
			num += Volatile.Read(in ScaleTicks[i]);
			num2 += Volatile.Read(in ScaleCounts[i]);
		}
		return (totalMs: TicksToMs(num), totalCount: num2);
	}

	public static string GetReport()
	{
		StringBuilder stringBuilder = new StringBuilder();
		AppendReport(stringBuilder);
		return stringBuilder.ToString();
	}

	public static void AppendReport(StringBuilder sb)
	{
		sb.AppendLine();
		sb.AppendLine("=== STREAM MAP GENERATION ===");
		sb.AppendLine();
		(double totalMs, long totalCount) totals = GetTotals();
		double item = totals.totalMs;
		long item2 = totals.totalCount;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(20, 3, sb);
		handler.AppendLiteral("Total: ");
		handler.AppendFormatted(item, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(item / 1000.0, "F2");
		handler.AppendLiteral("s), ");
		handler.AppendFormatted(item2, "N0");
		handler.AppendLiteral(" maps");
		sb.AppendLine(ref handler);
		if (item2 == 0L)
		{
			sb.AppendLine("  (no stream maps generated yet)");
			return;
		}
		sb.AppendLine();
		AppendPhaseTable(sb, "Pre-generated (in FinalPreparationStage):", onDemand: false);
		sb.AppendLine();
		AppendPhaseTable(sb, "On-demand (cache miss during terrain gen):", onDemand: true);
		AppendSubPhaseBreakdown(sb, item);
		AppendTileMaterialization(sb);
	}

	private static void AppendTileMaterialization(StringBuilder sb)
	{
		long num = Volatile.Read(in TileMaterializationCount);
		if (num != 0L)
		{
			double num2 = TicksToMs(Volatile.Read(in TileMaterializationTicks));
			sb.AppendLine();
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(52, 4, sb);
			handler.AppendLiteral("Virtual tile materialization: ");
			handler.AppendFormatted(num2, "F2");
			handler.AppendLiteral("ms (");
			handler.AppendFormatted(num2 / 1000.0, "F2");
			handler.AppendLiteral("s), ");
			handler.AppendFormatted(num, "N0");
			handler.AppendLiteral(" tiles, ");
			handler.AppendFormatted(num2 / (double)num, "F3");
			handler.AppendLiteral("ms avg");
			sb.AppendLine(ref handler);
		}
	}

	private static void AppendPhaseTable(StringBuilder sb, string header, bool onDemand)
	{
		long num = 0L;
		for (int i = 0; i < 3; i++)
		{
			num += Volatile.Read(in ScaleCounts[i * 2 + (onDemand ? 1 : 0)]);
		}
		sb.AppendLine(header);
		if (num == 0L)
		{
			sb.AppendLine("  (none)");
			return;
		}
		AppendScaleLine(sb, ChunkScale.Small, "Small (32x32):    ", onDemand);
		AppendScaleLine(sb, ChunkScale.Large, "Large (64x64):    ", onDemand);
		AppendScaleLine(sb, ChunkScale.Massive, "Massive (128x128):", onDemand);
	}

	private static void AppendScaleLine(StringBuilder sb, ChunkScale scale, string label, bool onDemand)
	{
		int num = ScaleBucket(scale, onDemand);
		long num2 = Volatile.Read(in ScaleCounts[num]);
		if (num2 != 0L)
		{
			double num3 = TicksToMs(Volatile.Read(in ScaleTicks[num]));
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(24, 5, sb);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(label);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(num3, 10, "F2");
			handler.AppendLiteral("ms (");
			handler.AppendFormatted(num3 / 1000.0, 6, "F2");
			handler.AppendLiteral("s), ");
			handler.AppendFormatted(num2, 6, "N0");
			handler.AppendLiteral(" maps, ");
			handler.AppendFormatted(num3 / (double)num2, 7, "F2");
			handler.AppendLiteral("ms avg");
			sb.AppendLine(ref handler);
		}
	}

	private static void AppendSubPhaseBreakdown(StringBuilder sb, double totalMs)
	{
		sb.AppendLine();
		sb.AppendLine("Time spent doing what (summed across all maps):");
		if (totalMs <= 0.0)
		{
			sb.AppendLine("  (no sub-phase timing recorded)");
			return;
		}
		AppendSub(sb, "Chunk points", SubPhase.ChunkPoints, totalMs);
		AppendSub(sb, "Base bezier", SubPhase.BaseBezier, totalMs);
		AppendSub(sb, "Meandering", SubPhase.Meandering, totalMs);
		AppendSubDetail(sb, "Sine generation", SubPhase.MeanderSine, totalMs);
		AppendSubDetail(sb, "Bitangent displacement", SubPhase.MeanderBitangent, totalMs);
		AppendSubDetail(sb, "Oxbow cutoff", SubPhase.MeanderOxbow, totalMs);
		AppendSubDetail(sb, "Smoothing", SubPhase.MeanderSmoothing, totalMs);
		AppendSubDetail(sb, "Blend steps", SubPhase.MeanderBlendSteps, totalMs);
		AppendSubDetail(sb, "Resample", SubPhase.MeanderResample, totalMs);
		AppendSub(sb, "Distances", SubPhase.Distances, totalMs);
		AppendSub(sb, "Stamping", SubPhase.Stamping, totalMs);
		AppendSub(sb, "Stream mouth layer", SubPhase.MouthLayer, totalMs);
		AppendSub(sb, "Terrain sampling", SubPhase.TerrainSampling, totalMs);
		AppendSub(sb, "Blend parallel loop", SubPhase.BlendParallelLoop, totalMs);
		AppendSubDetail(sb, "Main-stream sampling", SubPhase.BlendMainSampling, totalMs);
		AppendSub(sb, "Blend layer creation", SubPhase.BlendLayerCreation, totalMs);
		AppendSub(sb, "Lockstep meandering", SubPhase.LockstepMeandering, totalMs);
		AppendSubDetail(sb, "Sine generation", SubPhase.LockstepSine, totalMs);
		AppendSubDetail(sb, "Bitangent displacement", SubPhase.LockstepBitangent, totalMs);
		AppendSubDetail(sb, "Oxbow cutoff", SubPhase.LockstepOxbow, totalMs);
		AppendSubDetail(sb, "Smoothing", SubPhase.LockstepSmoothing, totalMs);
		AppendSubDetail(sb, "Blend steps", SubPhase.LockstepBlendSteps, totalMs);
		AppendSubDetail(sb, "Resample", SubPhase.LockstepResample, totalMs);
	}

	private static void AppendSub(StringBuilder sb, string label, SubPhase phase, double totalMs)
	{
		double num = TicksToMs(Volatile.Read(in SubPhaseTicks[(int)phase]));
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(9, 3, sb);
		handler.AppendLiteral("  ");
		handler.AppendFormatted<string>(label, -24);
		handler.AppendLiteral(" ");
		handler.AppendFormatted(num, 10, "F2");
		handler.AppendLiteral("ms (");
		handler.AppendFormatted(100.0 * num / totalMs, 5, "F1");
		handler.AppendLiteral("%)");
		sb.AppendLine(ref handler);
	}

	private static void AppendSubDetail(StringBuilder sb, string label, SubPhase phase, double totalMs)
	{
		double num = TicksToMs(Volatile.Read(in SubPhaseTicks[(int)phase]));
		if (!(num <= 0.0))
		{
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 3, sb);
			handler.AppendLiteral("    - ");
			handler.AppendFormatted<string>(label, -20);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(num, 10, "F2");
			handler.AppendLiteral("ms (");
			handler.AppendFormatted(100.0 * num / totalMs, 5, "F1");
			handler.AppendLiteral("%)");
			sb.AppendLine(ref handler);
		}
	}
}
