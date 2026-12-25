using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Small;

public class SmallWaterFlowExecutor : ScaleStageExecutorBase
{
	private readonly SmallWaterFlowStages stage = new SmallWaterFlowStages();

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.WaterFlow;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallChunkMapCoordinate coordinate = ((SmallWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		int num = workUnit - WorkUnitDefinitions.SMALL_WATER_FLOW_BASE;
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteIteration(coordinate, watershedGeneration, num);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"SmallWaterFlow iteration {num} failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}
}
