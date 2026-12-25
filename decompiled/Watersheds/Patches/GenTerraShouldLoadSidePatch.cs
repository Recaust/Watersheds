using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenTerra), "ShouldLoad")]
public class GenTerraShouldLoadSidePatch
{
	public static bool Prefix(GenTerra __instance, EnumAppSide side)
	{
		return __instance.GetType() == typeof(WatershedsGenTerra);
	}
}
