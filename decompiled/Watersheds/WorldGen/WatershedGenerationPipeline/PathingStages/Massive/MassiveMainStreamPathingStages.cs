using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Massive;

public class MassiveMainStreamPathingStages : WatershedGenStage<MassiveChunkMapCoordinate, MassiveWatershedChunk>
{
	private readonly MassiveMainStreamPathingGeneration massiveMainStreamPathingGeneration = new MassiveMainStreamPathingGeneration();

	public override TryCompleteStageResult TryCompleteStage(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		int iterationIndex = WatershedsConfigAccess.MAIN_STREAM_PATH_ITERATION_DISTANCE - 1;
		return TryCompleteIteration(chunkCoordinate, watershedGeneration, iterationIndex);
	}

	public TryCompleteStageResult TryCompleteIteration(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, int iterationIndex)
	{
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
			massiveMainStreamPathingGeneration.watershedGeneration = watershedGeneration;
			massiveMainStreamPathingGeneration.IterateStreamStartingOnThisChunk(chunkCoordinate.X, chunkCoordinate.Z, iterationIndex, (MassiveWatershedChunk)watershedChunk);
			return TryCompleteStageResult.Completed;
		}
	}
}
