using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(Block), "TryPlaceBlockForWorldGen")]
public class BlockTryPlaceBlockForWorldGenPatch
{
	public static bool Prefix(Block __instance, IBlockAccessor blockAccessor, BlockPos pos, BlockFacing onBlockFace, IRandom worldgenRandom, BlockPatchAttributes attributes)
	{
		if (__instance.BlockMaterial != EnumBlockMaterial.Plant)
		{
			return true;
		}
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(pos.X, pos.Z);
	}
}
