using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Large;

public class LargeWaterFlowExecutor : ScaleStageExecutorBase
{
	private readonly LargeWaterFlowStages stage = new LargeWaterFlowStages();

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.WaterFlow;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeChunkMapCoordinate coordinate = ((LargeWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"LargeWaterFlow failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}
}
