using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Large;

public class LargeMainStreamPathingStages : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	private readonly LargeMainStreamPathingGeneration largeMainStreamPathingGeneration = new LargeMainStreamPathingGeneration();

	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		int iterationIndex = WatershedsConfigAccess.MAIN_STREAM_PATH_ITERATION_DISTANCE - 1;
		return TryCompleteIteration(chunkCoordinate, watershedGeneration, iterationIndex);
	}

	public TryCompleteStageResult TryCompleteIteration(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, int iterationIndex)
	{
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
			largeMainStreamPathingGeneration.watershedGeneration = watershedGeneration;
			largeMainStreamPathingGeneration.IterateStreamStartingOnThisChunk(chunkCoordinate.X, chunkCoordinate.Z, iterationIndex, (LargeWatershedChunk)watershedChunk);
			return TryCompleteStageResult.Completed;
		}
	}
}
