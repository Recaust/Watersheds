using System;
using ProtoBuf;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

public static class WaterFlowCommon
{
	public class CardinalNeighbors<TChunk> where TChunk : WatershedChunk
	{
		public TChunk North { get; init; }

		public TChunk East { get; init; }

		public TChunk South { get; init; }

		public TChunk West { get; init; }

		public TChunk GetNeighbor(Mapping.CardinalDirection direction)
		{
			return direction switch
			{
				Mapping.CardinalDirection.NORTH => North, 
				Mapping.CardinalDirection.EAST => East, 
				Mapping.CardinalDirection.SOUTH => South, 
				Mapping.CardinalDirection.WEST => West, 
				_ => throw new ArgumentException($"Invalid direction: {direction}"), 
			};
		}
	}

	public static class WaterFlowExecutorHelper
	{
		public static int GetRequiredNeighborWorkUnit(int targetWorkUnit, int baseWorkUnit, int drainPressureWorkUnit)
		{
			if (targetWorkUnit == baseWorkUnit)
			{
				return drainPressureWorkUnit;
			}
			return targetWorkUnit - 1;
		}
	}

	[ProtoContract]
	public record FlowStage
	{
		[ProtoMember(1)]
		public int Version { get; set; }

		[ProtoMember(2)]
		public Slope Slope { get; init; }

		[ProtoMember(3)]
		public int Stage { get; init; }

		[ProtoMember(4)]
		public double Magnitude { get; init; }

		internal FlowStage()
		{
			Version = 11;
		}

		public FlowStage(Slope slope, int stage, double magnitude)
		{
			Version = 11;
			Slope = slope;
			Stage = stage;
			Magnitude = magnitude;
		}
	}

	public enum IterateFlowResult
	{
		FlowIterated,
		Failure,
		OutOfBounds,
		IsDrain
	}

	public static double GetAngleForDirection(Mapping.CardinalDirection direction)
	{
		return direction switch
		{
			Mapping.CardinalDirection.WEST => 0, 
			Mapping.CardinalDirection.NORTH => 90, 
			Mapping.CardinalDirection.EAST => 180, 
			Mapping.CardinalDirection.SOUTH => 270, 
			_ => throw new ArgumentException($"Invalid cardinal direction: {direction}"), 
		};
	}

	public static CardinalNeighbors<SmallWatershedChunk> LoadSmallNeighbors(SmallChunkMapCoordinate coordinate, WatershedChunkStorage storage)
	{
		return new CardinalNeighbors<SmallWatershedChunk>
		{
			North = storage.GetSmall((X: coordinate.X, Z: coordinate.Z - 1)),
			East = storage.GetSmall((X: coordinate.X + 1, Z: coordinate.Z)),
			South = storage.GetSmall((X: coordinate.X, Z: coordinate.Z + 1)),
			West = storage.GetSmall((X: coordinate.X - 1, Z: coordinate.Z))
		};
	}

	public static CardinalNeighbors<LargeWatershedChunk> LoadLargeNeighbors(LargeChunkMapCoordinate coordinate, WatershedChunkStorage storage)
	{
		return new CardinalNeighbors<LargeWatershedChunk>
		{
			North = storage.GetLarge((X: coordinate.X, Z: coordinate.Z - 1)),
			East = storage.GetLarge((X: coordinate.X + 1, Z: coordinate.Z)),
			South = storage.GetLarge((X: coordinate.X, Z: coordinate.Z + 1)),
			West = storage.GetLarge((X: coordinate.X - 1, Z: coordinate.Z))
		};
	}

	public static bool HasIterationCompleted<TChunk>(TChunk chunk, int flowStageIndexGoal) where TChunk : WatershedChunk
	{
		ArgumentNullException.ThrowIfNull(chunk, "chunk");
		if (chunk.WaterFlowData == null)
		{
			return false;
		}
		return chunk.WaterFlowData.CurrentFlowStageIterationIndex >= flowStageIndexGoal;
	}
}
