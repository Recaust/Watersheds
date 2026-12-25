using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BlockFernTree), "GrowTree")]
public class BlockFernTreeGrowTreePatch
{
	public static bool Prefix(BlockFernTree __instance, IBlockAccessor blockAccessor, BlockPos pos, TreeGenParams treeGenParams, IRandom rand)
	{
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(pos.X, pos.Z);
	}
}
