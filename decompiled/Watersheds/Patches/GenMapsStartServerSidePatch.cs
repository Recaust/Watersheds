using HarmonyLib;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenMaps), "StartServerSide")]
public class GenMapsStartServerSidePatch
{
	public static bool Prefix(GenMaps __instance, ICoreServerAPI api)
	{
		return __instance.GetType() == typeof(WatershedsGenMaps);
	}
}
