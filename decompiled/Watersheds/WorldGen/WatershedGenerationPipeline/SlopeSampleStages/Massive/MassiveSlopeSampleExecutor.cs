using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Massive;

public class MassiveSlopeSampleExecutor(GenTerraSampler terrainSampler, int worldSeed) : ScaleStageExecutorBase
{
	private readonly GenTerraSampler terrainSampler = terrainSampler;

	private readonly int worldSeed = worldSeed;

	protected override ChunkScale Scale => ChunkScale.Massive;

	protected override StageKind Kind => StageKind.SlopeSample;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		MassiveChunkMapCoordinate coordinate = ((MassiveWatershedChunk)chunk).Coordinate;
		ExecuteInternal(coordinate, coordinator);
	}

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator, int chunkX, int chunkZ, ChunkScale scale)
	{
		MassiveChunkMapCoordinate coordinate = new MassiveChunkMapCoordinate(chunkX, chunkZ);
		ExecuteInternal(coordinate, coordinator);
	}

	private void ExecuteInternal(MassiveChunkMapCoordinate coordinate, IWorkCoordinatorContext coordinator)
	{
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		MassiveSlopeSampleStage massiveSlopeSampleStage = new MassiveSlopeSampleStage(terrainSampler, worldSeed);
		TryCompleteStageResult tryCompleteStageResult = massiveSlopeSampleStage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"MassiveSlopeSample failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override int GetRequiredNeighborWorkUnit(int targetWorkUnit)
	{
		return -1;
	}
}
