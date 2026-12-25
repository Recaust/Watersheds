using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Datastructures;
using Vintagestory.ServerMods;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.Patches;

internal static class TerraPretyUpliftBridge
{
	public const string MapType = "tpuplift";

	private static readonly bool _terraPretyProvidesUplift = DetectUpliftSupport();

	public static bool Active => _terraPretyProvidesUplift;

	private static bool DetectUpliftSupport()
	{
		if (!WatershedsMod.IsTerraPretyRiversGen)
		{
			return false;
		}
		Type type = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise");
		if (type == null)
		{
			return false;
		}
		if (AccessTools.Method(type, "GetUpliftData") != null)
		{
			MethodInfo methodInfo = AccessTools.Method(type, "SaveValueToHeightmap");
			if ((object)methodInfo == null)
			{
				return false;
			}
			return methodInfo.GetParameters().Length == 3;
		}
		return false;
	}

	public static void CaptureAfterLandformGen(int regionX, int regionZ)
	{
		if (Active)
		{
			IntDataMap2D intDataMap2D = SnapshotThreadLocalUplift();
			if (intDataMap2D != null)
			{
				Mapping.ThreadSafeRegionCache.StoreRegionMap("tpuplift", new MapCoordinate(regionX, regionZ), intDataMap2D);
			}
		}
	}

	public static IntDataMap2D GetUpheavalMap(MapCoordinate regionCoordinate, int regionSize)
	{
		return Mapping.ThreadSafeRegionCache.GetOrAddRegionMap("tpuplift", regionCoordinate, () => GenerateForRegion(regionCoordinate, regionSize));
	}

	private static IntDataMap2D GenerateForRegion(MapCoordinate regionCoordinate, int regionSize)
	{
		MapLayerBase mapLayerBase = WatershedsMod.Instance?.LandformsGenerator ?? throw new InvalidOperationException("Watersheds landforms generator is null.");
		int landformMapPadding = TerraGenConfig.landformMapPadding;
		int num = regionSize / TerraGenConfig.landformMapScale;
		lock (mapLayerBase)
		{
			mapLayerBase.GenLayer(regionCoordinate.X * num - landformMapPadding, regionCoordinate.Z * num - landformMapPadding, num + 2 * landformMapPadding, num + 2 * landformMapPadding);
		}
		return SnapshotThreadLocalUplift();
	}

	private static IntDataMap2D SnapshotThreadLocalUplift()
	{
		int[] upliftMapValues = TerraPretyThreadSafeState.UpliftMapValues;
		if (upliftMapValues == null)
		{
			return null;
		}
		int landformMapPadding = TerraGenConfig.landformMapPadding;
		int[] array = new int[upliftMapValues.Length];
		upliftMapValues.CopyTo(array, 0);
		return new IntDataMap2D
		{
			Data = array,
			Size = TerraPretyThreadSafeState.XSize,
			TopLeftPadding = landformMapPadding,
			BottomRightPadding = landformMapPadding
		};
	}
}
