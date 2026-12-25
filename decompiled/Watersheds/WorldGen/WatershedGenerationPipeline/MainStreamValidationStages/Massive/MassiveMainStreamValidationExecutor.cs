using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Massive;

public class MassiveMainStreamValidationExecutor : ScaleStageExecutorBase
{
	private readonly MassiveMainStreamValidationStage stage = new MassiveMainStreamValidationStage();

	protected override ChunkScale Scale => ChunkScale.Massive;

	protected override StageKind Kind => StageKind.Validation;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		MassiveWatershedChunk massiveWatershedChunk = (MassiveWatershedChunk)chunk;
		MassiveChunkMapCoordinate coordinate = massiveWatershedChunk.Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		bool flag = workUnit == WorkUnitDefinitions.MASSIVE_MAIN_STREAM_VALIDATION_BASE;
		bool flag2 = massiveWatershedChunk.LastCompletedStageGroup >= GenerationStage.MassiveMainStreamValidation;
		if (!flag & flag2)
		{
			SkipRemainingValidationUnits(chunk, workUnit, watershedGeneration);
			return;
		}
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Completed)
		{
			SkipRemainingValidationUnits(chunk, workUnit, watershedGeneration);
		}
		else if ((tryCompleteStageResult == TryCompleteStageResult.Failed) & flag)
		{
			throw new InvalidOperationException($"MassiveMainStreamValidation failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	private static void SkipRemainingValidationUnits(WatershedChunk chunk, int workUnit, WatershedGeneration watershedGeneration)
	{
		int num = WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION - 1;
		if (workUnit < num)
		{
			chunk.SkipToWorkUnit(num, watershedGeneration.chunkStorage);
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (targetWorkUnit != WorkUnitDefinitions.MASSIVE_MAIN_STREAM_VALIDATION_BASE)
		{
			yield break;
		}
		int requiredWorkUnit = WorkUnitDefinitions.MASSIVE_MAIN_STREAM_PATH_BASE + WorkUnitDefinitions.PathingIterations - 1;
		foreach (ExtendedDependency item in ValidationApronGeometry.PrunedApronDependencies(chunkX, chunkZ, ChunkScale.Massive, requiredWorkUnit))
		{
			yield return item;
		}
	}
}
