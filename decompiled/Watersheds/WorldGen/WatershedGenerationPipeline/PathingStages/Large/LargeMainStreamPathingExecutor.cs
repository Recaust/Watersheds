using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Large;

public class LargeMainStreamPathingExecutor : ScaleStageExecutorBase
{
	private readonly LargeMainStreamPathingStages stage = new LargeMainStreamPathingStages();

	private const int ParentHaloRadius = 1;

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.Pathing;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeChunkMapCoordinate coordinate = ((LargeWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		int num = workUnit - WorkUnitDefinitions.LARGE_MAIN_STREAM_PATH_BASE;
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteIteration(coordinate, watershedGeneration, num);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"LargeMainStreamPathing iteration {num} failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (!CrossScaleStreamDrains.MassiveBranchingAvailable || targetWorkUnit != WorkUnitDefinitions.LARGE_MAIN_STREAM_PATH_BASE)
		{
			yield break;
		}
		int massiveFinalPrep = WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION;
		int massiveX = chunkX / 2;
		int massiveZ = chunkZ / 2;
		for (int dx = -1; dx <= 1; dx++)
		{
			for (int dz = -1; dz <= 1; dz++)
			{
				yield return new ExtendedDependency(massiveX + dx, massiveZ + dz, massiveFinalPrep);
			}
		}
	}
}
