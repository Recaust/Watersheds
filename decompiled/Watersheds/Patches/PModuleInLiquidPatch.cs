using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(PModuleInLiquid), "DoApply")]
public static class PModuleInLiquidPatch
{
	public static void Postfix(float dt, Entity entity, EntityPos pos, EntityControls controls)
	{
		try
		{
			if (!(entity is EntityFish) && StreamWaterCache.TryGet(entity.World.BlockAccessor, (int)pos.X, (int)pos.InternalY, (int)pos.Z, out var push, out var _) && push != null)
			{
				pos.Motion.Add(push);
			}
		}
		catch
		{
		}
	}
}
