using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

public static class RealisticBiomeGenerationCompatibility
{
	private const string RbgModSystemTypeName = "RealisticBiomeGeneration.RealisticBiomeGenerationModSystem";

	private const string RuntimeStateHolderTypeName = "RealisticBiomeGeneration.RuntimeStateHolder";

	private const string RuntimeSnapshotTypeName = "RealisticBiomeGeneration.RuntimeSnapshot";

	private static Type _rbgModSystemType;

	private static Type _runtimeStateHolderType;

	private static Type _runtimeSnapshotType;

	private static MethodInfo _applyRealisticWorldConfigMethod;

	private static PropertyInfo _snapshotProperty;

	private static PropertyInfo _snapshotEnabledProperty;

	private static FieldInfo _watershedsLatdataField;

	public static bool IsInitialized { get; private set; }

	public static bool Initialize(Harmony harmony)
	{
		if (IsInitialized)
		{
			return true;
		}
		_rbgModSystemType = AccessTools.TypeByName("RealisticBiomeGeneration.RealisticBiomeGenerationModSystem");
		if (_rbgModSystemType == null)
		{
			return false;
		}
		_runtimeStateHolderType = AccessTools.TypeByName("RealisticBiomeGeneration.RuntimeStateHolder");
		_runtimeSnapshotType = AccessTools.TypeByName("RealisticBiomeGeneration.RuntimeSnapshot");
		_snapshotProperty = AccessTools.Property(_runtimeStateHolderType, "Snapshot");
		_snapshotEnabledProperty = AccessTools.Property(_runtimeSnapshotType, "Enabled");
		_applyRealisticWorldConfigMethod = AccessTools.Method(_rbgModSystemType, "ApplyRealisticWorldConfig", new Type[2]
		{
			typeof(ITreeAttribute),
			typeof(int)
		});
		_watershedsLatdataField = AccessTools.Field(typeof(WatershedsGenMaps), "latdata");
		if (_runtimeStateHolderType == null || _runtimeSnapshotType == null || _snapshotProperty == null || _snapshotEnabledProperty == null || _applyRealisticWorldConfigMethod == null || _watershedsLatdataField == null)
		{
			return false;
		}
		MethodInfo methodInfo = AccessTools.Method(typeof(WatershedsGenMaps), "InitWorldGen");
		if (methodInfo == null)
		{
			return false;
		}
		harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(RealisticBiomeGenerationCompatibility), "InitWorldGenPostfix"));
		IsInitialized = true;
		return true;
	}

	public static void Reset()
	{
		IsInitialized = false;
	}

	private static bool IsRbgEnabled()
	{
		try
		{
			object value = _snapshotProperty.GetValue(null);
			if (value == null)
			{
				return false;
			}
			return (bool)_snapshotEnabledProperty.GetValue(value);
		}
		catch
		{
			return false;
		}
	}

	private static void InitWorldGenPostfix(WatershedsGenMaps __instance)
	{
		if (!IsInitialized || !IsRbgEnabled())
		{
			return;
		}
		ICoreServerAPI coreServerAPI = WatershedsMod.Instance?.serverAPI;
		if (coreServerAPI != null)
		{
			int num = Math.Max(1, coreServerAPI.WorldManager.MapSizeZ);
			int polarEquatorDistance = Math.Max(1, num / 2);
			ITreeAttribute treeAttribute = coreServerAPI.WorldManager.SaveGame?.WorldConfiguration;
			ITreeAttribute treeAttribute2 = coreServerAPI.World?.Config;
			try
			{
				_applyRealisticWorldConfigMethod.Invoke(null, new object[2] { treeAttribute, num });
				_applyRealisticWorldConfigMethod.Invoke(null, new object[2] { treeAttribute2, num });
			}
			catch (Exception ex)
			{
				coreServerAPI.Logger.Warning("[WatershedsMod] Failed to apply Realistic Biome Generation world config: {0}", ex.Message);
			}
			if (_watershedsLatdataField.GetValue(__instance) is LatitudeData latitudeData)
			{
				latitudeData.isRealisticClimate = true;
				latitudeData.ZOffset = 0.0;
				latitudeData.polarEquatorDistance = polarEquatorDistance;
			}
		}
	}
}
