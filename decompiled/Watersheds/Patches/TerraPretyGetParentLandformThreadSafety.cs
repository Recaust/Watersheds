using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyGetParentLandformThreadSafety
{
	private static Type _landformHeightNoiseType;

	private static FieldInfo _landformsField;

	private static FieldInfo _heightNoiseField;

	private static FieldInfo _fallbackParentLandformIdField;

	private static FieldInfo _mapGenSeedField;

	private static Func<object, int, int, double> _heightFunc;

	private static TerraPretyLandformHeightWindows _heightWindows;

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
		MethodInfo methodInfo = AccessTools.Method(_landformHeightNoiseType, "GetParentLandformIndexAt");
		if ((object)methodInfo == null || methodInfo.GetParameters().Length != 6)
		{
			return false;
		}
		_landformsField = AccessTools.Field(_landformHeightNoiseType, "landforms");
		_heightNoiseField = AccessTools.Field(_landformHeightNoiseType, "heightNoise");
		_fallbackParentLandformIdField = AccessTools.Field(_landformHeightNoiseType, "fallbackParentLandformID");
		_mapGenSeedField = AccessTools.Field(_landformHeightNoiseType, "mapGenSeed");
		if (_landformsField == null || _heightNoiseField == null || _fallbackParentLandformIdField == null || _mapGenSeedField == null)
		{
			return false;
		}
		_heightWindows = TerraPretyLandformHeightWindows.TryBuild(_landformHeightNoiseType);
		_heightFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, double>>(_heightNoiseField.FieldType, "Height", typeof(double), new Type[2]
		{
			typeof(int),
			typeof(int)
		});
		return _heightFunc != null;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "GetParentLandformIndexAt");
	}

	private static bool Prefix(NoiseBase __instance, int xpos, int zpos, int unscaledXpos, int unscaledZpos, int temp, int rain, ref int __result)
	{
		object obj = TerraPretyThreadSafeState.ThreadLocalNoiseLandforms ?? __instance;
		long mapGenSeed = (long)_mapGenSeedField.GetValue(obj);
		long currentSeed = PositionalLcgRng.ThreadLocalPositionSeed(mapGenSeed, xpos, zpos);
		object value = _heightNoiseField.GetValue(obj);
		double num = _heightFunc(value, unscaledXpos, unscaledZpos);
		if (TerraPretyCoastField.Available)
		{
			int worldX = unscaledXpos * TerraGenConfig.landformMapScale;
			int worldZ = unscaledZpos * TerraGenConfig.landformMapScale;
			num = TerraPretyCoastField.LowerHeight(num, worldX, worldZ);
		}
		TerraPretyThreadSafeState.SaveNextHeightmapValue(num);
		LandformsWorldProperty landforms = (LandformsWorldProperty)_landformsField.GetValue(null);
		LandformHeightWindowFilter heightFilter = _heightWindows?.FilterForHeight(num) ?? default(LandformHeightWindowFilter);
		int fallbackParentLandformId = (int)_fallbackParentLandformIdField.GetValue(obj);
		__result = LandformWeightedSelection.PickVariantIndex(landforms, temp, rain, in heightFilter, ref currentSeed, mapGenSeed, fallbackParentLandformId);
		return false;
	}
}
