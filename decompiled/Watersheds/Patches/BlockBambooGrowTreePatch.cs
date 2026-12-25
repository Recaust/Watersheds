using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BlockBamboo), "GrowTree")]
public class BlockBambooGrowTreePatch
{
	public static bool Prefix(BlockBamboo __instance, IBlockAccessor blockAccessor, BlockPos pos, TreeGenParams treegenParams, IRandom random)
	{
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(pos.X, pos.Z);
	}
}
