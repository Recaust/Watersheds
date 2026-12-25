using System;
using System.Collections.Generic;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public interface IWorkUnitExecutor
{
	bool ConeTerminatesAtDrains => false;

	void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator);

	void Execute(WatershedChunk chunk, int workUnit, IWorkCoordinatorContext coordinator, int chunkX, int chunkZ, ChunkScale scale)
	{
		throw new InvalidOperationException($"Work unit {workUnit} does not support creating new chunks. Chunk must exist before execution.");
	}

	int GetRequiredNeighborWorkUnit(int targetWorkUnit);

	IEnumerable<ExtendedDependency> GetExtendedDependencies(int chunkX, int chunkZ, int targetWorkUnit);
}
