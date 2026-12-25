using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Large;

public class LargeFinalPreparationStage : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
		{
			LargeWatershedChunk largeWatershedChunk = (LargeWatershedChunk)watershedChunk;
			ConcurrentHashSet<LargeChunkMapCoordinate> value = largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value;
			foreach (LargeChunkMapCoordinate item in value)
			{
				LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: item.X, Z: item.Z));
				if (large != null)
				{
					PreGenerateStreamMap(large, item, watershedGeneration);
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	private static void PreGenerateStreamMap(LargeWatershedChunk drainChunk, LargeChunkMapCoordinate streamDrainCoordinate, WatershedGeneration watershedGeneration)
	{
		StreamSystem<LargeChunkMapCoordinate> streamSystem = drainChunk.LargeMainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null || streamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
		{
			return;
		}
		LargeStreamMap largeStreamMap = watershedGeneration.chunkStorage.TryGetCachedLargeStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z));
		if (largeStreamMap != null)
		{
			return;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<LargeChunkMapCoordinate> mainStreamMap = new MainStreamMap<LargeChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		LargeStreamMap streamMap = new LargeStreamMap(streamSystem.DrainCoordinate, mainStreamMap, streamSystem.MainStreamChunkCoordinatesContainer?.Count);
		watershedGeneration.chunkStorage.SetCachedLargeStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z), streamMap);
		StreamMapDatabase db = watershedGeneration.chunkStorage.StreamMapDatabase;
		if (db != null)
		{
			(int X, int Z) coord = (X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z);
			StreamMapPregenPersistence.WriteToDiskInBackground(coord, "large", () => StreamMapDiskConverter.SerializeLarge(streamMap), (byte[] bytes) =>
			{
				db.StoreLarge(coord, bytes);
			});
		}
	}
}
