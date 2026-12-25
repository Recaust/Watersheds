using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.Patches;

internal static class TerraPretyCoastField
{
	private sealed class TpCoastMapLayer(long seed, object oceanLayer, Func<object, int, int, double> coastOpacity) : MapLayerBase(seed)
	{
		public override int[] GenLayer(int xCoord, int zCoord, int sizeX, int sizeZ)
		{
			int[] array = new int[sizeX * sizeZ];
			for (int i = 0; i < sizeX; i++)
			{
				for (int j = 0; j < sizeZ; j++)
				{
					double num = coastOpacity(oceanLayer, xCoord + i, zCoord + j);
					int num2 = (int)(num * 255.0);
					if (num2 < 0)
					{
						num2 = 0;
					}
					else if (num2 > 255)
					{
						num2 = 255;
					}
					array[j * sizeX + i] = num2;
				}
			}
			return array;
		}
	}

	private const string MapType = "tpcoast";

	private const int CoastPadding = 5;

	private static int _regionSize;

	private static double _coastTargetHeight;

	private static double _coastMinOpacity;

	private static double _coastFullOpacity;

	public static bool Available { get; private set; }

	public static MapLayerBase Generator { get; private set; }

	public static void Init(ICoreServerAPI sapi, long oceanSeed, float landcover, float oceanScaleMul, List<XZ> requireLandAt, bool requiresSpawnOffset)
	{
		Reset();
		if (!WatershedsMod.IsTerraPretyLoaded)
		{
			return;
		}
		Type type = AccessTools.TypeByName("TerraPrety.TerraPretyModSystem");
		object obj = ((type == null) ? null : AccessTools.Field(type, "config")?.GetValue(null));
		if (obj == null)
		{
			return;
		}
		Type type2 = obj.GetType();
		FieldInfo fieldInfo = AccessTools.Field(type2, "coastTargetLandformHeight");
		FieldInfo fieldInfo2 = AccessTools.Field(type2, "coastMinOpacity");
		FieldInfo fieldInfo3 = AccessTools.Field(type2, "coastFullOpacity");
		if (fieldInfo == null || fieldInfo2 == null || fieldInfo3 == null)
		{
			return;
		}
		MapLayerBase oceanMapGen = GenMaps.GetOceanMapGen(oceanSeed, landcover, TerraGenConfig.oceanMapScale, oceanScaleMul, requireLandAt, requiresSpawnOffset);
		if (oceanMapGen != null)
		{
			Func<object, int, int, double> func = CompiledReflection.InstanceMethodCaller<Func<object, int, int, double>>(oceanMapGen.GetType(), "CoastOpacity", typeof(double), new Type[2]
			{
				typeof(int),
				typeof(int)
			});
			if (func != null)
			{
				_coastTargetHeight = Convert.ToDouble(fieldInfo.GetValue(obj));
				_coastMinOpacity = Convert.ToDouble(fieldInfo2.GetValue(obj));
				_coastFullOpacity = Convert.ToDouble(fieldInfo3.GetValue(obj));
				_regionSize = sapi.WorldManager.RegionSize;
				Generator = new TpCoastMapLayer(oceanSeed, oceanMapGen, func);
				Available = true;
			}
		}
	}

	public static void Reset()
	{
		Available = false;
		Generator = null;
		_regionSize = 0;
	}

	public static double LowerHeight(double rawHeight, int worldX, int worldZ)
	{
		if (!Available || rawHeight <= _coastTargetHeight)
		{
			return rawHeight;
		}
		double num = SampleCoastOpacity(worldX, worldZ);
		double t = Math.Clamp((num - _coastMinOpacity) / (_coastFullOpacity - _coastMinOpacity), 0.0, 1.0);
		return GameMath.Lerp(rawHeight, _coastTargetHeight, t);
	}

	private static double SampleCoastOpacity(int worldX, int worldZ)
	{
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		int chunkRegionSizeInChunks = MagicNum.ChunkRegionSizeInChunks;
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / chunkRegionSizeInChunks, smallChunkMapCoordinate.Z / chunkRegionSizeInChunks);
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X % chunkRegionSizeInChunks, smallChunkMapCoordinate.Z % chunkRegionSizeInChunks);
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, _regionSize, 5, TerraGenConfig.oceanMapScale, Generator, "tpcoast");
		Mapping.RegionMapCorners regionMapCorners = new Mapping.RegionMapCorners(regionMap, chunkRegionSizeInChunks, chunkInRegionCoordinate);
		int num = worldX - smallChunkMapCoordinate.X * 32;
		int num2 = worldZ - smallChunkMapCoordinate.Z * 32;
		float num3 = 1f / 32f;
		float num4 = GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)num * num3, (float)num2 * num3);
		return (double)num4 / 255.0;
	}
}
