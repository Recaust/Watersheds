using System;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretySaveHeightValueThreadSafety
{
	private static Type _landformHeightNoiseType;

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyLoaded)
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
		return methodInfo.GetParameters().Length == 1;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "SaveValueToHeightmap");
	}

	private static bool Prefix(double height)
	{
		TerraPretyThreadSafeState.SaveNextHeightmapValue(height);
		return false;
	}
}
