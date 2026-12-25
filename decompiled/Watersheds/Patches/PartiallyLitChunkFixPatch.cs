using System;
using System.Collections.Concurrent;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Watersheds.Patches;

public static class PartiallyLitChunkFixPatch
{
	private static ICoreServerAPI sapi;

	private static readonly ConcurrentDictionary<(int chunkX, int chunkZ), byte> pendingChunks = new ConcurrentDictionary<(int, int), byte>();

	private static long tickListenerId;

	private static bool processing;

	private const int MaxChunksPerTick = 8;

	public static void Initialize(ICoreServerAPI api)
	{
		sapi = api;
		tickListenerId = api.Event.RegisterGameTickListener(OnServerTick, 500);
		api.Event.ChunkColumnLoaded += OnChunkColumnLoaded;
	}

	private static void OnChunkColumnLoaded(Vec2i chunkCoordinate, IWorldChunk[] chunks)
	{
		if (sapi != null && chunks != null && chunks.Length != 0)
		{
			IWorldChunk worldChunk = chunks[^1];
			if (worldChunk != null && HasBrokenLighting(worldChunk))
			{
				pendingChunks.TryAdd((chunkCoordinate.X, chunkCoordinate.Y), 0);
			}
		}
	}

	private static bool HasBrokenLighting(IWorldChunk topChunk)
	{
		topChunk.Unpack();
		IChunkLight lighting = topChunk.Lighting;
		if (lighting == null || lighting.IsNull)
		{
			return true;
		}
		return IsTopLayerSunlightAllZero(lighting);
	}

	private static bool IsTopLayerSunlightAllZero(IChunkLight lighting)
	{
		int chunkSize = sapi.WorldManager.ChunkSize;
		int num = chunkSize - 1;
		for (int i = 0; i < chunkSize; i += 8)
		{
			for (int j = 0; j < chunkSize; j += 8)
			{
				int index3d = (num * chunkSize + j) * chunkSize + i;
				if (lighting.GetSunlight(index3d) != 0)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static void OnServerTick(float dt)
	{
		if (sapi == null || pendingChunks.IsEmpty || processing)
		{
			return;
		}
		processing = true;
		try
		{
			int chunkSize = sapi.WorldManager.ChunkSize;
			int mapSizeY = sapi.WorldManager.MapSizeY;
			int num = 0;
			foreach (var key in pendingChunks.Keys)
			{
				if (num >= 8)
				{
					break;
				}
				if (pendingChunks.TryRemove(key, out var _))
				{
					num++;
					BlockPos minPos = new BlockPos(key.chunkX * chunkSize, 0, key.chunkZ * chunkSize);
					BlockPos maxPos = new BlockPos((key.chunkX + 1) * chunkSize - 1, mapSizeY - 1, (key.chunkZ + 1) * chunkSize - 1);
					try
					{
						sapi.WorldManager.FullRelight(minPos, maxPos);
					}
					catch (Exception ex)
					{
						sapi.Logger.Warning("Watersheds: FullRelight failed for chunk ({0},{1}): {2}", key.chunkX, key.chunkZ, ex.Message);
					}
				}
			}
		}
		finally
		{
			processing = false;
		}
	}

	public static void Dispose()
	{
		if (sapi != null)
		{
			if (tickListenerId != 0L)
			{
				sapi.Event.UnregisterGameTickListener(tickListenerId);
				tickListenerId = 0L;
			}
			sapi.Event.ChunkColumnLoaded -= OnChunkColumnLoaded;
		}
		pendingChunks.Clear();
		processing = false;
		sapi = null;
	}
}
