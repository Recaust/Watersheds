using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenCreatures), "CanSpawnAtPosition")]
public static class PreventNonFishStreamSpawnWorldgenPatch
{
	public static void Postfix(ref bool __result, IBlockAccessor blockAccessor, EntityProperties type, BlockPos pos)
	{
		if (__result && StreamWaterSpawnHelper.ShouldPreventStreamSpawn(type) && StreamWaterSpawnHelper.IsStreamWaterBlock(blockAccessor, pos))
		{
			__result = false;
		}
	}
}
