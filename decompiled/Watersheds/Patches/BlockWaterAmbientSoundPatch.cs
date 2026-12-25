using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BlockWater), "GetAmbientSoundStrength")]
public static class BlockWaterAmbientSoundPatch
{
	public static bool Prefix(ref float __result, IWorldAccessor world, BlockPos pos)
	{
		try
		{
			if (!StreamWaterCache.TryGet(world.BlockAccessor, pos.X, pos.Y, pos.Z, out var _, out var _))
			{
				return true;
			}
			if (pos.Y <= world.SeaLevel)
			{
				return true;
			}
			bool flag = world.BlockAccessor.GetBlockId(new BlockPos(pos.X, pos.Y + 1, pos.Z, pos.dimension)) == 0;
			__result = (flag ? 1f : 0f);
			return false;
		}
		catch
		{
			return true;
		}
	}
}
