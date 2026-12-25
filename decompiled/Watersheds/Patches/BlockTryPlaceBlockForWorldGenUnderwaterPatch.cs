using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(Block), "TryPlaceBlockForWorldGenUnderwater")]
public class BlockTryPlaceBlockForWorldGenUnderwaterPatch
{
	public static bool Prefix(Block __instance, IBlockAccessor blockAccessor, BlockPos pos, BlockFacing onBlockFace, IRandom worldgenRandom, int minWaterDepth, int maxWaterDepth, BlockPatchAttributes attributes)
	{
		if (__instance.BlockMaterial != EnumBlockMaterial.Plant)
		{
			return true;
		}
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(pos.X, pos.Z);
	}
}
