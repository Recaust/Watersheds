using System;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretySaveHeightValueThreadSafetyV2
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
		return methodInfo.GetParameters().Length == 2;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "SaveValueToHeightmap");
	}

	private static bool Prefix(double height, double mountainRangeOpacity)
	{
		TerraPretyThreadSafeState.SaveNextHeightmapValue(height, mountainRangeOpacity);
		return false;
	}
}
