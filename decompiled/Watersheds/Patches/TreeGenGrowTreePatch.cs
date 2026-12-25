using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(TreeGen), "GrowTree")]
public class TreeGenGrowTreePatch
{
	public static bool Prefix(TreeGen __instance, IBlockAccessor ba, BlockPos pos, TreeGenParams treeGenParams, IRandom random)
	{
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(pos.X, pos.Z);
	}
}
