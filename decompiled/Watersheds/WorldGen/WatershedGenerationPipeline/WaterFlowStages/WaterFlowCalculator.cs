using System;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

public static class WaterFlowCalculator
{
	public record CardinalInflow(double InflowFromSouth, double InflowFromWest, double InflowFromNorth, double InflowFromEast);

	private const double FULL_CIRCLE = 360.0;

	private const double HALF_CIRCLE = 180.0;

	private const double QUARTER_CIRCLE = 90.0;

	public static CardinalInflow CalculateCardinalInflow<TChunk>(WaterFlowCommon.CardinalNeighbors<TChunk> neighbors, int flowStageIndex) where TChunk : WatershedChunk
	{
		double inflowFromNorth = CalculateInflowFromNeighbor(neighbors.North, flowStageIndex, Mapping.CardinalDirection.SOUTH);
		double inflowFromEast = CalculateInflowFromNeighbor(neighbors.East, flowStageIndex, Mapping.CardinalDirection.WEST);
		double inflowFromSouth = CalculateInflowFromNeighbor(neighbors.South, flowStageIndex, Mapping.CardinalDirection.NORTH);
		double inflowFromWest = CalculateInflowFromNeighbor(neighbors.West, flowStageIndex, Mapping.CardinalDirection.EAST);
		return new CardinalInflow(inflowFromSouth, inflowFromWest, inflowFromNorth, inflowFromEast);
	}

	public static double CalculateInflowFromNeighbor<TChunk>(TChunk adjacentChunk, int flowStageIndex, Mapping.CardinalDirection directionTowardsUs) where TChunk : WatershedChunk
	{
		if (adjacentChunk?.WaterFlowData == null)
		{
			return 0.0;
		}
		if (IsDrainChunk(adjacentChunk))
		{
			return 0.0;
		}
		if (!adjacentChunk.WaterFlowData.TryGetFlowStage(flowStageIndex, out var stage))
		{
			return 0.0;
		}
		double degreesAngle = stage.Slope.DegreesAngle;
		double angleForDirection = WaterFlowCommon.GetAngleForDirection(directionTowardsUs);
		double angleDifference = GetAngleDifference(degreesAngle, angleForDirection);
		if (angleDifference > 90.0)
		{
			return 0.0;
		}
		double num = CalculateLinearInflowCoefficient(angleDifference);
		return Math.Max(0.0, stage.Magnitude * num);
	}

	private static double CalculateLinearInflowCoefficient(double angleDifference)
	{
		return 1.0 - 2.0 * angleDifference / 180.0;
	}

	private static double GetAngleDifference(double angle1, double angle2)
	{
		double num = Math.Abs(angle1 - angle2);
		if (num > 180.0)
		{
			num = 360.0 - num;
		}
		return num;
	}

	private static bool IsDrainChunk<TChunk>(TChunk chunk) where TChunk : WatershedChunk
	{
		if (!(chunk is SmallWatershedChunk smallWatershedChunk))
		{
			if (chunk is LargeWatershedChunk largeWatershedChunk)
			{
				return largeWatershedChunk.Type.IsDrainType();
			}
			return false;
		}
		return smallWatershedChunk.Type.IsDrainType();
	}

	public static WaterFlowCommon.FlowStage CreateNewFlowStage(WaterFlowCommon.FlowStage previousFlowStage, int iterationIndex, CardinalInflow cardinalInflow)
	{
		ArgumentNullException.ThrowIfNull(previousFlowStage, "previousFlowStage");
		ArgumentNullException.ThrowIfNull(cardinalInflow, "cardinalInflow");
		if (iterationIndex < 0)
		{
			throw new ArgumentOutOfRangeException("iterationIndex", "Iteration index must be non-negative");
		}
		Slope slope = new Slope(previousFlowStage.Slope.Magnitude, previousFlowStage.Slope.DegreesAngle, previousFlowStage.Slope.Height);
		double num = cardinalInflow.InflowFromSouth + cardinalInflow.InflowFromWest + cardinalInflow.InflowFromNorth + cardinalInflow.InflowFromEast;
		double magnitude = previousFlowStage.Magnitude + num;
		return new WaterFlowCommon.FlowStage(slope, iterationIndex, magnitude);
	}
}
