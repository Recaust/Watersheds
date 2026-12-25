using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Large;

public class LargeFinalPreparationExecutor : ScaleStageExecutorBase
{
	private readonly LargeFinalPreparationStage stage = new LargeFinalPreparationStage();

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.FinalPrep;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeChunkMapCoordinate coordinate = ((LargeWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"LargeFinalPreparation failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		int requiredWorkUnit = WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		return DependencyGeometry.DiamondExcludingSelfAndCardinals(chunkX, chunkZ, WorkUnitDefinitions.FinalPrepRadius, requiredWorkUnit);
	}
}
