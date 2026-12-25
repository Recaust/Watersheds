using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.ServerMods.NoObf;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BlockPatch), "Generate")]
public class BlockPatchGeneratePatch
{
	public static bool Prefix(BlockPatch __instance, IBlockAccessor blockAccessor, IRandom rnd, int posX, int posY, int posZ, int firstBlockId)
	{
		return !StreamInfluenceSampling.IsInsideAnyStreamBed(posX, posZ);
	}
}
