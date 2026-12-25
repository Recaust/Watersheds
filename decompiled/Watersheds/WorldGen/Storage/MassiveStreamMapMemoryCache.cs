using System;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Storage;

public class MassiveStreamMapMemoryCache(IOptions<MemoryCacheOptions> optionsAccessor, WatershedChunkStorage chunkStorage, long perMapBytes, int floorEntries) : StreamMapMemoryCacheBase<MassiveStreamMap>(optionsAccessor, perMapBytes, floorEntries)
{
	protected override string ScaleName => "massive-scale";

	protected override ChunkScale Scale => ChunkScale.Massive;

	protected override MassiveStreamMap LoadFromDisk((int X, int Z) chunkCoordinate)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null)
		{
			return null;
		}
		try
		{
			byte[] array = streamMapDatabase.RetrieveMassive(chunkCoordinate);
			if (array == null)
			{
				return null;
			}
			return StreamMapDiskConverter.DeserializeMassive(array);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to get the massive stream map at ({0}, {1}) from the stream map db. Regenerating it instead. {2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
			return null;
		}
	}

	protected override MassiveStreamMap BuildFreshStreamMap((int X, int Z) chunkCoordinate)
	{
		MassiveWatershedChunk massive = chunkStorage.GetMassive(chunkCoordinate);
		if (massive == null)
		{
			return null;
		}
		StreamSystem<MassiveChunkMapCoordinate> streamSystem = massive.MassiveMainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null)
		{
			return null;
		}
		if (streamSystem.Validation.Status != StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid || (streamSystem.MainStreamChunkCoordinatesContainer?.Count ?? 0) < 2)
		{
			return null;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = new MainStreamMap<MassiveChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		MassiveStreamMap massiveStreamMap = MassiveStreamMap.FromStreamSystem(streamSystem, mainStreamMap);
		TryPersistToDisk(chunkCoordinate, massiveStreamMap);
		return massiveStreamMap;
	}

	private void TryPersistToDisk((int X, int Z) chunkCoordinate, MassiveStreamMap streamMap)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null || streamMap == null)
		{
			return;
		}
		try
		{
			byte[] data = StreamMapDiskConverter.SerializeMassive(streamMap);
			streamMapDatabase.StoreMassive(chunkCoordinate, data);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to write the massive stream map at ({0}, {1}) to the stream map db. It'l be regenerated instead of read from the DB if its needed when not in memory. {2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
		}
	}
}
