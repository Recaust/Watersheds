using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

public class SmallMainStreamValidationExecutor : ScaleStageExecutorBase
{
	private readonly SmallMainStreamValidationStage stage = new SmallMainStreamValidationStage();

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override StageKind Kind => StageKind.Validation;

	public override void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator)
	{
		SmallWatershedChunk smallWatershedChunk = (SmallWatershedChunk)chunk;
		SmallChunkMapCoordinate coordinate = smallWatershedChunk.Coordinate;
		WatershedGeneration watershedGeneration = coordinator.GetWatershedGeneration();
		bool flag = workUnit == WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE;
		bool flag2 = smallWatershedChunk.LastCompletedStageGroup >= GenerationStage.SmallMainStreamValidation;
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
			throw new InvalidOperationException($"SmallMainStreamValidation failed for chunk at {coordinate.X}, {coordinate.Z}");
		}
	}

	private static void SkipRemainingValidationUnits(WatershedChunk chunk, int workUnit, WatershedGeneration watershedGeneration)
	{
		int num = WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		if (workUnit < num)
		{
			chunk.SkipToWorkUnit(num, watershedGeneration.chunkStorage);
		}
	}

	public override IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (targetWorkUnit != WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE)
		{
			yield break;
		}
		int chunkX2 = chunkX / 2;
		int chunkZ2 = chunkZ / 2;
		int lastLargeValidation = WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		yield return new ExtendedDependency(chunkX2, chunkZ2, lastLargeValidation);
		int lastMassiveValidation = -1;
		if (!WorkUnitDefinitions.Layout(ChunkScale.Massive).IsEmpty)
		{
			int chunkX3 = chunkX / 4;
			int chunkZ3 = chunkZ / 4;
			lastMassiveValidation = WorkUnitDefinitions.MASSIVE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.MassiveValidationRestarts - 1;
			yield return new ExtendedDependency(chunkX3, chunkZ3, lastMassiveValidation);
		}
		foreach (ExtendedDependency crossScaleDependency in GetCrossScaleDependencies(chunkX, chunkZ, lastLargeValidation, lastMassiveValidation))
		{
			yield return crossScaleDependency;
		}
		int requiredWorkUnit = WorkUnitDefinitions.SMALL_MAIN_STREAM_PATH_BASE + WorkUnitDefinitions.PathingIterations - 1;
		foreach (ExtendedDependency item in ValidationApronGeometry.PrunedApronDependencies(chunkX, chunkZ, ChunkScale.Small, requiredWorkUnit))
		{
			yield return item;
		}
	}

	private static IEnumerable<ExtendedDependency> GetCrossScaleDependencies(int chunkX, int chunkZ, int lastLargeValidation, int lastMassiveValidation)
	{
		WatershedChunkStorage storage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (storage == null)
		{
			yield break;
		}
		ConcurrentHashSet<SmallChunkMapCoordinate> concurrentHashSet = storage.GetSmall((X: chunkX, Z: chunkZ))?.MainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
		if (concurrentHashSet == null)
		{
			yield break;
		}
		HashSet<(int X, int Z)> emitted = new HashSet<(int, int)> { (chunkX / 2, chunkZ / 2) };
		HashSet<(int X, int Z)> emittedMassive = new HashSet<(int, int)> { (chunkX / 4, chunkZ / 4) };
		foreach (SmallChunkMapCoordinate item7 in concurrentHashSet)
		{
			StreamSystem<SmallChunkMapCoordinate> drainChunksStream = storage.GetDrainChunksStream((X: item7.X, Z: item7.Z));
			if (drainChunksStream == null || drainChunksStream.validationComplete)
			{
				continue;
			}
			foreach (SmallChunkMapCoordinate orderedCoordinate in drainChunksStream.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
			{
				LargeChunkMapCoordinate parentLarge = orderedCoordinate.ToLargeChunkCoordinate();
				if (emitted.Add((parentLarge.X, parentLarge.Z)))
				{
					yield return new ExtendedDependency(parentLarge.X, parentLarge.Z, lastLargeValidation);
				}
				(sbyte Dx, sbyte Dz)[] diamondOffsets = InfluenceGeometry.DiamondOffsets;
				for (int i = 0; i < diamondOffsets.Length; i++)
				{
					(sbyte Dx, sbyte Dz) tuple = diamondOffsets[i];
					sbyte item = tuple.Dx;
					sbyte item2 = tuple.Dz;
					(int, int) item3 = (parentLarge.X + item, parentLarge.Z + item2);
					if (emitted.Add(item3))
					{
						yield return new ExtendedDependency(item3.Item1, item3.Item2, lastLargeValidation);
					}
				}
				if (lastMassiveValidation < 0)
				{
					continue;
				}
				MassiveChunkMapCoordinate parentMassive = parentLarge.ToMassiveChunkCoordinate();
				if (emittedMassive.Add((parentMassive.X, parentMassive.Z)))
				{
					yield return new ExtendedDependency(parentMassive.X, parentMassive.Z, lastMassiveValidation);
				}
				diamondOffsets = InfluenceGeometry.DiamondOffsets;
				for (int i = 0; i < diamondOffsets.Length; i++)
				{
					(sbyte Dx, sbyte Dz) tuple2 = diamondOffsets[i];
					sbyte item4 = tuple2.Dx;
					sbyte item5 = tuple2.Dz;
					(int, int) item6 = (parentMassive.X + item4, parentMassive.Z + item5);
					if (emittedMassive.Add(item6))
					{
						yield return new ExtendedDependency(item6.Item1, item6.Item2, lastMassiveValidation);
					}
				}
			}
		}
	}
}
