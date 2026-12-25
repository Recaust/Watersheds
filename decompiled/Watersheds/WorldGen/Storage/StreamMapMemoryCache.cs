using System;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Storage;

public class StreamMapMemoryCache(IOptions<MemoryCacheOptions> optionsAccessor, WatershedChunkStorage chunkStorage, long perMapBytes, int floorEntries) : StreamMapMemoryCacheBase<SmallStreamMap>(optionsAccessor, perMapBytes, floorEntries)
{
	protected override string ScaleName => "small-scale";

	protected override ChunkScale Scale => ChunkScale.Small;

	protected override void OnCapacityEviction()
	{
	}

	protected override SmallStreamMap LoadFromDisk((int X, int Z) chunkCoordinate)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null)
		{
			return null;
		}
		try
		{
			byte[] array = streamMapDatabase.RetrieveSmall(chunkCoordinate);
			if (array == null)
			{
				return null;
			}
			return StreamMapDiskConverter.DeserializeSmall(array);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to get the small stream map at ({0}, {1}) from the stream map db. Regenerating it instead. {2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
			return null;
		}
	}

	protected override SmallStreamMap BuildFreshStreamMap((int X, int Z) chunkCoordinate)
	{
		SmallWatershedChunk small = chunkStorage.GetSmall(chunkCoordinate);
		if (small == null)
		{
			return null;
		}
		StreamSystem<SmallChunkMapCoordinate> streamSystem = small.MainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null)
		{
			return null;
		}
		if (streamSystem.Validation.Status != StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid || (streamSystem.MainStreamChunkCoordinatesContainer?.Count ?? 0) < 2)
		{
			return null;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<SmallChunkMapCoordinate> mainStreamMap = new MainStreamMap<SmallChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		SmallStreamMap smallStreamMap = new SmallStreamMap(streamSystem.DrainCoordinate, mainStreamMap, streamSystem.MainStreamChunkCoordinatesContainer?.Count);
		TryPersistToDisk(chunkCoordinate, smallStreamMap);
		return smallStreamMap;
	}

	private void TryPersistToDisk((int X, int Z) chunkCoordinate, SmallStreamMap streamMap)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null || streamMap == null)
		{
			return;
		}
		try
		{
			byte[] data = StreamMapDiskConverter.SerializeSmall(streamMap);
			streamMapDatabase.StoreSmall(chunkCoordinate, data);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to write the small stream map at ({0}, {1}) to the stream map db. It'l be regenerated instead of read from the DB if its needed when not in memory. {2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
		}
	}
}
