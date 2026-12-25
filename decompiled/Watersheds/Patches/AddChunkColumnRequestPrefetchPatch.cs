using System;
using HarmonyLib;
using Vintagestory.API.Server;
using Vintagestory.Server;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(ChunkServerThread), "addChunkColumnRequest", new Type[] { typeof(ChunkColumnLoadRequest) })]
public static class AddChunkColumnRequestPrefetchPatch
{
	public static void Postfix(ChunkColumnLoadRequest chunkRequest, bool __result)
	{
		if (__result && chunkRequest != null && chunkRequest.GenerateUntilPass == EnumWorldGenPass.Done)
		{
			WatershedsMod.Instance?.watershedGeneration?.TryQueuePrefetch(chunkRequest.ChunkX, chunkRequest.ChunkZ);
		}
	}
}
