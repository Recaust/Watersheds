using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public abstract class WatershedGenStage<TCoordinate, TChunk> where TCoordinate : struct, IChunkCoordinate where TChunk : WatershedChunk
{
	public abstract TryCompleteStageResult TryCompleteStage(TCoordinate chunkCoordinate, WatershedGeneration watershedGeneration);

	protected FindOrGenerateChunkResult LoadChunk(TCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, out WatershedChunk watershedChunk)
	{
		int x = chunkCoordinate.X;
		int z = chunkCoordinate.Z;
		int item = x;
		if (chunkCoordinate.Scale == ChunkScale.Small)
		{
			if ((watershedChunk = watershedGeneration.chunkStorage.GetSmall((X: item, Z: z))) == null)
			{
				return FindOrGenerateChunkResult.OutOfBounds;
			}
			return FindOrGenerateChunkResult.Found;
		}
		if (chunkCoordinate.Scale == ChunkScale.Large)
		{
			if ((watershedChunk = watershedGeneration.chunkStorage.GetLarge((X: item, Z: z))) == null)
			{
				return FindOrGenerateChunkResult.OutOfBounds;
			}
			return FindOrGenerateChunkResult.Found;
		}
		if (chunkCoordinate.Scale == ChunkScale.Massive)
		{
			if ((watershedChunk = watershedGeneration.chunkStorage.GetMassive((X: item, Z: z))) == null)
			{
				return FindOrGenerateChunkResult.OutOfBounds;
			}
			return FindOrGenerateChunkResult.Found;
		}
		throw new NotImplementedException($"Unimplemented chunk scale: {chunkCoordinate.Scale}");
	}
}
