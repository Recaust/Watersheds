using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;

namespace Watersheds.Patches;

public static class WorldgenPauseCoordination
{
	private static volatile bool _allWorldgenThreadsPaused;

	private static volatile bool _chunkThreadPaused;

	private static volatile bool _serverSuspendInProgress;

	[ThreadStatic]
	private static int _columnGenerationDepth;

	private const string ChunkThreadName = "chunkdbthread";

	public static bool PauseRequested
	{
		get
		{
			if (!_allWorldgenThreadsPaused && !_chunkThreadPaused)
			{
				return _serverSuspendInProgress;
			}
			return true;
		}
	}

	public static bool CurrentThreadIsGeneratingColumn => _columnGenerationDepth > 0;

	public static bool ShouldBailForPause
	{
		get
		{
			if (PauseRequested)
			{
				return !CurrentThreadIsGeneratingColumn;
			}
			return false;
		}
	}

	public static void TryPatch(Harmony harmony, ILogger logger)
	{
		Type type = AccessTools.TypeByName("Vintagestory.Server.ServerSystemSupplyChunks");
		Type type2 = AccessTools.TypeByName("Vintagestory.Server.ServerAPI");
		Type type3 = AccessTools.TypeByName("Vintagestory.Server.ServerMain");
		TryPatchOne(harmony, AccessTools.Method(type, "PauseAllWorldgenThreads"), "PauseAllPrefix", logger);
		TryPatchOne(harmony, AccessTools.Method(type, "ResumeAllWorldgenThreads"), "ResumeAllPrefix", logger);
		TryPatchOne(harmony, AccessTools.Method(type2, "PauseThread"), "PauseThreadPrefix", logger);
		TryPatchOne(harmony, AccessTools.Method(type2, "ResumeThread"), "ResumeThreadPrefix", logger);
		MethodInfo methodInfo = AccessTools.Method(type, "runGenerators");
		if (methodInfo != null)
		{
			harmony.Patch(methodInfo, new HarmonyMethod(typeof(WorldgenPauseCoordination).GetMethod("RunGeneratorsPrefix", BindingFlags.Static | BindingFlags.NonPublic)), null, null, new HarmonyMethod(typeof(WorldgenPauseCoordination).GetMethod("RunGeneratorsFinalizer", BindingFlags.Static | BindingFlags.NonPublic)));
		}
		else
		{
			logger.Warning("[Watersheds] Couldn't find ServerSystemSupplyChunks.runGenerators to patch it");
		}
		MethodInfo methodInfo2 = AccessTools.Method(type3, "Suspend");
		if (methodInfo2 != null)
		{
			harmony.Patch(methodInfo2, new HarmonyMethod(typeof(WorldgenPauseCoordination).GetMethod("SuspendPrefix", BindingFlags.Static | BindingFlags.NonPublic)), new HarmonyMethod(typeof(WorldgenPauseCoordination).GetMethod("SuspendPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
		}
		else
		{
			logger.Warning("[Watersheds]: Couldn't find ServerMain.Suspend to patch");
		}
	}

	private static int TryPatchOne(Harmony harmony, MethodInfo target, string prefixName, ILogger logger)
	{
		if (target == null)
		{
			return 0;
		}
		HarmonyMethod prefix = new HarmonyMethod(typeof(WorldgenPauseCoordination).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic));
		harmony.Patch(target, prefix);
		return 1;
	}

	private static void PauseAllPrefix()
	{
		_allWorldgenThreadsPaused = true;
	}

	private static void ResumeAllPrefix()
	{
		_allWorldgenThreadsPaused = false;
	}

	private static void RunGeneratorsPrefix()
	{
		_columnGenerationDepth++;
	}

	private static void RunGeneratorsFinalizer()
	{
		_columnGenerationDepth--;
	}

	private static void PauseThreadPrefix(string threadname)
	{
		if (threadname == "chunkdbthread")
		{
			_chunkThreadPaused = true;
		}
	}

	private static void ResumeThreadPrefix(string threadname)
	{
		if (threadname == "chunkdbthread")
		{
			_chunkThreadPaused = false;
		}
	}

	private static void SuspendPrefix(bool newSuspendState)
	{
		if (newSuspendState)
		{
			_serverSuspendInProgress = true;
		}
	}

	private static void SuspendPostfix(bool newSuspendState, bool __result)
	{
		if (!newSuspendState || !__result)
		{
			_serverSuspendInProgress = false;
		}
	}
}
