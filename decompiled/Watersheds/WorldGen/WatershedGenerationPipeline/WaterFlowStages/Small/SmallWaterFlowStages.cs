using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Small;

public class SmallWaterFlowStages : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	private WatershedGeneration watershedGeneration;

	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		throw new InvalidOperationException("TryCompleteStage should not be called. Use TryCompleteIteration instead");
	}

	public TryCompleteStageResult TryCompleteIteration(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, int iterationIndex)
	{
		this.watershedGeneration = watershedGeneration;
		SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: chunkCoordinate.X, Z: chunkCoordinate.Z));
		if (small == null)
		{
			return TryCompleteStageResult.OutOfBounds;
		}
		if (small.Type != ChunkType.LAND)
		{
			return TryCompleteStageResult.Completed;
		}
		int num = iterationIndex + 2;
		if (WaterFlowCommon.HasIterationCompleted(small, num))
		{
			return TryCompleteStageResult.Completed;
		}
		return ProcessSingleIteration(small, num) switch
		{
			WaterFlowCommon.IterateFlowResult.FlowIterated => TryCompleteStageResult.Completed, 
			WaterFlowCommon.IterateFlowResult.OutOfBounds => TryCompleteStageResult.OutOfBounds, 
			_ => TryCompleteStageResult.Failed, 
		};
	}

	private WaterFlowCommon.IterateFlowResult ProcessSingleIteration(SmallWatershedChunk watershedChunk, int flowStageIndex)
	{
		SmallChunkMapCoordinate coordinate = watershedChunk.Coordinate;
		int num = flowStageIndex - 1;
		WaterFlowCommon.CardinalNeighbors<SmallWatershedChunk> neighbors = WaterFlowCommon.LoadSmallNeighbors(coordinate, watershedGeneration.chunkStorage);
		if (!watershedChunk.WaterFlowData.TryGetFlowStage(num, out var stage))
		{
			throw new InvalidOperationException($"Chunk at {coordinate.X},{coordinate.Z} does not have flow stage {num}");
		}
		WaterFlowCalculator.CardinalInflow cardinalInflow = WaterFlowCalculator.CalculateCardinalInflow(neighbors, num);
		WaterFlowCommon.FlowStage stage2 = WaterFlowCalculator.CreateNewFlowStage(stage, flowStageIndex, cardinalInflow);
		if (!watershedChunk.WaterFlowData.HasFlowStage(flowStageIndex))
		{
			watershedChunk.WaterFlowData.AddFlowStage(flowStageIndex, stage2);
		}
		return WaterFlowCommon.IterateFlowResult.FlowIterated;
	}
}
