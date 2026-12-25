using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BlockWaterfall), "GetAmbientSoundStrength")]
public static class BlockWaterfallAmbientSoundPatch
{
	public static bool Prefix(ref float __result, IWorldAccessor world, BlockPos pos)
	{
		try
		{
			if (!StreamWaterCache.TryGet(world.BlockAccessor, pos.X, pos.Y, pos.Z, out var _, out var _))
			{
				return true;
			}
			for (int i = 0; i < BlockFacing.HORIZONTALS.Length; i++)
			{
				BlockFacing blockFacing = BlockFacing.HORIZONTALS[i];
				Block block = world.BlockAccessor.GetBlock(new BlockPos(pos.X + blockFacing.Normali.X, pos.Y + blockFacing.Normali.Y, pos.Z + blockFacing.Normali.Z), pos.dimension);
				if (block.Id == 0 || block.Replaceable >= 6000)
				{
					__result = 1f;
					return false;
				}
			}
			__result = 0f;
			return false;
		}
		catch
		{
			return true;
		}
	}
}
