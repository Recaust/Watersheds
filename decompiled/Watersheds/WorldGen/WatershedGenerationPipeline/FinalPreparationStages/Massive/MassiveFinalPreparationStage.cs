using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Massive;

public class MassiveFinalPreparationStage : WatershedGenStage<MassiveChunkMapCoordinate, MassiveWatershedChunk>
{
	public override TryCompleteStageResult TryCompleteStage(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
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
			MassiveWatershedChunk massiveWatershedChunk = (MassiveWatershedChunk)watershedChunk;
			ConcurrentHashSet<MassiveChunkMapCoordinate> value = massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value;
			if (value == null)
			{
				return TryCompleteStageResult.Completed;
			}
			foreach (MassiveChunkMapCoordinate item in value)
			{
				MassiveWatershedChunk massive = watershedGeneration.chunkStorage.GetMassive((X: item.X, Z: item.Z));
				if (massive != null)
				{
					PreGenerateStreamMap(massive, item, watershedGeneration);
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	private static void PreGenerateStreamMap(MassiveWatershedChunk drainChunk, MassiveChunkMapCoordinate streamDrainCoordinate, WatershedGeneration watershedGeneration)
	{
		StreamSystem<MassiveChunkMapCoordinate> streamSystem = drainChunk.MassiveMainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null || streamSystem.Validation.Status != StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid || (streamSystem.MainStreamChunkCoordinatesContainer?.Count ?? 0) < 2)
		{
			return;
		}
		MassiveStreamMap massiveStreamMap = watershedGeneration.chunkStorage.TryGetCachedMassiveStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z));
		if (massiveStreamMap != null)
		{
			return;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = new MainStreamMap<MassiveChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		MassiveStreamMap streamMap = MassiveStreamMap.FromStreamSystem(streamSystem, mainStreamMap);
		watershedGeneration.chunkStorage.SetCachedMassiveStreamMap((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z), streamMap);
		StreamMapDatabase db = watershedGeneration.chunkStorage.StreamMapDatabase;
		if (db != null)
		{
			(int X, int Z) coord = (X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z);
			StreamMapPregenPersistence.WriteToDiskInBackground(coord, "massive", () => StreamMapDiskConverter.SerializeMassive(streamMap), (byte[] bytes) =>
			{
				db.StoreMassive(coord, bytes);
			});
		}
	}
}
