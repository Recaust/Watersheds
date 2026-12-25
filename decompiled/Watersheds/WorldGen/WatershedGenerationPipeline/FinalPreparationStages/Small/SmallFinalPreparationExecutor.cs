using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Small;

public class SmallFinalPreparationExecutor : ScaleStageExecutorBase
{
	private readonly SmallFinalPreparationStage stage = new SmallFinalPreparationStage();

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.FinalPrep;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallChunkMapCoordinate coordinate = ((SmallWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"SmallFinalPreparation failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		int requiredWorkUnit = WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		return DependencyGeometry.DiamondExcludingSelfAndCardinals(chunkX, chunkZ, WorkUnitDefinitions.FinalPrepRadius, requiredWorkUnit);
	}
}
