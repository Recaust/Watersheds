using System;
using System.Collections.Generic;
using Vintagestory.API.Server;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

public class SmallSlopeSampleExecutor(ICoreServerAPI api, int regionSize, GenTerraSampler terrainSampler) : ScaleStageExecutorBase
{
	private readonly ICoreServerAPI api = api;

	private readonly int regionSize = regionSize;

	private readonly GenTerraSampler terrainSampler = terrainSampler;

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.SlopeSample;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallChunkMapCoordinate coordinate = ((SmallWatershedChunk)chunk).Coordinate;
		ExecuteInternal(coordinate, coordinator);
	}

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator, int chunkX, int chunkZ, ChunkScale scale)
	{
		SmallChunkMapCoordinate coordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		ExecuteInternal(coordinate, coordinator);
	}

	private void ExecuteInternal(SmallChunkMapCoordinate coordinate, IWorkCoordinatorContext coordinator)
	{
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		SmallSlopeSampleStage smallSlopeSampleStage = new SmallSlopeSampleStage(api, regionSize, terrainSampler);
		TryCompleteStageResult tryCompleteStageResult = smallSlopeSampleStage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"SmallSlopeSample failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override int GetRequiredNeighborWorkUnit(int targetWorkUnit)
	{
		return -1;
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		int chunkX2 = chunkX / 2;
		int chunkZ2 = chunkZ / 2;
		yield return new ExtendedDependency(chunkX2, chunkZ2, WorkUnitDefinitions.LARGE_SLOPE_SAMPLE);
	}
}
