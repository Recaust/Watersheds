using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyGetLandformIndexAtThreadSafety
{
	private static Type _landformHeightNoiseType;

	private static FieldInfo _scaleField;

	private static FieldInfo _landformsField;

	private static FieldInfo _mapGenSeedField;

	private static MethodInfo _getParentMethod;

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
		MethodInfo methodInfo = AccessTools.Method(_landformHeightNoiseType, "GetLandformIndexAt");
		if ((object)methodInfo == null || methodInfo.GetParameters().Length != 4)
		{
			return false;
		}
		_scaleField = AccessTools.Field(_landformHeightNoiseType, "scale");
		_landformsField = AccessTools.Field(_landformHeightNoiseType, "landforms");
		_mapGenSeedField = AccessTools.Field(_landformHeightNoiseType, "mapGenSeed");
		_getParentMethod = AccessTools.Method(_landformHeightNoiseType, "GetParentLandformIndexAt");
		if (_scaleField != null && _landformsField != null && _mapGenSeedField != null && _getParentMethod != null)
		{
			return _getParentMethod.GetParameters().Length == 6;
		}
		return false;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "GetLandformIndexAt");
	}

	private static bool Prefix(NoiseBase __instance, int unscaledXpos, int unscaledZpos, int temp, int rain, ref int __result)
	{
		float num = (float)_scaleField.GetValue(__instance);
		int num2 = (int)((float)unscaledXpos / num);
		int num3 = (int)((float)unscaledZpos / num);
		int parentLandformIndex = (int)_getParentMethod.Invoke(__instance, new object[6] { num2, num3, unscaledXpos, unscaledZpos, temp, rain });
		LandformsWorldProperty landforms = (LandformsWorldProperty)_landformsField.GetValue(null);
		object obj = TerraPretyThreadSafeState.ThreadLocalNoiseLandforms ?? __instance;
		long mapGenSeed = (long)_mapGenSeedField.GetValue(obj);
		__result = LandformWeightedSelection.PickMutationOrParentIndex(landforms, parentLandformIndex, unscaledXpos, unscaledZpos, temp, rain, mapGenSeed);
		return false;
	}
}
