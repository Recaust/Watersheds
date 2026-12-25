namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public readonly struct ExtendedDependency(int chunkX, int chunkZ, int requiredWorkUnit)
{
	public readonly int ChunkX = chunkX;

	public readonly int ChunkZ = chunkZ;

	public readonly int RequiredWorkUnit = requiredWorkUnit;

	public bool IsLargeScale => WorkUnitDefinitions.IsLargeScaleWorkUnit(RequiredWorkUnit);

	public ChunkScale Scale => WorkUnitDefinitions.GetScaleForWorkUnit(RequiredWorkUnit);
}
