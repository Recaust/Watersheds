using System;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyPrepareHeightmapThreadSafety
{
	private static Type _landformHeightNoiseType;

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyLoaded)
		{
			return false;
		}
		_landformHeightNoiseType = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise");
		return _landformHeightNoiseType != null;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "PrepareForNewHeightmap");
	}

	private static bool Prefix(int xCoord, int zCoord, int sizeX, int sizeZ)
	{
		TerraPretyThreadSafeState.HeightMapValues = new int[sizeX * sizeZ];
		if (WatershedsMod.IsTerraPretyRiversGen)
		{
			TerraPretyThreadSafeState.MountainRangeMapValues = new int[sizeX * sizeZ];
		}
		if (TerraPretyUpliftBridge.Active)
		{
			TerraPretyThreadSafeState.UpliftMapValues = new int[sizeX * sizeZ];
		}
		TerraPretyThreadSafeState.XPos = 0;
		TerraPretyThreadSafeState.ZPos = 0;
		TerraPretyThreadSafeState.XSize = sizeX;
		TerraPretyThreadSafeState.ZSize = sizeZ;
		return false;
	}
}
