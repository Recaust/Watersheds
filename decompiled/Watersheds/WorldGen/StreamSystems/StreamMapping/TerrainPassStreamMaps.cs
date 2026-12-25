using System;
using System.Collections.Generic;
using Watersheds.WorldGen.Storage;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public static class TerrainPassStreamMaps
{
	[ThreadStatic]
	private static bool ts_hasMaps;

	[ThreadStatic]
	private static int ts_chunkX;

	[ThreadStatic]
	private static int ts_chunkZ;

	[ThreadStatic]
	private static Dictionary<(int X, int Z), SmallStreamMap> ts_small;

	[ThreadStatic]
	private static Dictionary<(int X, int Z), LargeStreamMap> ts_large;

	[ThreadStatic]
	private static Dictionary<(int X, int Z), MassiveStreamMap> ts_massive;

	public static void Publish(int chunkX, int chunkZ, Dictionary<(int X, int Z), SmallStreamMap> smallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> largeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> massiveStreamMaps)
	{
		Clear();
		ts_chunkX = chunkX;
		ts_chunkZ = chunkZ;
		ts_small = smallStreamMaps;
		ts_large = largeStreamMaps;
		ts_massive = massiveStreamMaps;
		ts_hasMaps = true;
		Storage()?.HoldTerrainPassStreamMaps(smallStreamMaps, largeStreamMaps, massiveStreamMaps);
	}

	public static void Clear()
	{
		if (ts_hasMaps || ts_small != null || ts_large != null || ts_massive != null)
		{
			Storage()?.ReleaseTerrainPassStreamMaps(ts_small, ts_large, ts_massive);
			ts_hasMaps = false;
			ts_small = null;
			ts_large = null;
			ts_massive = null;
		}
	}

	private static WatershedChunkStorage Storage()
	{
		return WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
	}

	public static bool TryGetForChunk(int chunkX, int chunkZ, out Dictionary<(int X, int Z), SmallStreamMap> smallStreamMaps, out Dictionary<(int X, int Z), LargeStreamMap> largeStreamMaps, out Dictionary<(int X, int Z), MassiveStreamMap> massiveStreamMaps)
	{
		if (ts_hasMaps && ts_chunkX == chunkX && ts_chunkZ == chunkZ)
		{
			smallStreamMaps = ts_small;
			largeStreamMaps = ts_large;
			massiveStreamMaps = ts_massive;
			return true;
		}
		smallStreamMaps = null;
		largeStreamMaps = null;
		massiveStreamMaps = null;
		return false;
	}
}
