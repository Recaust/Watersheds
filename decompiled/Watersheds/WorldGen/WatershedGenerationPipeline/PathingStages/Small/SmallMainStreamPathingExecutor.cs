using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Small;

public class SmallMainStreamPathingExecutor : ScaleStageExecutorBase
{
	private readonly SmallMainStreamPathingStages stage = new SmallMainStreamPathingStages();

	private const int ParentHaloRadius = 1;

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.Pathing;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallChunkMapCoordinate coordinate = ((SmallWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		int num = workUnit - WorkUnitDefinitions.SMALL_MAIN_STREAM_PATH_BASE;
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteIteration(coordinate, watershedGeneration, num);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"SmallMainStreamPathing iteration {num} failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (targetWorkUnit != WorkUnitDefinitions.SMALL_MAIN_STREAM_PATH_BASE)
		{
			yield break;
		}
		bool massiveAvailable = CrossScaleStreamDrains.MassiveBranchingAvailable;
		int largeFinalPrep = WorkUnitDefinitions.LARGE_FINAL_PREPARATION;
		int massiveFinalPrep = WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION;
		int largeX = chunkX / 2;
		int largeZ = chunkZ / 2;
		int massiveX = chunkX / 4;
		int massiveZ = chunkZ / 4;
		for (int dx = -1; dx <= 1; dx++)
		{
			for (int dz = -1; dz <= 1; dz++)
			{
				yield return new ExtendedDependency(largeX + dx, largeZ + dz, largeFinalPrep);
				if (massiveAvailable)
				{
					yield return new ExtendedDependency(massiveX + dx, massiveZ + dz, massiveFinalPrep);
				}
			}
		}
	}
}
