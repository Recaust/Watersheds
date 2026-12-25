using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenMaps), "ForceLandformAt")]
public class ForceLandformAtPatch
{
	public static bool Prefix(GenMaps __instance, Vintagestory.ServerMods.ForceLandform landform)
	{
		WatershedsGenMaps watershedsGenMaps = WatershedsMod.Instance?.watershedsGenMaps;
		if (watershedsGenMaps == null)
		{
			return true;
		}
		Watersheds.WorldGen.GenMapsReplacement.ForceLandform forceLandform = new Watersheds.WorldGen.GenMapsReplacement.ForceLandform
		{
			LandformCode = landform.LandformCode,
			Radius = landform.Radius,
			CenterPos = landform.CenterPos
		};
		FieldInfo fieldInfo = AccessTools.Field(typeof(Vintagestory.ServerMods.ForceLandform), "landFormIndex");
		forceLandform.landFormIndex = (int)fieldInfo.GetValue(landform);
		watershedsGenMaps.ForceLandformAt(forceLandform);
		watershedsGenMaps.addForcedLandformMethod?.Invoke(watershedsGenMaps.landformsGen, new object[1] { landform });
		return false;
	}
}
