using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch]
public class NoiseLandformsMutationThreadSafetyPatch
{
	private static AccessTools.FieldRef<object, long> _mapGenSeedRef;

	private static AccessTools.FieldRef<object, float> _scaleRef;

	private static MethodInfo _getParentMethod;

	private static MethodBase TargetMethod()
	{
		Type type = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
		return AccessTools.Method(type, "GetLandformIndexAt");
	}

	private static void Prepare()
	{
		Type type = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
		_mapGenSeedRef = AccessTools.FieldRefAccess<long>(typeof(NoiseBase), "mapGenSeed");
		_scaleRef = AccessTools.FieldRefAccess<float>(type, "scale");
		_getParentMethod = AccessTools.Method(type, "GetParentLandformIndexAt");
	}

	private static bool Prefix(NoiseBase __instance, int unscaledXpos, int unscaledZpos, int temp, int rain, ref int __result)
	{
		if (_mapGenSeedRef == null || _scaleRef == null || _getParentMethod == null)
		{
			return true;
		}
		LandformsWorldProperty landforms = WatershedsNoiseLandforms.Landforms;
		if (landforms == null || landforms.Variants == null)
		{
			return true;
		}
		float num = _scaleRef(__instance);
		int num2 = (int)((float)unscaledXpos / num);
		int num3 = (int)((float)unscaledZpos / num);
		int parentLandformIndex = (int)_getParentMethod.Invoke(__instance, new object[4] { num2, num3, temp, rain });
		long mapGenSeed = _mapGenSeedRef(__instance);
		__result = LandformWeightedSelection.PickMutationOrParentIndex(landforms, parentLandformIndex, unscaledXpos, unscaledZpos, temp, rain, mapGenSeed);
		return false;
	}
}
