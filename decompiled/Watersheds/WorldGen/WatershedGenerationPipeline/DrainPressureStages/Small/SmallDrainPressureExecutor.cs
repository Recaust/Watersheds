using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Small;

public class SmallDrainPressureExecutor : ScaleStageExecutorBase
{
	private readonly SmallDrainPressureStage stage = new SmallDrainPressureStage();

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.DrainPressure;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallChunkMapCoordinate coordinate = ((SmallWatershedChunk)chunk).Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Failed)
		{
			throw new InvalidOperationException($"SmallDrainPressure failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		return DependencyGeometry.DiamondExcludingSelfAndCardinals(chunkX, chunkZ, WorkUnitDefinitions.DrainSearchRadius, WorkUnitDefinitions.SMALL_SLOPE_SAMPLE);
	}
}
