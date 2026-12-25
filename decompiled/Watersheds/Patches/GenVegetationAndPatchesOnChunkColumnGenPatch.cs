using System;
using HarmonyLib;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenVegetationAndPatches), "OnChunkColumnGen")]
public class GenVegetationAndPatchesOnChunkColumnGenPatch
{
	public static bool Prefix(GenVegetationAndPatches __instance, IChunkColumnGenerateRequest request)
	{
		if (WatershedsConfigAccess.InstanceOrNull == null)
		{
			return true;
		}
		if (WatershedsConfigAccess.STREAMBANK_FOREST_BOOST_ENABLED)
		{
			BoostForestDensityAlongStreamBanks(request);
		}
		return true;
	}

	private static void BoostForestDensityAlongStreamBanks(IChunkColumnGenerateRequest request)
	{
		IntDataMap2D intDataMap2D = request.Chunks[0].MapChunk?.MapRegion?.ForestMap;
		if (intDataMap2D != null && WatershedsMod.Instance?.api is ICoreServerAPI coreServerAPI)
		{
			float num = ForestBoostAtWorldPosition(request.ChunkX * 32, request.ChunkZ * 32);
			float num2 = ForestBoostAtWorldPosition((request.ChunkX + 1) * 32, request.ChunkZ * 32);
			float num3 = ForestBoostAtWorldPosition(request.ChunkX * 32, (request.ChunkZ + 1) * 32);
			float num4 = ForestBoostAtWorldPosition((request.ChunkX + 1) * 32, (request.ChunkZ + 1) * 32);
			if (!(num <= 0f) || !(num2 <= 0f) || !(num3 <= 0f) || !(num4 <= 0f))
			{
				int num5 = coreServerAPI.WorldManager.RegionSize / 32;
				int num6 = request.ChunkX % num5;
				int num7 = request.ChunkZ % num5;
				float num8 = (float)intDataMap2D.InnerSize / (float)num5;
				int pixelX = (int)((float)num6 * num8);
				int pixelZ = (int)((float)num7 * num8);
				int pixelX2 = (int)((float)num6 * num8 + num8);
				int pixelZ2 = (int)((float)num7 * num8 + num8);
				AddForestMapBoost(intDataMap2D, pixelX, pixelZ, num);
				AddForestMapBoost(intDataMap2D, pixelX2, pixelZ, num2);
				AddForestMapBoost(intDataMap2D, pixelX, pixelZ2, num3);
				AddForestMapBoost(intDataMap2D, pixelX2, pixelZ2, num4);
			}
		}
	}

	private static float ForestBoostAtWorldPosition(int worldX, int worldZ)
	{
		return StreamInfluenceSampling.StrongestBankAlphaAt(worldX, worldZ) * WatershedsConfigAccess.STREAMBANK_FOREST_BOOST_MULTIPLIER;
	}

	private static void AddForestMapBoost(IntDataMap2D forestMap, int pixelX, int pixelZ, float boost)
	{
		int num = pixelZ * forestMap.Size + pixelX;
		forestMap.Data[num] = (int)Math.Clamp((float)forestMap.Data[num] + boost * 255f, 0f, 255f);
	}
}
