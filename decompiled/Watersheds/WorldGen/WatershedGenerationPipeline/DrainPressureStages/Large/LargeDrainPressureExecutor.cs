using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Large;

public class LargeDrainPressureExecutor : ScaleStageExecutorBase
{
	private readonly LargeDrainPressureStage stage = new LargeDrainPressureStage();

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.DrainPressure;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeChunkMapCoordinate coordinate = ((LargeWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"LargeDrainPressure failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		return DependencyGeometry.DiamondExcludingSelfAndCardinals(chunkX, chunkZ, WorkUnitDefinitions.DrainSearchRadius, WorkUnitDefinitions.LARGE_SLOPE_SAMPLE);
	}
}
