using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyLoadLandformsGuard
{
	private static int _loaded;

	private static Type _landformHeightNoiseType;

	public static void Reset()
	{
		Interlocked.Exchange(ref _loaded, 0);
	}

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyLoaded)
		{
			return false;
		}
		_landformHeightNoiseType = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise");
		if (_landformHeightNoiseType == null || AccessTools.Method(_landformHeightNoiseType, "LoadLandforms") == null)
		{
			return false;
		}
		CacheOceanicityComparisonThresholdDelegate();
		return true;
	}

	private static void CacheOceanicityComparisonThresholdDelegate()
	{
		Func<object, int, int, float, float> func = CompiledReflection.InstanceMethodCaller<Func<object, int, int, float, float>>(_landformHeightNoiseType, "GetCompValueForOceanicity", typeof(float), new Type[3]
		{
			typeof(int),
			typeof(int),
			typeof(float)
		});
		if (func != null)
		{
			TerraPretyThreadSafeState.GetComparisonThresholdDelegate = func;
			TerraPretyThreadSafeState.IsComparisonThresholdAvailable = true;
		}
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "LoadLandforms");
	}

	private static bool Prefix()
	{
		return Interlocked.Exchange(ref _loaded, 1) == 0;
	}
}
