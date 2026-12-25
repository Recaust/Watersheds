using HarmonyLib;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenMaps), "ForceClimateAt")]
public class ForceClimateAtPatch
{
	public static bool Prefix(GenMaps __instance, ForceClimate climate)
	{
		if (WatershedsMod.Instance?.watershedsGenMaps == null)
		{
			return true;
		}
		WatershedsMod.Instance.watershedsGenMaps.ForceClimateAt(climate);
		return false;
	}
}
