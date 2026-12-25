using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

[HarmonyPatch]
public class NoiseLandformsThreadSafetyPatch
{
	private static AccessTools.FieldRef<object, long> _mapGenSeedRef;

	private static MethodBase TargetMethod()
	{
		Type type = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
		return AccessTools.Method(type, "GetParentLandformIndexAt");
	}

	private static void Prepare()
	{
		_mapGenSeedRef = AccessTools.FieldRefAccess<long>(typeof(NoiseBase), "mapGenSeed");
	}

	private static bool Prefix(NoiseBase __instance, int xpos, int zpos, int temp, int rain, ref int __result)
	{
		if (_mapGenSeedRef == null)
		{
			return true;
		}
		LandformsWorldProperty landforms = WatershedsNoiseLandforms.Landforms;
		if (landforms == null || landforms.Variants == null)
		{
			return true;
		}
		long mapGenSeed = _mapGenSeedRef(__instance);
		long currentSeed = PositionalLcgRng.ThreadLocalPositionSeed(mapGenSeed, xpos, zpos);
		__result = LandformWeightedSelection.PickVariantIndex(landforms, temp, rain, default(LandformHeightWindowFilter), ref currentSeed, mapGenSeed);
		return false;
	}
}
