using System;
using HarmonyLib;
using Vintagestory.ServerMods;
using Watersheds.Config;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenBlockLayers), "LoadBlockLayers")]
public class GenBlockLayersLoadBlockLayersPatch
{
	[ThreadStatic]
	public static float CurrentCoastalLowlandValue;

	public static void Prefix(ref bool isOcean)
	{
		if (WatershedsConfigAccess.InstanceOrNull != null && !WatershedsMod.IsTerraPretyRiversGen && !isOcean && WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			float num = CurrentCoastalLowlandValue / 255f;
			if (num >= WatershedsConfigAccess.COASTAL_EROSION_SLOPE_SAND_THRESHOLD)
			{
				isOcean = true;
			}
		}
	}
}
