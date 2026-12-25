using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

internal static class TerraPretyCoastMapBridge
{
	private const string CoastMapModMapKey = "TerraPretyCoastMap";

	private static readonly object _coastLock = new object();

	private static ILogger _logger;

	private static MapLayerBase _watershedsOceanGen;

	private static object _coastMap;

	private static FieldInfo _oceanGenMapField;

	private static MethodInfo _setCoastAndLandformMaps;

	private static MethodInfo _genLayerAndAddToCache;

	private static int _noiseSizeCoast;

	public static bool Available { get; private set; }

	public static MapLayerBase ResolveOceanGen(GenMaps genMaps)
	{
		return genMaps?.oceanGen ?? _watershedsOceanGen;
	}

	public static void Init(ICoreServerAPI sapi, WatershedsGenMaps genMaps)
	{
		Reset();
		if (!WatershedsMod.IsTerraPretyRiversGen || sapi.WorldManager.SaveGame.WorldType != "standard")
		{
			return;
		}
		_logger = sapi.Logger;
		try
		{
			InitCore(sapi, genMaps);
		}
		catch (Exception e)
		{
			Reset();
			sapi.Logger.Error(e);
		}
	}

	private static void InitCore(ICoreServerAPI sapi, WatershedsGenMaps genMaps)
	{
		Type type = AccessTools.TypeByName("TerraPrety.Rivers.CoastMap");
		Type type2 = AccessTools.TypeByName("TerraPrety.TerraPretyModSystem");
		Type type3 = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise");
		if (type == null || type2 == null || type3 == null)
		{
			return;
		}
		ModSystem modSystem = sapi.ModLoader.GetModSystem(type2.FullName);
		if (modSystem == null || !(AccessTools.Field(type3, "landforms")?.GetValue(null) is LandformsWorldProperty landformsWorldProperty))
		{
			return;
		}
		_setCoastAndLandformMaps = AccessTools.Method(type, "SetCoastAndLandformMaps");
		_genLayerAndAddToCache = AccessTools.Method(type, "GenLayerAndAddToCache");
		MethodInfo methodInfo = AccessTools.Method(type, "SetThresholdAndNoise");
		ConstructorInfo constructorInfo = AccessTools.Constructor(type, new Type[3]
		{
			typeof(long),
			typeof(int),
			typeof(ICoreServerAPI)
		});
		if (_setCoastAndLandformMaps == null || _genLayerAndAddToCache == null || methodInfo == null || constructorInfo == null)
		{
			return;
		}
		_noiseSizeCoast = sapi.WorldManager.RegionSize / TerraGenConfig.landformMapScale;
		int num = (int)Math.Ceiling((double)sapi.WorldManager.MapSizeX / (double)sapi.WorldManager.RegionSize);
		_watershedsOceanGen = genMaps.oceanGen;
		_coastMap = constructorInfo.Invoke(new object[3]
		{
			(long)sapi.WorldManager.Seed + 1873L,
			_noiseSizeCoast,
			sapi
		});
		_oceanGenMapField = AccessTools.Field(type, "OceanGenMap");
		if (_oceanGenMapField?.GetValue(_coastMap) != null)
		{
			AccessTools.Field(type2, "NoiseSizeCoast")?.SetValue(modSystem, _noiseSizeCoast);
			AccessTools.Field(type2, "NoiseSizeRivers")?.SetValue(modSystem, _noiseSizeCoast);
			AccessTools.Field(type2, "regionMapSize")?.SetValue(modSystem, num);
			AccessTools.Field(type2, "CoastMap")?.SetValue(modSystem, _coastMap);
			AccessTools.Field(type2, "landforms")?.SetValue(modSystem, landformsWorldProperty);
			float[][] array = new float[landformsWorldProperty.LandFormsByIndex.Length][];
			for (int i = 0; i < landformsWorldProperty.LandFormsByIndex.Length; i++)
			{
				array[i] = landformsWorldProperty.LandFormsByIndex[i].TerrainYThresholds;
			}
			float num2 = Math.Max(1f, (float)(sapi.WorldManager.MapSizeY - 64) / 256f);
			NewNormalizedSimplexFractalNoise newNormalizedSimplexFractalNoise = NewNormalizedSimplexFractalNoise.FromDefaultOctaves(9, 0.00030618621784789723 / (double)num2, 0.9, sapi.WorldManager.Seed);
			methodInfo.Invoke(_coastMap, new object[2] { array, newNormalizedSimplexFractalNoise });
			Available = true;
		}
	}

