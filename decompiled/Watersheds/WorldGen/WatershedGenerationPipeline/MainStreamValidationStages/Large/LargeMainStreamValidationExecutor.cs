using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Large;

public class LargeMainStreamValidationExecutor : ScaleStageExecutorBase
{
	private readonly LargeMainStreamValidationStage stage = new LargeMainStreamValidationStage();

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override StageKind Kind => StageKind.Validation;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		LargeWatershedChunk largeWatershedChunk = (LargeWatershedChunk)chunk;
		LargeChunkMapCoordinate coordinate = largeWatershedChunk.Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		bool flag = workUnit == WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE;
		bool flag2 = largeWatershedChunk.LastCompletedStageGroup >= GenerationStage.LargeMainStreamValidation;
		if (!flag & flag2)
		{
			SkipRemainingValidationUnits(chunk, workUnit, watershedGeneration);
			return;
		}
		TryCompleteStageResult tryCompleteStageResult = stage.TryCompleteStage(coordinate, watershedGeneration);
		if (tryCompleteStageResult == TryCompleteStageResult.Completed)
		{
			SkipRemainingValidationUnits(chunk, workUnit, watershedGeneration);
		}
		else if ((tryCompleteStageResult == TryCompleteStageResult.Failed) & flag)
		{
			throw new InvalidOperationException($"LargeMainStreamValidation failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	private static void SkipRemainingValidationUnits(WatershedChunk chunk, int workUnit, WatershedGeneration watershedGeneration)
	{
		int num = WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		if (workUnit < num)
		{
			chunk.SkipToWorkUnit(num, watershedGeneration.chunkStorage);
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (targetWorkUnit != WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE)
		{
			yield break;
		}
		if (!WorkUnitDefinitions.Layout(ChunkScale.Massive).IsEmpty)
		{
			int chunkX2 = chunkX / 2;
			int chunkZ2 = chunkZ / 2;
			int lastMassiveValidation = WorkUnitDefinitions.MASSIVE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.MassiveValidationRestarts - 1;
			yield return new ExtendedDependency(chunkX2, chunkZ2, lastMassiveValidation);
			foreach (ExtendedDependency crossScaleDependency in GetCrossScaleDependencies(chunkX, chunkZ, lastMassiveValidation))
			{
				yield return crossScaleDependency;
			}
		}
		int requiredWorkUnit = WorkUnitDefinitions.LARGE_MAIN_STREAM_PATH_BASE + WorkUnitDefinitions.PathingIterations - 1;
		foreach (ExtendedDependency item in ValidationApronGeometry.PrunedApronDependencies(chunkX, chunkZ, ChunkScale.Large, requiredWorkUnit))
		{
			yield return item;
		}
	}

	private static IEnumerable<ExtendedDependency> GetCrossScaleDependencies(int chunkX, int chunkZ, int lastMassiveValidation)
	{
		WatershedChunkStorage storage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (storage == null)
		{
			yield break;
		}
		ConcurrentHashSet<LargeChunkMapCoordinate> concurrentHashSet = storage.GetLarge((X: chunkX, Z: chunkZ))?.LargeMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
		if (concurrentHashSet == null)
		{
			yield break;
		}
		HashSet<(int X, int Z)> emitted = new HashSet<(int, int)> { (chunkX / 2, chunkZ / 2) };
		foreach (LargeChunkMapCoordinate item4 in concurrentHashSet)
		{
			StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = storage.GetLargeStreamSystem(item4);
			if (largeStreamSystem == null || largeStreamSystem.validationComplete)
			{
				continue;
			}
			foreach (LargeChunkMapCoordinate orderedCoordinate in largeStreamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
			{
				MassiveChunkMapCoordinate parentMassive = orderedCoordinate.ToMassiveChunkCoordinate();
				if (emitted.Add((parentMassive.X, parentMassive.Z)))
				{
					yield return new ExtendedDependency(parentMassive.X, parentMassive.Z, lastMassiveValidation);
				}
				(sbyte Dx, sbyte Dz)[] diamondOffsets = InfluenceGeometry.DiamondOffsets;
				for (int i = 0; i < diamondOffsets.Length; i++)
				{
					(sbyte Dx, sbyte Dz) tuple = diamondOffsets[i];
					sbyte item = tuple.Dx;
					sbyte item2 = tuple.Dz;
					(int, int) item3 = (parentMassive.X + item, parentMassive.Z + item2);
					if (emitted.Add(item3))
					{
						yield return new ExtendedDependency(item3.Item1, item3.Item2, lastMassiveValidation);
					}
				}
			}
		}
	}
}
