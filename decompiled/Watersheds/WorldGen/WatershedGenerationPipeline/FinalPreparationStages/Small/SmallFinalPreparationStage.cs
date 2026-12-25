using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Small;

public class SmallFinalPreparationStage : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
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
			ConcurrentHashSet<SmallChunkMapCoordinate> value = watershedChunk.StreamsInfluencingThisChunk.Value;
			foreach (SmallChunkMapCoordinate item in value)
			{
				SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: item.X, Z: item.Z));
				if (small != null)
				{
					PreGenerateStreamMap(small, item, watershedGeneration);
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	private static void PreGenerateStreamMap(SmallWatershedChunk drainChunk, SmallChunkMapCoordinate streamDrainCoordinate, WatershedGeneration watershedGeneration)
	{
		StreamSystem<SmallChunkMapCoordinate> streamSystem = drainChunk.MainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null || streamSystem.Validation.Status != StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
		{
			return;
		}
		SmallStreamMap smallStreamMap = watershedGeneration.chunkStorage.TryGetCachedStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z));
		if (smallStreamMap != null)
		{
			return;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<SmallChunkMapCoordinate> mainStreamMap = new MainStreamMap<SmallChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		SmallStreamMap streamMap = new SmallStreamMap(streamSystem.DrainCoordinate, mainStreamMap, streamSystem.MainStreamChunkCoordinatesContainer?.Count);
		watershedGeneration.chunkStorage.SetCachedStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z), streamMap);
		StreamMapDatabase db = watershedGeneration.chunkStorage.StreamMapDatabase;
		if (db != null)
		{
			(int X, int Z) coord = (X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z);
			StreamMapPregenPersistence.WriteToDiskInBackground(coord, "small", () => StreamMapDiskConverter.SerializeSmall(streamMap), (byte[] bytes) =>
			{
				db.StoreSmall(coord, bytes);
			});
		}
	}
}