	public static void OnOceanLayersRebuilt(MapLayerBase oceanGen)
	{
		if (!Available)
		{
			return;
		}
		lock (_coastLock)
		{
			_oceanGenMapField.SetValue(_coastMap, oceanGen);
		}
	}

	public static void OnMapRegionGen(IMapRegion mapRegion, int regionX, int regionZ)
	{
		if (!Available)
		{
			return;
		}
		try
		{
			IntDataMap2D value = BuildCoastMapForRegion(mapRegion, regionX, regionZ);
			lock (_coastLock)
			{
				mapRegion.ModMaps["TerraPretyCoastMap"] = value;
			}
		}
		catch (Exception e)
		{
			_logger.Error(e);
		}
	}

	private static IntDataMap2D BuildCoastMapForRegion(IMapRegion mapRegion, int regionX, int regionZ)
	{
		IntDataMap2D landformMap = mapRegion.LandformMap;
		LerpedWeightedIndex2DMap lerpedWeightedIndex2DMap = new LerpedWeightedIndex2DMap(landformMap.Data, landformMap.Size, TerraGenConfig.landFormSmoothingRadius, landformMap.TopLeftPadding, landformMap.BottomRightPadding);
		int num = _noiseSizeCoast + 1;
		int[] data;
		lock (_coastLock)
		{
			_setCoastAndLandformMaps.Invoke(_coastMap, new object[4] { mapRegion.OceanMap, lerpedWeightedIndex2DMap, landformMap.InnerSize, _noiseSizeCoast });
			data = (int[])_genLayerAndAddToCache.Invoke(_coastMap, new object[4]
			{
				regionX * _noiseSizeCoast,
				regionZ * _noiseSizeCoast,
				num,
				num
			});
		}
		return new IntDataMap2D
		{
			Data = data,
			Size = num,
			BottomRightPadding = 1
		};
	}

	public static TpCoastCorners GetCornersForChunk(IMapRegion mapRegion, int chunkX, int chunkZ, int regionChunkSize)
	{
		if (!Available || mapRegion == null)
		{
			return default;
		}
		if (!mapRegion.ModMaps.TryGetValue("TerraPretyCoastMap", out var value) || value?.Data == null)
		{
			value = TryBuildLazily(mapRegion, chunkX / regionChunkSize, chunkZ / regionChunkSize);
			if (value == null)
			{
				return default;
			}
		}
		int num = chunkX % regionChunkSize;
		int num2 = chunkZ % regionChunkSize;
		float num3 = (float)value.InnerSize / (float)regionChunkSize;
		return new TpCoastCorners(value.GetUnpaddedInt((int)((float)num * num3), (int)((float)num2 * num3)), value.GetUnpaddedInt((int)((float)num * num3 + num3), (int)((float)num2 * num3)), value.GetUnpaddedInt((int)((float)num * num3), (int)((float)num2 * num3 + num3)), value.GetUnpaddedInt((int)((float)num * num3 + num3), (int)((float)num2 * num3 + num3)));
	}

	private static IntDataMap2D TryBuildLazily(IMapRegion mapRegion, int regionX, int regionZ)
	{
		try
		{
			lock (_coastLock)
			{
				if (mapRegion.ModMaps.TryGetValue("TerraPretyCoastMap", out var value) && value?.Data != null)
				{
					return value;
				}
			}
			if (mapRegion.LandformMap?.Data == null || mapRegion.OceanMap?.Data == null)
			{
				return null;
			}
			IntDataMap2D intDataMap2D = BuildCoastMapForRegion(mapRegion, regionX, regionZ);
			lock (_coastLock)
			{
				mapRegion.ModMaps["TerraPretyCoastMap"] = intDataMap2D;
			}
			mapRegion.DirtyForSaving = true;
			return intDataMap2D;
		}
		catch (Exception e)
		{
			_logger.Error(e);
			return null;
		}
	}

	public static void Reset()
	{
		Available = false;
		_logger = null;
		_watershedsOceanGen = null;
		_coastMap = null;
		_oceanGenMapField = null;
		_setCoastAndLandformMaps = null;
		_genLayerAndAddToCache = null;
		_noiseSizeCoast = 0;
	}
}
