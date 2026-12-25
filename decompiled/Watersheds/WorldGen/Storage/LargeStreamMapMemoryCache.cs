using System;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Storage;

public class LargeStreamMapMemoryCache(IOptions<MemoryCacheOptions> optionsAccessor, WatershedChunkStorage chunkStorage, long perMapBytes, int floorEntries) : StreamMapMemoryCacheBase<LargeStreamMap>(optionsAccessor, perMapBytes, floorEntries)
{
	protected override string ScaleName => "large-scale";

	protected override ChunkScale Scale => ChunkScale.Large;

	protected override LargeStreamMap LoadFromDisk((int X, int Z) chunkCoordinate)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null)
		{
			return null;
		}
		try
		{
			byte[] array = streamMapDatabase.RetrieveLarge(chunkCoordinate);
			if (array == null)
			{
				return null;
			}
			return StreamMapDiskConverter.DeserializeLarge(array);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to get the large stream map at ({0}, {1}) from the stream map db. Regenerating it instead. {2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
			return null;
		}
	}

	protected override LargeStreamMap BuildFreshStreamMap((int X, int Z) chunkCoordinate)
	{
		LargeWatershedChunk large = chunkStorage.GetLarge(chunkCoordinate);
		if (large == null)
		{
			return null;
		}
		StreamSystem<LargeChunkMapCoordinate> streamSystem = large.LargeMainStreamPathingData?.DrainChunkStream;
		if (streamSystem == null)
		{
			return null;
		}
		if (streamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid || (streamSystem.MainStreamChunkCoordinatesContainer?.Count ?? 0) < 2)
		{
			return null;
		}
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		StreamProfilingData profilingData = null;
		MainStreamMap<LargeChunkMapCoordinate> mainStreamMap = new MainStreamMap<LargeChunkMapCoordinate>(streamSystem.DrainCoordinate, streamSystem.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), profilingData, sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		LargeStreamMap largeStreamMap = LargeStreamMap.FromStreamSystem(streamSystem, mainStreamMap);
		TryPersistToDisk(chunkCoordinate, largeStreamMap);
		return largeStreamMap;
	}

	private void TryPersistToDisk((int X, int Z) chunkCoordinate, LargeStreamMap streamMap)
	{
		StreamMapDatabase streamMapDatabase = chunkStorage.StreamMapDatabase;
		if (streamMapDatabase == null || streamMap == null)
		{
			return;
		}
		try
		{
			byte[] data = StreamMapDiskConverter.SerializeLarge(streamMap);
			streamMapDatabase.StoreLarge(chunkCoordinate, data);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to write the large stream map at ({0}, {1}) to the stream map db. It'l be regenerated instead of read from the DB if its needed when not in memory.{2}", chunkCoordinate.X, chunkCoordinate.Z, ex.Message);
			}
			catch
			{
			}
		}
	}
}
