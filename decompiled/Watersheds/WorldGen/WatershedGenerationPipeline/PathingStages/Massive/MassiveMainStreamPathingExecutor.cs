using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Massive;

public class MassiveMainStreamPathingExecutor : ScaleStageExecutorBase
{
	private readonly MassiveMainStreamPathingStages stage = new MassiveMainStreamPathingStages();

	protected override ChunkScale Scale => ChunkScale.Massive;

	protected override StageKind Kind => StageKind.Pathing;

	public override bool ConeTerminatesAtDrains => true;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		MassiveChunkMapCoordinate coordinate = ((MassiveWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		int num = workUnit - WorkUnitDefinitions.MASSIVE_MAIN_STREAM_PATH_BASE;
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteIteration(coordinate, watershedGeneration, num);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"MassiveMainStreamPathing iteration {num} failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		MassiveWatershedChunk massiveWatershedChunk = watershedChunkStorage?.GetMassive((X: chunkX, Z: chunkZ));
		if (massiveWatershedChunk == null || !massiveWatershedChunk.IsOceanDrain || watershedChunkStorage.GetCachedIsDrainAreaLargeEnough((X: chunkX, Z: chunkZ), ChunkScale.Massive).HasValue)
		{
			yield break;
		}
		int radius = WatershedsConfigAccess.DRAIN_AREA_RADIUS;
		int slopeSampleUnit = WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE;
		for (int dx = -radius; dx <= radius; dx++)
		{
			int dzMax = radius - Math.Abs(dx);
			for (int dz = -dzMax; dz <= dzMax; dz++)
			{
				if (dx != 0 || dz != 0)
				{
					yield return new ExtendedDependency(chunkX + dx, chunkZ + dz, slopeSampleUnit);
				}
			}
		}
	}
}
