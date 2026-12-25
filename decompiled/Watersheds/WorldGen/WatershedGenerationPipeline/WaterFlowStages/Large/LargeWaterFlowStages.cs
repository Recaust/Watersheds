using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Large;

public class LargeWaterFlowStages : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	private WatershedGeneration watershedGeneration;

	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: chunkCoordinate.X, Z: chunkCoordinate.Z));
		if (large == null)
		{
			return TryCompleteStageResult.OutOfBounds;
		}
		int flowStageIndexGoal = 2 + WatershedsConfigAccess.FLOW_STAGE_ITERATIONS_PER_CHUNK - 1;
		switch (TryIterateFlowStage(large.Coordinate, flowStageIndexGoal, large))
		{
		case WaterFlowCommon.IterateFlowResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		case WaterFlowCommon.IterateFlowResult.FlowIterated:
		case WaterFlowCommon.IterateFlowResult.IsDrain:
			return TryCompleteStageResult.Completed;
		default:
			throw new InvalidOperationException($"Failed to iterate water flow for large chunk at X:{large.Coordinate.X}, Z:{large.Coordinate.Z}");
		}
	}

	private WaterFlowCommon.IterateFlowResult TryIterateFlowStage(LargeChunkMapCoordinate chunkCoordinate, int flowStageIndexGoal, LargeWatershedChunk watershedChunk)
	{
		if (watershedChunk == null)
		{
			throw new ArgumentNullException("watershedChunk", "Chunk must be provided by the executor");
		}
		if (watershedChunk.IsDrain())
		{
			return WaterFlowCommon.IterateFlowResult.IsDrain;
		}
		if (WaterFlowCommon.HasIterationCompleted(watershedChunk, flowStageIndexGoal))
		{
			return WaterFlowCommon.IterateFlowResult.FlowIterated;
		}
		return ProcessFlowIteration(flowStageIndexGoal, watershedChunk);
	}

	private WaterFlowCommon.IterateFlowResult ProcessFlowIteration(int flowStageIndexGoal, LargeWatershedChunk watershedChunk)
	{
		int num = flowStageIndexGoal - 1;
		LargeChunkMapCoordinate coordinate = watershedChunk.Coordinate;
		if (num >= 0)
		{
			WaterFlowCommon.IterateFlowResult iterateFlowResult = TryIterateFlowStage(watershedChunk.Coordinate, num, watershedChunk);
			if (iterateFlowResult == WaterFlowCommon.IterateFlowResult.Failure)
			{
				throw new InvalidOperationException($"Failed to process previous iteration {num} for large chunk at X:{coordinate.X}, Z:{coordinate.Z}");
			}
		}
		PrepareChunkIteration(watershedChunk, num, out var previousFlowStage);
		if (watershedChunk.WaterFlowData.HasFlowStage(flowStageIndexGoal))
		{
			return WaterFlowCommon.IterateFlowResult.FlowIterated;
		}
		WaterFlowCommon.FlowStage stage = CalculateFlowStageIteration(flowStageIndexGoal, coordinate, previousFlowStage);
		watershedChunk.WaterFlowData.AddFlowStage(flowStageIndexGoal, stage);
		return WaterFlowCommon.IterateFlowResult.FlowIterated;
	}

	private static void PrepareChunkIteration(LargeWatershedChunk watershedChunk, int previousIterationFromGoal, out WaterFlowCommon.FlowStage previousFlowStage)
	{
		if (previousIterationFromGoal >= 0)
		{
			watershedChunk.WaterFlowData.TryGetFlowStage(previousIterationFromGoal, out previousFlowStage);
		}
		else
		{
			previousFlowStage = watershedChunk.DrainPressureData.DrainchunkPressureFlowStage;
		}
	}

	private WaterFlowCommon.FlowStage CalculateFlowStageIteration(int flowStageIndex, LargeChunkMapCoordinate chunkCoordinate, WaterFlowCommon.FlowStage previousFlowStage)
	{
		WaterFlowCommon.CardinalNeighbors<LargeWatershedChunk> neighbors = WaterFlowCommon.LoadLargeNeighbors(chunkCoordinate, watershedGeneration.chunkStorage);
		WaterFlowCalculator.CardinalInflow cardinalInflow = WaterFlowCalculator.CalculateCardinalInflow(neighbors, flowStageIndex);
		return WaterFlowCalculator.CreateNewFlowStage(previousFlowStage, flowStageIndex, cardinalInflow);
	}
}
