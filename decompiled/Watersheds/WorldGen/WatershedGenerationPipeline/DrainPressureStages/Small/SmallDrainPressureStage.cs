using System;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Small;

public class SmallDrainPressureStage : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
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
