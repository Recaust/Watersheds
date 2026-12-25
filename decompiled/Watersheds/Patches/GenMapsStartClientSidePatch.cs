using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenMaps), "StartClientSide")]
public class GenMapsStartClientSidePatch
{
	public static bool Prefix(GenMaps __instance, ICoreClientAPI api)
	{
		return __instance.GetType() == typeof(WatershedsGenMaps);
	}
}
