using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Watersheds.Config;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(Block), "CanCreatureSpawnOn")]
public static class BlockCanCreatureSpawnOnPatch
{
	public static void Postfix(Block __instance, IBlockAccessor blockAccessor, BlockPos pos, EntityProperties type, BaseSpawnConditions sc, ref bool __result)
	{
		if (!__result && IsFishEntity(type) && WatershedsConfigAccess.InstanceOrNull != null && WatershedsConfigAccess.STREAM_FISH_SPAWN_ENABLED && !(WatershedsConfigAccess.STREAM_FISH_RUNTIME_SPAWN_MULTIPLIER <= 0f) && StreamWaterSpawnHelper.IsStreamWaterBlock(blockAccessor, pos))
		{
			__result = true;
		}
	}

	private static bool IsFishEntity(EntityProperties type)
	{
		return type.Code.Path.StartsWith("fish-freshwater-");
	}
}
