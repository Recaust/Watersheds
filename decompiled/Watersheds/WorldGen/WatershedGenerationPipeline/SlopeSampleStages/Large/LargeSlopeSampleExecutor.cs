using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Large;

public class LargeSlopeSampleExecutor(GenTerraSampler terrainSampler, int worldSeed) : ScaleStageExecutorBase
{
	private readonly GenTerraSampler terrainSampler = terrainSampler;

	private readonly int worldSeed = worldSeed;

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.SlopeSample;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeChunkMapCoordinate coordinate = ((LargeWatershedChunk)chunk).Coordinate;
		ExecuteInternal(coordinate, coordinator);
	}

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator, int chunkX, int chunkZ, ChunkScale scale)
	{
		LargeChunkMapCoordinate coordinate = new LargeChunkMapCoordinate(chunkX, chunkZ);
		ExecuteInternal(coordinate, coordinator);
	}

	private void ExecuteInternal(LargeChunkMapCoordinate coordinate, IWorkCoordinatorContext coordinator)
	{
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		LargeSlopeSampleStage largeSlopeSampleStage = new LargeSlopeSampleStage(terrainSampler, worldSeed);
		TryCompleteStageResult tryCompleteStageResult = largeSlopeSampleStage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"LargeSlopeSample failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override int GetRequiredNeighborWorkUnit(int targetWorkUnit)
	{
		return -1;
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE >= 0)
		{
			MassiveChunkMapCoordinate massiveChunkMapCoordinate = new LargeChunkMapCoordinate(chunkX, chunkZ).ToMassiveChunkCoordinate();
			yield return new ExtendedDependency(massiveChunkMapCoordinate.X, massiveChunkMapCoordinate.Z, WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE);
		}
	}
}
