using System;
using Watersheds.Config;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class WorkUnitDefinitions
{
	private static ScaleWorkUnitLayout[] layoutsByScale;

	private static readonly StageKind[] FullPipeline;

	private static readonly StageKind[] MassivePipeline;

	public static int FlowIterations { get; private set; }

	public static int PathingIterations { get; private set; }

	public static int ValidationRestarts { get; private set; }

	public static int MassiveValidationRestarts { get; private set; }

	public static int DrainSearchRadius { get; private set; }

	public static int FinalPrepRadius { get; private set; }

	public static int ValidationDependencyRadius { get; private set; }

	public static int MASSIVE_SLOPE_SAMPLE { get; private set; }

	public static int MASSIVE_MAIN_STREAM_PATH_BASE { get; private set; }

	public static int MASSIVE_MAIN_STREAM_VALIDATION_BASE { get; private set; }

	public static int MASSIVE_FINAL_PREPARATION { get; private set; }

	public static int LARGE_SLOPE_SAMPLE { get; private set; }

	public static int LARGE_DRAIN_PRESSURE { get; private set; }

	public static int LARGE_WATER_FLOW_BASE { get; private set; }

	public static int LARGE_MAIN_STREAM_PATH_BASE { get; private set; }

	public static int LARGE_MAIN_STREAM_VALIDATION_BASE { get; private set; }

	public static int LARGE_FINAL_PREPARATION { get; private set; }

	public static int SMALL_SLOPE_SAMPLE { get; private set; }

	public static int SMALL_DRAIN_PRESSURE { get; private set; }

	public static int SMALL_WATER_FLOW_BASE { get; private set; }

	public static int SMALL_MAIN_STREAM_PATH_BASE { get; private set; }

	public static int SMALL_MAIN_STREAM_VALIDATION_BASE { get; private set; }

	public static int SMALL_FINAL_PREPARATION { get; private set; }

	public static int TOTAL_WORK_UNITS_COUNT { get; private set; }

	private static bool MassiveEnabled => WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED;

	static WorkUnitDefinitions()
	{
		FullPipeline = new StageKind[6]
		{
			StageKind.SlopeSample,
			StageKind.DrainPressure,
			StageKind.WaterFlow,
			StageKind.Pathing,
			StageKind.Validation,
			StageKind.FinalPrep
		};
		MassivePipeline = new StageKind[4]
		{
			StageKind.SlopeSample,
			StageKind.Pathing,
			StageKind.Validation,
			StageKind.FinalPrep
		};
		Rebuild();
	}

	public static void Rebuild()
	{
		FlowIterations = WatershedsConfigAccess.FLOW_STAGE_ITERATIONS_PER_CHUNK;
		PathingIterations = WatershedsConfigAccess.MAX_STREAM_LENGTH;
		ValidationRestarts = WatershedsConfigAccess.STREAM_CONFLICT_CHAIN_DEPTH;
		MassiveValidationRestarts = WatershedsConfigAccess.STREAM_CONFLICT_CHAIN_DEPTH;
		DrainSearchRadius = WatershedsConfigAccess.PRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS;
		FinalPrepRadius = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS;
		ValidationDependencyRadius = 2 * WatershedsConfigAccess.MAX_STREAM_LENGTH + WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS;
		int cursor = 0;
		layoutsByScale = new ScaleWorkUnitLayout[3];
		layoutsByScale[0] = BuildLayout(ChunkScale.Massive, ref cursor, MassiveEnabled);
		layoutsByScale[1] = BuildLayout(ChunkScale.Large, ref cursor, enabled: true);
		layoutsByScale[2] = BuildLayout(ChunkScale.Small, ref cursor, enabled: true);
		TOTAL_WORK_UNITS_COUNT = cursor;
		ScaleWorkUnitLayout scaleWorkUnitLayout = layoutsByScale[0];
		MASSIVE_SLOPE_SAMPLE = scaleWorkUnitLayout.BlockFor(StageKind.SlopeSample)?.Base ?? (-1);
		MASSIVE_MAIN_STREAM_PATH_BASE = scaleWorkUnitLayout.BlockFor(StageKind.Pathing)?.Base ?? (-1);
		MASSIVE_MAIN_STREAM_VALIDATION_BASE = scaleWorkUnitLayout.BlockFor(StageKind.Validation)?.Base ?? (-1);
		MASSIVE_FINAL_PREPARATION = scaleWorkUnitLayout.BlockFor(StageKind.FinalPrep)?.Base ?? (-1);
		ScaleWorkUnitLayout scaleWorkUnitLayout2 = layoutsByScale[1];
		LARGE_SLOPE_SAMPLE = scaleWorkUnitLayout2.BlockFor(StageKind.SlopeSample).Value.Base;
		LARGE_DRAIN_PRESSURE = scaleWorkUnitLayout2.BlockFor(StageKind.DrainPressure).Value.Base;
		LARGE_WATER_FLOW_BASE = scaleWorkUnitLayout2.BlockFor(StageKind.WaterFlow).Value.Base;
		LARGE_MAIN_STREAM_PATH_BASE = scaleWorkUnitLayout2.BlockFor(StageKind.Pathing).Value.Base;
		LARGE_MAIN_STREAM_VALIDATION_BASE = scaleWorkUnitLayout2.BlockFor(StageKind.Validation).Value.Base;
		LARGE_FINAL_PREPARATION = scaleWorkUnitLayout2.BlockFor(StageKind.FinalPrep).Value.Base;
		ScaleWorkUnitLayout scaleWorkUnitLayout3 = layoutsByScale[2];
		SMALL_SLOPE_SAMPLE = scaleWorkUnitLayout3.BlockFor(StageKind.SlopeSample).Value.Base;
		SMALL_DRAIN_PRESSURE = scaleWorkUnitLayout3.BlockFor(StageKind.DrainPressure).Value.Base;
		SMALL_WATER_FLOW_BASE = scaleWorkUnitLayout3.BlockFor(StageKind.WaterFlow).Value.Base;
		SMALL_MAIN_STREAM_PATH_BASE = scaleWorkUnitLayout3.BlockFor(StageKind.Pathing).Value.Base;
		SMALL_MAIN_STREAM_VALIDATION_BASE = scaleWorkUnitLayout3.BlockFor(StageKind.Validation).Value.Base;
		SMALL_FINAL_PREPARATION = scaleWorkUnitLayout3.BlockFor(StageKind.FinalPrep).Value.Base;
	}

	private static StageKind[] PipelineFor(ChunkScale scale)
	{
		if (scale != ChunkScale.Massive)
		{
			return FullPipeline;
		}
		return MassivePipeline;
	}

	private static int CountFor(StageKind kind, ChunkScale scale)
	{
		return kind switch
		{
			StageKind.WaterFlow => FlowIterations, 
			StageKind.Pathing => PathingIterations, 
			StageKind.Validation => (scale == ChunkScale.Massive) ? MassiveValidationRestarts : ValidationRestarts, 
			_ => 1, 
		};
	}

	private static ScaleWorkUnitLayout BuildLayout(ChunkScale scale, ref int cursor, bool enabled)
	{
		if (!enabled)
		{
			return ScaleWorkUnitLayout.Empty(scale, cursor);
		}
		StageKind[] array = PipelineFor(scale);
		StageBlock[] array2 = new StageBlock[array.Length];
		int first = cursor;
		for (int i = 0; i < array.Length; i++)
		{
			int num = CountFor(array[i], scale);
			array2[i] = new StageBlock(array[i], cursor, num);
			cursor += num;
		}
		return new ScaleWorkUnitLayout(scale, array2, first, cursor - 1);
	}

	public static ScaleWorkUnitLayout Layout(ChunkScale scale)
	{
		return layoutsByScale[(int)scale];
	}

	public static int SlopeSampleWorkUnit(ChunkScale scale)
	{
		return Layout(scale).First;
	}

	public static bool IsSlopeSampleWorkUnit(int workUnit)
	{
		if (TryGetScaleForWorkUnit(workUnit, out var scale))
		{
			return workUnit == Layout(scale).First;
		}
		return false;
	}

	public static ChunkScale GetScaleForWorkUnit(int workUnit)
	{
		if (TryGetScaleForWorkUnit(workUnit, out var scale))
		{
			return scale;
		}
		throw new ArgumentOutOfRangeException("workUnit", $"Work unit {workUnit} is not owned by any scale. Total work units: {TOTAL_WORK_UNITS_COUNT}");
	}

	private static bool TryGetScaleForWorkUnit(int workUnit, out ChunkScale scale)
	{
		for (int i = 0; i < layoutsByScale.Length; i++)
		{
			if (layoutsByScale[i].Contains(workUnit))
			{
				scale = layoutsByScale[i].Scale;
				return true;
			}
		}
		scale = ChunkScale.Massive;
		return false;
	}

	public static int GetLargeFlowWorkUnit(int iteration)
	{
		ValidateIteration(iteration, FlowIterations, "Large flow");
		return LARGE_WATER_FLOW_BASE + iteration;
	}

	public static int GetSmallFlowWorkUnit(int iteration)
	{
		ValidateIteration(iteration, FlowIterations, "Small flow");
		return SMALL_WATER_FLOW_BASE + iteration;
	}

	public static int GetLargePathingWorkUnit(int iteration)
	{
		ValidateIteration(iteration, PathingIterations, "Large pathing");
		return LARGE_MAIN_STREAM_PATH_BASE + iteration;
	}

	public static int GetSmallPathingWorkUnit(int iteration)
	{
		ValidateIteration(iteration, PathingIterations, "Small pathing");
		return SMALL_MAIN_STREAM_PATH_BASE + iteration;
	}

	public static int GetLargeValidationWorkUnit(int restartIndex)
	{
		ValidateIteration(restartIndex, ValidationRestarts, "Large validation");
		return LARGE_MAIN_STREAM_VALIDATION_BASE + restartIndex;
	}

	public static int GetSmallValidationWorkUnit(int restartIndex)
	{
		ValidateIteration(restartIndex, ValidationRestarts, "Small validation");
		return SMALL_MAIN_STREAM_VALIDATION_BASE + restartIndex;
	}

	private static void ValidateIteration(int iteration, int max, string stageName)
	{
		if (iteration < 0 || iteration >= max)
		{
			throw new ArgumentOutOfRangeException("iteration", $"{stageName} iteration {iteration} out of range [0, {max})");
		}
	}

	public static bool IsLargeScaleWorkUnit(int workUnit)
	{
		return Layout(ChunkScale.Large).Contains(workUnit);
	}

	public static bool IsSmallScaleWorkUnit(int workUnit)
	{
		return Layout(ChunkScale.Small).Contains(workUnit);
	}

	public static bool IsMassiveScaleWorkUnit(int workUnit)
	{
		return Layout(ChunkScale.Massive).Contains(workUnit);
	}

	public static bool IsValidWorkUnit(int workUnit)
	{
		if (workUnit >= 0)
		{
			return workUnit < TOTAL_WORK_UNITS_COUNT;
		}
		return false;
	}

	public static bool IsPrunableUpperWorkUnit(int workUnit)
	{
		if (workUnit < LARGE_MAIN_STREAM_PATH_BASE || workUnit > LARGE_FINAL_PREPARATION)
		{
			if (workUnit >= SMALL_MAIN_STREAM_PATH_BASE)
			{
				return workUnit <= SMALL_FINAL_PREPARATION;
			}
			return false;
		}
		return true;
	}

	public static int GateFloor(ChunkScale scale)
	{
		switch (scale)
		{
		case ChunkScale.Large:
			return LARGE_SLOPE_SAMPLE;
		case ChunkScale.Small:
			if (!WatershedsConfigAccess.GROUNDWATER_ENABLED)
			{
				return SMALL_SLOPE_SAMPLE;
			}
			return SMALL_WATER_FLOW_BASE + FlowIterations - 1;
		default:
			return Layout(scale).First;
		}
	}

	public static bool IsValidTransition(int fromWorkUnit, int toWorkUnit)
	{
		if (toWorkUnit != fromWorkUnit + 1)
		{
			return false;
		}
		return IsValidWorkUnit(toWorkUnit);
	}

	public static GenerationStage GetStageForWorkUnit(int workUnit)
	{
		if (workUnit < 0)
		{
			return GenerationStage.NotStarted;
		}
		if (!TryGetScaleForWorkUnit(workUnit, out var scale))
		{
			return GenerationStage.SmallFinalPreparation;
		}
		StageBlock value = Layout(scale).BlockFor(workUnit).Value;
		return StageEnumFor(scale, value.Kind);
	}

	public static int GetFirstWorkUnitForStage(GenerationStage stage)
	{
		if (stage == GenerationStage.NotStarted)
		{
			return -1;
		}
		var (scale, kind) = ScaleAndKindFor(stage);
		return Layout(scale).BlockFor(kind).Value.Base;
	}

	public static int GetLastWorkUnitForStage(GenerationStage stage)
	{
		if (stage == GenerationStage.NotStarted)
		{
			return -1;
		}
		var (scale, kind) = ScaleAndKindFor(stage);
		return Layout(scale).BlockFor(kind).Value.Last;
	}

	public static (WorkUnitStageType stageType, int iteration) ParseWorkUnit(int workUnit)
	{
		if (!TryGetScaleForWorkUnit(workUnit, out var scale))
		{
			return (stageType: WorkUnitStageType.Invalid, iteration: -1);
		}
		StageBlock value = Layout(scale).BlockFor(workUnit).Value;
		return (stageType: StageTypeFor(scale, value.Kind), iteration: workUnit - value.Base);
	}

	private static GenerationStage StageEnumFor(ChunkScale scale, StageKind kind)
	{
		switch (scale)
		{
		case ChunkScale.Massive:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return GenerationStage.MassiveSlopeSample;
			case StageKind.Pathing:
				return GenerationStage.MassiveMainStreamPathing;
			case StageKind.Validation:
				return GenerationStage.MassiveMainStreamValidation;
			case StageKind.FinalPrep:
				return GenerationStage.MassiveFinalPreparation;
			}
			break;
		case ChunkScale.Large:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return GenerationStage.LargeSlopeSample;
			case StageKind.DrainPressure:
				return GenerationStage.LargeDrainPressure;
			case StageKind.WaterFlow:
				return GenerationStage.LargeWaterFlow;
			case StageKind.Pathing:
				return GenerationStage.LargeMainStreamPathing;
			case StageKind.Validation:
				return GenerationStage.LargeMainStreamValidation;
			case StageKind.FinalPrep:
				return GenerationStage.LargeFinalPreparation;
			}
			break;
		case ChunkScale.Small:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return GenerationStage.SmallSlopeSample;
			case StageKind.DrainPressure:
				return GenerationStage.SmallDrainPressure;
			case StageKind.WaterFlow:
				return GenerationStage.SmallWaterFlow;
			case StageKind.Pathing:
				return GenerationStage.SmallMainStreamPathing;
			case StageKind.Validation:
				return GenerationStage.SmallMainStreamValidation;
			case StageKind.FinalPrep:
				return GenerationStage.SmallFinalPreparation;
			}
			break;
		}
		throw new ArgumentOutOfRangeException("kind", $"No GenerationStage for {scale}/{kind}");
	}

	private static WorkUnitStageType StageTypeFor(ChunkScale scale, StageKind kind)
	{
		switch (scale)
		{
		case ChunkScale.Massive:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return WorkUnitStageType.MassiveSlopeSample;
			case StageKind.Pathing:
				return WorkUnitStageType.MassiveMainStreamPathing;
			case StageKind.Validation:
				return WorkUnitStageType.MassiveMainStreamValidation;
			case StageKind.FinalPrep:
				return WorkUnitStageType.MassiveFinalPreparation;
			}
			break;
		case ChunkScale.Large:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return WorkUnitStageType.LargeSlopeSample;
			case StageKind.DrainPressure:
				return WorkUnitStageType.LargeDrainPressure;
			case StageKind.WaterFlow:
				return WorkUnitStageType.LargeWaterFlow;
			case StageKind.Pathing:
				return WorkUnitStageType.LargeMainStreamPathing;
			case StageKind.Validation:
				return WorkUnitStageType.LargeMainStreamValidation;
			case StageKind.FinalPrep:
				return WorkUnitStageType.LargeFinalPreparation;
			}
			break;
		case ChunkScale.Small:
			switch (kind)
			{
			case StageKind.SlopeSample:
				return WorkUnitStageType.SmallSlopeSample;
			case StageKind.DrainPressure:
				return WorkUnitStageType.SmallDrainPressure;
			case StageKind.WaterFlow:
				return WorkUnitStageType.SmallWaterFlow;
			case StageKind.Pathing:
				return WorkUnitStageType.SmallMainStreamPathing;
			case StageKind.Validation:
				return WorkUnitStageType.SmallMainStreamValidation;
			case StageKind.FinalPrep:
				return WorkUnitStageType.SmallFinalPreparation;
			}
			break;
		}
		throw new ArgumentOutOfRangeException("kind", $"No WorkUnitStageType for {scale}/{kind}");
	}

	private static (ChunkScale scale, StageKind kind) ScaleAndKindFor(GenerationStage stage)
	{
		return stage switch
		{
			GenerationStage.MassiveSlopeSample => (scale: ChunkScale.Massive, kind: StageKind.SlopeSample), 
			GenerationStage.MassiveMainStreamPathing => (scale: ChunkScale.Massive, kind: StageKind.Pathing), 
			GenerationStage.MassiveMainStreamValidation => (scale: ChunkScale.Massive, kind: StageKind.Validation), 
			GenerationStage.MassiveFinalPreparation => (scale: ChunkScale.Massive, kind: StageKind.FinalPrep), 
			GenerationStage.LargeSlopeSample => (scale: ChunkScale.Large, kind: StageKind.SlopeSample), 
			GenerationStage.LargeDrainPressure => (scale: ChunkScale.Large, kind: StageKind.DrainPressure), 
			GenerationStage.LargeWaterFlow => (scale: ChunkScale.Large, kind: StageKind.WaterFlow), 
			GenerationStage.LargeMainStreamPathing => (scale: ChunkScale.Large, kind: StageKind.Pathing), 
			GenerationStage.LargeMainStreamValidation => (scale: ChunkScale.Large, kind: StageKind.Validation), 
			GenerationStage.LargeFinalPreparation => (scale: ChunkScale.Large, kind: StageKind.FinalPrep), 
			GenerationStage.SmallSlopeSample => (scale: ChunkScale.Small, kind: StageKind.SlopeSample), 
			GenerationStage.SmallDrainPressure => (scale: ChunkScale.Small, kind: StageKind.DrainPressure), 
			GenerationStage.SmallWaterFlow => (scale: ChunkScale.Small, kind: StageKind.WaterFlow), 
			GenerationStage.SmallMainStreamPathing => (scale: ChunkScale.Small, kind: StageKind.Pathing), 
			GenerationStage.SmallMainStreamValidation => (scale: ChunkScale.Small, kind: StageKind.Validation), 
			GenerationStage.SmallFinalPreparation => (scale: ChunkScale.Small, kind: StageKind.FinalPrep), 
			_ => throw new ArgumentOutOfRangeException("stage", $"No (scale, kind) for stage {stage}"), 
		};
	}
}
