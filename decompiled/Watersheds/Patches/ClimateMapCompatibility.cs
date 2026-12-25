using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;

namespace Watersheds.Patches;

internal static class ClimateMapCompatibility
{
	private const string WatershedsHarmonyId = "WatershedsMod";

	public static bool UseBasegameClimateLayer { get; private set; }

	public static void Detect(ILogger logger)
	{
		MethodBase methodBase = FindBasegameClimateGenLayer();
		if (methodBase == null)
		{
			UseBasegameClimateLayer = false;
			return;
		}
		List<string> otherModPatchOwners = GetOtherModPatchOwners(methodBase);
		UseBasegameClimateLayer = otherModPatchOwners.Count > 0;
	}

	private static MethodBase FindBasegameClimateGenLayer()
	{
		Type type = AccessTools.TypeByName("Vintagestory.ServerMods.MapLayerClimate");
		if (!(type == null))
		{
			return AccessTools.Method(type, "GenLayer", new Type[4]
			{
				typeof(int),
				typeof(int),
				typeof(int),
				typeof(int)
			});
		}
		return null;
	}

	private static List<string> GetOtherModPatchOwners(MethodBase method)
	{
		List<string> list = new List<string>();
		HarmonyLib.Patches patchInfo = Harmony.GetPatchInfo(method);
		if (patchInfo?.Owners == null)
		{
			return list;
		}
		foreach (string owner in patchInfo.Owners)
		{
			if (owner != "WatershedsMod" && !list.Contains(owner))
			{
				list.Add(owner);
			}
		}
		return list;
	}
}
