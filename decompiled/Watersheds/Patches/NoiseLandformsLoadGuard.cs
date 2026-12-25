using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch]
public class NoiseLandformsLoadGuard
{
	private static int _loaded;

	public static void Reset()
	{
		Interlocked.Exchange(ref _loaded, 0);
	}

	private static MethodBase TargetMethod()
	{
		Type type = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
		return AccessTools.Method(type, "LoadLandforms");
	}

	private static bool Prefix()
	{
		return Interlocked.Exchange(ref _loaded, 1) == 0;
	}
}
