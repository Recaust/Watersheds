using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Massive;

public class MassiveFinalPreparationExecutor : ScaleStageExecutorBase
{
	private readonly MassiveFinalPreparationStage stage = new MassiveFinalPreparationStage();

	protected override ChunkScale Scale => ChunkScale.Massive;

	protected override StageKind Kind => StageKind.FinalPrep;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		MassiveChunkMapCoordinate coordinate = ((MassiveWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"MassiveFinalPreparationStage failed for the chunk at {coordinate.X}, {coordinate.Z}");
		}
	}
}
