using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyGetHeightDataThreadSafety
{
	private static Type _landformHeightNoiseType;

	private static FieldInfo _sapiField;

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
		_sapiField = AccessTools.Field(_landformHeightNoiseType, "sapi");
		return _sapiField != null;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(_landformHeightNoiseType, "GetHeightData");
	}

	private static bool Prefix(NoiseBase __instance, ref IntDataMap2D __result)
	{
		int[] heightMapValues = TerraPretyThreadSafeState.HeightMapValues;
		if (heightMapValues == null)
		{
			__result = null;
			return false;
		}
		ICoreServerAPI sapi = (ICoreServerAPI)_sapiField.GetValue(__instance);
		__result = TerraPretyThreadSafeState.CopyToLandformRegionMap(heightMapValues, sapi);
		return false;
	}
}
