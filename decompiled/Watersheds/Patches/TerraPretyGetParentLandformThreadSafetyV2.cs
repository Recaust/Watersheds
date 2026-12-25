using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyGetParentLandformThreadSafetyV2
{
	private static Type _landformHeightNoiseType;

	private static FieldInfo _landformsField;

	private static FieldInfo _heightNoiseField;

	private static FieldInfo _fallbackParentLandformIdField;

	private static FieldInfo _mapGenSeedField;

	private static Func<object, int, int, double> _heightFunc;

	private static Func<object, int, int, (double height, double forcedPointWeight)> _weightedHeightFunc;

	private static Func<object, int, int, bool> _isInForcedLandformFunc;

	private static Func<object, double, double, double> _liftTowardMountainRangeFunc;

	private static Func<object, int, int, double> _coastLoweredHeightFunc;

	private static Func<object, int, int, (double height, double forcedPointWeight)> _weightedCoastLoweredHeightFunc;

	private static TerraPretyLandformHeightWindows _heightWindows;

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
		ParameterInfo[] array = AccessTools.Method(_landformHeightNoiseType, "GetParentLandformIndexAt")?.GetParameters();
		if (array == null || array.Length != 7 || array[4].ParameterType != typeof(double))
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
		Type fieldType = _heightNoiseField.FieldType;
		_weightedHeightFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, (double, double)>>(fieldType, "Height", typeof((double, double)), new Type[2]
		{
			typeof(int),
			typeof(int)
		});
		_weightedCoastLoweredHeightFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, (double, double)>>(_landformHeightNoiseType, "CoastalMapLoweredHeight", typeof((double, double)), new Type[2]
		{
			typeof(int),
			typeof(int)
		});
		if (_weightedHeightFunc == null)
		{
			_heightFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, double>>(fieldType, "Height", typeof(double), new Type[2]
			{
				typeof(int),
				typeof(int)
			});
			_coastLoweredHeightFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, double>>(_landformHeightNoiseType, "CoastalMapLoweredHeight", typeof(double), new Type[2]
			{
				typeof(int),
				typeof(int)
			});
		}
		_isInForcedLandformFunc = CompiledReflection.InstanceMethodCaller<Func<object, int, int, bool>>(fieldType, "IsInForcedLandform", typeof(bool), new Type[2]
		{
			typeof(int),
			typeof(int)
		});
		_liftTowardMountainRangeFunc = CompiledReflection.InstanceMethodCaller<Func<object, double, double, double>>(fieldType, "LiftTowardMountainRangeTargetHeight", typeof(double), new Type[2]
		{
			typeof(double),
			typeof(double)
		});
		bool flag = _weightedHeightFunc != null || _isInForcedLandformFunc != null;
		if ((_weightedHeightFunc != null || _heightFunc != null) & flag)
		{
			return _liftTowardMountainRangeFunc != null;
		}
		return false;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "GetParentLandformIndexAt");
	}

	private static bool Prefix(NoiseBase __instance, int xpos, int zpos, int unscaledXpos, int unscaledZpos, double mountainRangeOpacity, int temp, int rain, ref int __result)
	{
		object obj = TerraPretyThreadSafeState.ThreadLocalNoiseLandforms ?? __instance;
		long mapGenSeed = (long)_mapGenSeedField.GetValue(obj);
		long currentSeed = PositionalLcgRng.ThreadLocalPositionSeed(mapGenSeed, xpos, zpos);
		object value = _heightNoiseField.GetValue(obj);
		(double height, double forcedPointWeight) tuple = SampleCoastLoweredLandformHeight(obj, value, unscaledXpos, unscaledZpos);
		double num = tuple.height;
		double item = tuple.forcedPointWeight;
		int upliftAmount = 0;
		if (_weightedHeightFunc != null)
		{
			double num2 = mountainRangeOpacity - item;
			num = _liftTowardMountainRangeFunc(value, num, num2);
			upliftAmount = CalcUpliftBlocks(num2);
		}
		else if (!_isInForcedLandformFunc(value, unscaledXpos, unscaledZpos))
		{
			num = _liftTowardMountainRangeFunc(value, num, mountainRangeOpacity);
		}
		TerraPretyThreadSafeState.SaveNextHeightmapValue(num, mountainRangeOpacity, upliftAmount);
		LandformsWorldProperty landforms = (LandformsWorldProperty)_landformsField.GetValue(null);
		LandformHeightWindowFilter heightFilter = _heightWindows?.FilterForHeight(num) ?? default(LandformHeightWindowFilter);
		int fallbackParentLandformId = (int)_fallbackParentLandformIdField.GetValue(obj);
		__result = LandformWeightedSelection.PickVariantIndex(landforms, temp, rain, in heightFilter, ref currentSeed, mapGenSeed, fallbackParentLandformId);
		return false;
	}

	private static int CalcUpliftBlocks(double mountainRangeBeyondForcedPoint)
	{
		if (mountainRangeBeyondForcedPoint <= 0.5)
		{
			return 0;
		}
		double num = (mountainRangeBeyondForcedPoint - 0.5) / 0.5;
		return (int)(num * -64.0);
	}

	private static (double height, double forcedPointWeight) SampleCoastLoweredLandformHeight(object instance, object heightNoise, int unscaledXpos, int unscaledZpos)
	{
		if (_weightedCoastLoweredHeightFunc != null)
		{
			return _weightedCoastLoweredHeightFunc(instance, unscaledXpos, unscaledZpos);
		}
		if (_coastLoweredHeightFunc != null)
		{
			return (height: _coastLoweredHeightFunc(instance, unscaledXpos, unscaledZpos), forcedPointWeight: 0.0);
		}
		double num;
		double item;
		if (_weightedHeightFunc != null)
		{
			(num, item) = _weightedHeightFunc(heightNoise, unscaledXpos, unscaledZpos);
		}
		else
		{
			double num2 = _heightFunc(heightNoise, unscaledXpos, unscaledZpos);
			item = 0.0;
			num = num2;
		}
		if (TerraPretyCoastField.Available)
		{
			int worldX = unscaledXpos * TerraGenConfig.landformMapScale;
			int worldZ = unscaledZpos * TerraGenConfig.landformMapScale;
			num = TerraPretyCoastField.LowerHeight(num, worldX, worldZ);
		}
		return (height: num, forcedPointWeight: item);
	}
}
