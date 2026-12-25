using System;
using System.Collections.Generic;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public abstract class ScaleStageExecutorBase : IWorkUnitExecutor
{
	protected abstract ChunkScale Scale { get; }

	protected abstract StageKind Kind { get; }

	public virtual bool ConeTerminatesAtDrains => false;

	public abstract void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator);

	public virtual void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator, int chunkX, int chunkZ, ChunkScale scale)
	{
		throw new InvalidOperationException($"Work unit {workUnit} does not support creating new chunks. Chunk must exist before execution.");
	}

	public virtual int GetRequiredNeighborWorkUnit(int targetWorkUnit)
	{
		ScaleWorkUnitLayout scaleWorkUnitLayout = WorkUnitDefinitions.Layout(Scale);
		StageBlock value = scaleWorkUnitLayout.BlockFor(Kind).Value;
		if (targetWorkUnit != value.Base)
		{
			return targetWorkUnit - 1;
		}
		return scaleWorkUnitLayout.LastUnitOfBlockBefore(value);
	}

	public virtual IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit)
	{
		return Array.Empty<ExtendedDependency>();
	}
}
