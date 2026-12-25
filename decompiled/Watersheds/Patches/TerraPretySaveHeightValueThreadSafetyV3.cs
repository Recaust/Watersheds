using System;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretySaveHeightValueThreadSafetyV3
{
	private static Type _landformHeightNoiseType;

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyRiversGen)
		{
			return false;
		}
		_landformHeightNoiseType = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise");
		if (_landformHeightNoiseType == null)
		{
			return false;
		}
		MethodInfo methodInfo = AccessTools.Method(_landformHeightNoiseType, "SaveValueToHeightmap");
		if ((object)methodInfo == null)
		{
			return false;
		}
		return methodInfo.GetParameters().Length == 3;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "SaveValueToHeightmap");
	}

	private static bool Prefix(double height, double mountainRangeOpacity, int upliftAmount)
	{
		TerraPretyThreadSafeState.SaveNextHeightmapValue(height, mountainRangeOpacity, upliftAmount);
		return false;
	}
}
