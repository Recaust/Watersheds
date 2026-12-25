using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public interface IWorkCoordinatorContext
{
	SmallWatershedChunk TryGetSmallChunk(int x, int z);

	LargeWatershedChunk TryGetLargeChunk(int x, int z);

	MassiveWatershedChunk TryGetMassiveChunk(int x, int z);

	void PushIfReady(int chunkX, int chunkZ, int targetWorkUnit);

	WatershedGeneration GetWatershedGeneration();

	SmallWatershedChunk EnsureSmallChunkAtWorkUnit(int x, int z, int targetWorkUnit);

	LargeWatershedChunk EnsureLargeChunkAtWorkUnit(int x, int z, int targetWorkUnit);

	SmallWatershedChunk EnsureSmallChunkAtStage(int x, int z, GenerationStage stage);

	LargeWatershedChunk EnsureLargeChunkAtStage(int x, int z, GenerationStage stage);

	MassiveWatershedChunk EnsureMassiveChunkAtWorkUnit(int x, int z, int targetWorkUnit);

	MassiveWatershedChunk EnsureMassiveChunkAtStage(int x, int z, GenerationStage stage);
}
