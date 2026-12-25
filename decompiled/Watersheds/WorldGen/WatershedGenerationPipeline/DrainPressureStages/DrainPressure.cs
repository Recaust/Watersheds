using System;
using System.Diagnostics;
using Vintagestory.API.MathTools;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;

public static class DrainPressure
{
	public static TryCompleteStageResult Execute<TCoordinate, TChunk>(TChunk watershedChunk, TCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate where TChunk : WatershedChunk
	{
		if (watershedChunk.DrainPressureData != null)
		{
			return TryCompleteStageResult.Completed;
		}
		DrainPressureData drainPressureData = CreateDrainPressureDataForChunk(watershedChunk, chunkCoordinate, watershedGeneration, stopwatch);
		if (drainPressureData == null)
		{
			return TryCompleteStageResult.OutOfBounds;
		}
		watershedChunk.DrainPressureData = drainPressureData;
		InitializePreFlowStages(watershedChunk);
		return TryCompleteStageResult.Completed;
	}

	private static DrainPressureData CreateDrainPressureDataForChunk<TCoordinate>(WatershedChunk watershedChunk, TCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate
	{
		ArgumentNullException.ThrowIfNull(watershedChunk, "watershedChunk");
		if (chunkCoordinate.Scale == ChunkScale.Small)
		{
			if (watershedChunk is SmallWatershedChunk smallWatershedChunk && smallWatershedChunk.Type.IsDrainType())
			{
				return ImmutableUnitCreator.CreateDrainPressureData(watershedChunk.TerrainSampleStage, new ClosestDrainChunk(0, smallWatershedChunk.Coordinate), 0);
			}
		}
		else if (watershedChunk is LargeWatershedChunk largeWatershedChunk && largeWatershedChunk.IsDrain())
		{
			return ImmutableUnitCreator.CreateDrainPressureData(watershedChunk.TerrainSampleStage, new ClosestDrainChunk(0, largeWatershedChunk.Coordinate.ToNorthwestSmallChunk()), 0);
		}
		int pRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS = WatershedsConfigAccess.PRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS;
		ClosestDrainChunk? closestDrainChunk = FindClosestDrainChunk(watershedChunk, chunkCoordinate, pRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS, watershedGeneration, stopwatch);
		WaterFlowCommon.FlowStage drainPressureFlowStage;
		if (!closestDrainChunk.HasValue || closestDrainChunk.Value.DistanceAway > pRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS)
		{
			drainPressureFlowStage = watershedChunk.TerrainSampleStage;
			closestDrainChunk = null;
		}
		else
		{
			drainPressureFlowStage = CreateDrainPressuredFlowStage(watershedChunk, chunkCoordinate, closestDrainChunk.Value);
		}
		return ImmutableUnitCreator.CreateDrainPressureData(drainPressureFlowStage, closestDrainChunk, pRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS);
	}

	private static ClosestDrainChunk? FindClosestDrainChunk<TCoordinate>(WatershedChunk watershedChunk, TCoordinate chunkCoordinate, int distanceToSearchInChunks, WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate
	{
		ArgumentNullException.ThrowIfNull(watershedChunk, "watershedChunk");
		ArgumentOutOfRangeException.ThrowIfNegative(distanceToSearchInChunks, "distanceToSearchInChunks");
		if (chunkCoordinate.Scale == ChunkScale.Small)
		{
			SmallWatershedChunk smallWatershedChunk = watershedChunk as SmallWatershedChunk;
			if (smallWatershedChunk != null && smallWatershedChunk.Type.IsDrainType())
			{
				return new ClosestDrainChunk(0, smallWatershedChunk.Coordinate);
			}
			if (smallWatershedChunk == null || smallWatershedChunk.Type != ChunkType.LAND || distanceToSearchInChunks == 0)
			{
				return null;
			}
		}
		else
		{
			if (watershedChunk is LargeWatershedChunk largeWatershedChunk && largeWatershedChunk.IsDrain())
			{
				return new ClosestDrainChunk(0, largeWatershedChunk.Coordinate.ToNorthwestSmallChunk());
			}
			if (distanceToSearchInChunks == 0)
			{
				return null;
			}
		}
		ClosestDrainChunk? result = SearchAllNeighboursForClosestDrain(chunkCoordinate, distanceToSearchInChunks, watershedGeneration, stopwatch);
		if (result.HasValue && result.Value.DistanceAway > WatershedsConfigAccess.PRESSURE_TOWARDS_DRAIN_RADIUS_IN_CHUNKS)
		{
			result = null;
		}
		return result;
	}

	private static ClosestDrainChunk? SearchAllNeighboursForClosestDrain<TCoordinate>(TCoordinate centerCoordinate, int distanceToSearchInChunks, WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate
	{
		ClosestDrainChunk? result = null;
		TCoordinate[] array = new TCoordinate[4]
		{
			(TCoordinate)centerCoordinate.North(),
			(TCoordinate)centerCoordinate.East(),
			(TCoordinate)centerCoordinate.South(),
			(TCoordinate)centerCoordinate.West()
		};
		TCoordinate[] array2 = array;
		foreach (TCoordinate neighbourCoordinate in array2)
		{
			ClosestDrainChunk? closestDrainChunk = SearchNeighbourChunkForDrainChunk(neighbourCoordinate, distanceToSearchInChunks, watershedGeneration, stopwatch);
			if (closestDrainChunk.HasValue)
			{
				int num = closestDrainChunk.Value.DistanceAway + 1;
				if (!result.HasValue || result.Value.DistanceAway > num)
				{
					result = new ClosestDrainChunk(num, closestDrainChunk.Value.Coordinate);
				}
			}
		}
		return result;
	}

	private static ClosestDrainChunk? SearchNeighbourChunkForDrainChunk<TCoordinate>(TCoordinate neighbourCoordinate, int distanceToSearchInChunks, WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate
	{
		if (neighbourCoordinate.Scale == ChunkScale.Small)
		{
			SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: neighbourCoordinate.X, Z: neighbourCoordinate.Z));
			if (small != null)
			{
				return FindClosestDrainChunk(small, neighbourCoordinate, distanceToSearchInChunks - 1, watershedGeneration, stopwatch);
			}
		}
		else
		{
			LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: neighbourCoordinate.X, Z: neighbourCoordinate.Z));
			if (large != null)
			{
				return FindClosestDrainChunk(large, neighbourCoordinate, distanceToSearchInChunks - 1, watershedGeneration, stopwatch);
			}
		}
		return null;
	}

	private static WaterFlowCommon.FlowStage CreateDrainPressuredFlowStage<TCoordinate>(WatershedChunk watershedChunk, TCoordinate chunkCoordinate, ClosestDrainChunk closestDrainChunk) where TCoordinate : struct, IChunkCoordinate
	{
		ArgumentNullException.ThrowIfNull(watershedChunk, "watershedChunk");
		WaterFlowCommon.FlowStage terrainSampleStage = watershedChunk.TerrainSampleStage;
		Slope slope = terrainSampleStage.Slope;
		double value = 1.0 / terrainSampleStage.Magnitude;
		double value2 = 1.0 / (double)closestDrainChunk.DistanceAway;
		value = Math.Clamp(value, 0.0, 1.0);
		value2 = Math.Clamp(value2, 0.0, 1.0);
		double pEAK_ANGLE_PRESSURE_TOWARDS_DRAIN = WatershedsConfigAccess.PEAK_ANGLE_PRESSURE_TOWARDS_DRAIN;
		double adjustmentLimit = pEAK_ANGLE_PRESSURE_TOWARDS_DRAIN * value * value2;
		WorldMapCoordinate centerWorldCoordinate;
		WorldMapCoordinate centerWorldCoordinate2;
		if (chunkCoordinate.Scale == ChunkScale.Small)
		{
			centerWorldCoordinate = new SmallChunkMapCoordinate(chunkCoordinate.X, chunkCoordinate.Z).GetCenterWorldCoordinate();
			centerWorldCoordinate2 = closestDrainChunk.Coordinate.GetCenterWorldCoordinate();
		}
		else
		{
			centerWorldCoordinate = new LargeChunkMapCoordinate(chunkCoordinate.X, chunkCoordinate.Z).GetCenterWorldCoordinate();
			LargeChunkMapCoordinate largeChunkMapCoordinate = new LargeChunkMapCoordinate(closestDrainChunk.Coordinate.X / 2, closestDrainChunk.Coordinate.Z / 2);
			centerWorldCoordinate2 = largeChunkMapCoordinate.GetCenterWorldCoordinate();
		}
		Vec2d cardinalVector = new Vec2d(centerWorldCoordinate2.X - centerWorldCoordinate.X, centerWorldCoordinate2.Z - centerWorldCoordinate.Z);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		double inflowAnglePressure = Mapping.AdjustAngle(slope.DegreesAngle, polarVector.Angle, 1.0, adjustmentLimit);
		Slope slope2 = new Slope(slope.Magnitude, inflowAnglePressure, slope.Height);
		return new WaterFlowCommon.FlowStage(slope2, 1, terrainSampleStage.Magnitude);
	}

	public static void InitializePreFlowStages<TChunk>(TChunk chunk) where TChunk : WatershedChunk
	{
		ArgumentNullException.ThrowIfNull(chunk, "chunk");
		TChunk val = chunk;
		if (val.WaterFlowData == null)
		{
			WaterFlowData waterFlowData2;
			WaterFlowData waterFlowData = (waterFlowData2 = ImmutableUnitCreator.CreateWaterFlowData());
			val.WaterFlowData = waterFlowData;
		}
		if (!chunk.WaterFlowData.HasFlowStage(0))
		{
			WaterFlowCommon.FlowStage slopeSampleFlowStage = chunk.SlopeSampleData.SlopeSampleFlowStage;
			chunk.WaterFlowData.AddFlowStage(0, slopeSampleFlowStage);
		}
		if (!chunk.WaterFlowData.HasFlowStage(1))
		{
			WaterFlowCommon.FlowStage drainchunkPressureFlowStage = chunk.DrainPressureData.DrainchunkPressureFlowStage;
			chunk.WaterFlowData.AddFlowStage(1, drainchunkPressureFlowStage);
		}
	}
}
