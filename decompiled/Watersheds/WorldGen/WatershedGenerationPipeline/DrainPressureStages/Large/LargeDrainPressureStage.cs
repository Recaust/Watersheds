using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Large;

public class LargeDrainPressureStage : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		WatershedChunk watershedChunk;
		return LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk) switch
		{
			FindOrGenerateChunkResult.Failure => throw new Exception("Failed to retrieve chunk"), 
			FindOrGenerateChunkResult.OutOfBounds => TryCompleteStageResult.OutOfBounds, 
			_ => DrainPressure.Execute(watershedChunk, chunkCoordinate, watershedGeneration, null), 
		};
	}
}
