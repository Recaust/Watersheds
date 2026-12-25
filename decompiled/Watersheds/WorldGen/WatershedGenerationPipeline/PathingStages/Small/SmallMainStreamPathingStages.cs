using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Small;

public class SmallMainStreamPathingStages : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	private readonly SmallMainStreamPathingGeneration smallMainStreamPathingGeneration = new SmallMainStreamPathingGeneration();

	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		int iterationIndex = WatershedsConfigAccess.MAIN_STREAM_PATH_ITERATION_DISTANCE - 1;
		return TryCompleteIteration(chunkCoordinate, watershedGeneration, iterationIndex);
	}

	public TryCompleteStageResult TryCompleteIteration(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, int iterationIndex)
	{
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
			smallMainStreamPathingGeneration.watershedGeneration = watershedGeneration;
			smallMainStreamPathingGeneration.IterateStreamStartingOnThisChunk(chunkCoordinate.X, chunkCoordinate.Z, iterationIndex, (SmallWatershedChunk)watershedChunk);
			return TryCompleteStageResult.Completed;
		}
	}
}
