using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems.StreamMapping;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(GenBlockLayers), "OnChunkColumnGeneration")]
public class GenBlockLayersOnChunkColumnGenerationReplacementPatch
{
	private delegate int PutLayersDelegate(GenBlockLayers instance, double posRand, int lx, int lz, int posyoffs, BlockPos pos, IServerChunk[] chunks, float rainRel, float temp, int unscaledTemp, ushort[] heightMap, int biome);

	private delegate void GenBeachDelegate(GenBlockLayers instance, int x, int posY, int z, IServerChunk[] chunks, float rainRel, float temp, float beachRel, int topRockId);

	private delegate void PlaceTallGrassDelegate(GenBlockLayers instance, int x, int posY, int z, IServerChunk[] chunks, float rainRel, float tempRel, float temp, float forestRel, int biome);

	private static readonly System.Func<GenBlockLayers, LCGRandom> s_getRnd = CompiledReflection.InstanceFieldGetter<GenBlockLayers, LCGRandom>("rnd", nonPublic: true);

	private static readonly System.Func<GenBlockLayers, ICoreServerAPI> s_getApi = CompiledReflection.InstanceFieldGetter<GenBlockLayers, ICoreServerAPI>("api", nonPublic: true);

	private static readonly System.Func<GenBlockLayers, int> s_getMapheight = CompiledReflection.InstanceFieldGetter<GenBlockLayers, int>("mapheight", nonPublic: true);

	private static readonly System.Func<GenBlockLayers, object> s_getBlockLayerConfig = CompiledReflection.InstanceFieldGetter<GenBlockLayers, object>("blockLayerConfig", nonPublic: false);

	private static readonly System.Func<GenBlockLayers, SimplexNoise> s_getDistort2dx = CompiledReflection.InstanceFieldGetter<GenBlockLayers, SimplexNoise>("distort2dx", nonPublic: false);

	private static readonly System.Func<GenBlockLayers, SimplexNoise> s_getDistort2dz = CompiledReflection.InstanceFieldGetter<GenBlockLayers, SimplexNoise>("distort2dz", nonPublic: false);

	private static readonly System.Func<object, float> s_getTransitionSize = CompiledReflection.ObjectFieldGetter<float>(typeof(GenBlockLayers).GetField("blockLayerConfig", BindingFlags.Instance | BindingFlags.Public)?.FieldType, "blockLayerTransitionSize") ?? ((System.Func<object, float>)((object _) => 0f));

	private static readonly PutLayersDelegate s_putLayers = (PutLayersDelegate)Delegate.CreateDelegate(typeof(PutLayersDelegate), typeof(GenBlockLayers).GetMethod("PutLayers", BindingFlags.Instance | BindingFlags.NonPublic));

	private static readonly GenBeachDelegate s_genBeach = (GenBeachDelegate)Delegate.CreateDelegate(typeof(GenBeachDelegate), typeof(GenBlockLayers).GetMethod("GenBeach", BindingFlags.Instance | BindingFlags.NonPublic));

	private static readonly PlaceTallGrassDelegate s_placeTallGrass = (PlaceTallGrassDelegate)Delegate.CreateDelegate(typeof(PlaceTallGrassDelegate), typeof(GenBlockLayers).GetMethod("PlaceTallGrass", BindingFlags.Instance | BindingFlags.Public));

	[ThreadStatic]
	private static List<SmallStreamMap> ts_smallStreamMaps;

	[ThreadStatic]
	private static List<LargeStreamMap> ts_largeStreamMaps;

	[ThreadStatic]
	private static List<MassiveStreamMap> ts_massiveStreamMaps;

	private const int RiverRaiseSuppressionRadiusBlocks = 10;

	[Obsolete]
	public static bool Prefix(GenBlockLayers __instance, IChunkColumnGenerateRequest request)
	{
		if (WatershedsConfigAccess.InstanceOrNull == null)
		{
			return true;
		}
		OnChunkColumnGenerationCopy(__instance, request);
		return false;
	}

	[Obsolete]
	public static void OnChunkColumnGenerationCopy(GenBlockLayers instance, IChunkColumnGenerateRequest request)
	{
		IServerChunk[] chunks = request.Chunks;
		int chunkX = request.ChunkX;
		int chunkZ = request.ChunkZ;
		List<SmallStreamMap> list = ts_smallStreamMaps ?? (ts_smallStreamMaps = new List<SmallStreamMap>(8));
		List<LargeStreamMap> list2 = ts_largeStreamMaps ?? (ts_largeStreamMaps = new List<LargeStreamMap>(8));
		List<MassiveStreamMap> list3 = ts_massiveStreamMaps ?? (ts_massiveStreamMaps = new List<MassiveStreamMap>(8));
		StreamInfluenceSampling.CollectStreamMapsInfluencingChunk(new SmallChunkMapCoordinate(chunkX, chunkZ), list, list2, list3);
		try
		{
			GenerateBlockLayerColumns(instance, chunks, chunkX, chunkZ, list, list2, list3);
		}
		finally
		{
			TerrainPassStreamMaps.Clear();
			list.Clear();
			list2.Clear();
			list3.Clear();
		}
	}

	[Obsolete]
	private static void GenerateBlockLayerColumns(GenBlockLayers instance, IServerChunk[] chunks, int chunkX, int chunkZ, List<SmallStreamMap> smallStreamMapsForChunk, List<LargeStreamMap> largeStreamMapsForChunk, List<MassiveStreamMap> massiveStreamMapsForChunk)
	{
		LCGRandom lCGRandom = s_getRnd(instance);
		ICoreServerAPI coreServerAPI = s_getApi(instance);
		int num = s_getMapheight(instance);
		object arg = s_getBlockLayerConfig(instance);
		SimplexNoise simplexNoise = s_getDistort2dx(instance);
		SimplexNoise simplexNoise2 = s_getDistort2dz(instance);
		lCGRandom.InitPositionSeed(chunkX, chunkZ);
		IMapChunk mapChunk = chunks[0].MapChunk;
		IMapRegion mapRegion = mapChunk.MapRegion;
		IntDataMap2D climateMap = mapRegion.ClimateMap;
		IntDataMap2D biomeMap = mapRegion.BiomeMap;
		ushort[] rainHeightMap = mapChunk.RainHeightMap;
		ushort[] worldGenTerrainHeightMap = mapChunk.WorldGenTerrainHeightMap;
		int num2 = coreServerAPI.WorldManager.RegionSize / 32;
		int num3 = chunkX % num2;
		int num4 = chunkZ % num2;
		float num5 = (float)climateMap.InnerSize / (float)num2;
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(num3, num4);
		Mapping.RegionMapCorners regionMapCorners = new Mapping.RegionMapCorners(mapRegion.ForestMap, num2, chunkInRegionCoordinate);
		Mapping.RegionMapCorners regionMapCorners2 = new Mapping.RegionMapCorners(mapRegion.BeachMap, num2, chunkInRegionCoordinate);
		Mapping.RegionMapCorners regionMapCorners3 = SampleCoastalLowlandCorners(coreServerAPI, chunkX, chunkZ, num2, chunkInRegionCoordinate);
		ushort[] riverDistances = (WatershedsMod.IsRiversLoaded ? mapChunk.GetModdata<ushort[]>("riverDistance") : null);
		float num6 = s_getTransitionSize(arg);
		BlockPos blockPos = new BlockPos(0);
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				blockPos.Set(chunkX * 32 + i, 1, chunkZ * 32 + j);
				int biome = 0;
				if (biomeMap != null)
				{
					float num7 = (float)biomeMap.InnerSize / (float)num2;
					biome = biomeMap.GetUnpaddedInt((int)((float)num3 * num7 + (float)i / 32f * num7), (int)((float)num4 * num7 + (float)j / 32f * num7));
				}
				double num8 = simplexNoise.Noise(blockPos.X, blockPos.Z);
				double num9 = simplexNoise2.Noise(blockPos.X, blockPos.Z);
				int num10 = (int)(num8 / 5.0);
				double posRand = ((double)GameMath.MurmurHash3(blockPos.X, 1, blockPos.Z) / 2147483647.0 + 1.0) * (double)num6;
				int num11 = j * 32 + i;
				if (num11 < 0 || num11 >= rainHeightMap.Length || num11 >= worldGenTerrainHeightMap.Length)
				{
					coreServerAPI.Logger.Error($"[Watersheds] Array bounds violation: index {num11} out of range [0, {rainHeightMap.Length})");
					continue;
				}
				int num12 = rainHeightMap[num11];
				if (num12 >= num)
				{
					continue;
				}
				int unpaddedColorLerped = climateMap.GetUnpaddedColorLerped((float)num3 * num5 + num5 * ((float)i + (float)num8) / 32f, (float)num4 * num5 + num5 * ((float)j + (float)num9) / 32f);
				int unscaledTemp = (unpaddedColorLerped >> 16) & 0xFF;
				float scaledAdjustedTemperatureFloat = Climate.GetScaledAdjustedTemperatureFloat(unscaledTemp, num12 - WatershedsMod.SeaLevel + num10);
				float tempRel = (float)Climate.GetAdjustedTemperature(unscaledTemp, num12 - WatershedsMod.SeaLevel + num10) / 255f;
				float rainRel = (float)Climate.GetRainFall((unpaddedColorLerped >> 8) & 0xFF, num12 + num10) / 255f;
				float forestRel = GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)i / 32f, (float)j / 32f) / 255f;
				int num13 = num12;
				int num14 = worldGenTerrainHeightMap[num11];
				int blockIdUnsafe = chunks[num14 / 32].Data.GetBlockIdUnsafe(Mapping.ChunkIndex3d(i, num14 % 32, j));
				Block block = coreServerAPI.World.Blocks[blockIdUnsafe];
				EnumBlockMaterial blockMaterial = block.BlockMaterial;
				if ((blockMaterial != EnumBlockMaterial.Stone && blockMaterial != EnumBlockMaterial.Water) || 1 == 0)
				{
					continue;
				}
				WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(blockPos.X, blockPos.Z);
				StrongestStreamInfluence streamInfluence = default;
				streamInfluence.ConsiderStreamMaps(smallStreamMapsForChunk, worldCoordinate);
				streamInfluence.ConsiderStreamMaps(largeStreamMapsForChunk, worldCoordinate);
				streamInfluence.ConsiderStreamMaps(massiveStreamMapsForChunk, worldCoordinate);
				if (!WatershedsMod.IsSeaLevelRiseEffectDisabled && num14 < WatershedsMod.SeaLevel)
				{
					RaiseAridTerrainTowardSeaLevel(chunks, i, j, num11, worldGenTerrainHeightMap, riverDistances, rainRel, num14, blockIdUnsafe, in streamInfluence);
				}
				blockPos.Y = num12;
				int posyoffs = (int)(simplexNoise.Noise(0.0 - (double)blockPos.X, 0.0 - (double)blockPos.Z) / 4.0);
				GenBlockLayersLoadBlockLayersPatch.CurrentCoastalLowlandValue = GameMath.BiLerp(regionMapCorners3.UpLeft, regionMapCorners3.UpRight, regionMapCorners3.BotLeft, regionMapCorners3.BotRight, (float)i / 32f, (float)j / 32f);
				num12 = s_putLayers(instance, posRand, i, j, posyoffs, blockPos, chunks, rainRel, scaledAdjustedTemperatureFloat, unscaledTemp, rainHeightMap, biome);
				if (num13 == WatershedsMod.SeaLevel - 1)
				{
					float beachRel = GameMath.BiLerp(regionMapCorners2.UpLeft, regionMapCorners2.UpRight, regionMapCorners2.BotLeft, regionMapCorners2.BotRight, (float)i / 32f, (float)j / 32f) / 255f;
					s_genBeach(instance, i, num13, j, chunks, rainRel, scaledAdjustedTemperatureFloat, beachRel, blockIdUnsafe);
				}
				if (!(streamInfluence.BedAlpha > 0f))
				{
					s_placeTallGrass(instance, i, num13, j, chunks, rainRel, tempRel, scaledAdjustedTemperatureFloat, forestRel, biome);
				}
				int num15 = 0;
				while (num12 >= WatershedsMod.SeaLevel - 1)
				{
					int index3d = Mapping.ChunkIndex3d(i, num12 % 32, j);
					if (chunks[num12 / 32].Data.GetBlockIdUnsafe(index3d) == 0)
					{
						num15++;
					}
					else
					{
						if (num15 >= 8)
						{
							break;
						}
						num15 = 0;
					}
					num12--;
				}
			}
		}
	}

	private static Mapping.RegionMapCorners SampleCoastalLowlandCorners(ICoreServerAPI api, int chunkX, int chunkZ, int regionChunkSize, MapCoordinate chunkInRegionCoordinate)
	{
		if (!WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED || WatershedsMod.Instance?.CoastalGenerator == null)
		{
			return default;
		}
		MapCoordinate regionCoordinate = new MapCoordinate(chunkX / regionChunkSize, chunkZ / regionChunkSize);
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, api.WorldManager.RegionSize, WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS, TerraGenConfig.oceanMapScale, WatershedsMod.Instance.CoastalGenerator, "coastal");
		return new Mapping.RegionMapCorners(regionMap, regionChunkSize, chunkInRegionCoordinate);
	}

	private static void RaiseAridTerrainTowardSeaLevel(IServerChunk[] chunks, int x, int z, int columnIndex, ushort[] worldGenTerrainHeightMap, ushort[] riverDistances, float rainRel, int rockySurfaceY, int rockblockID, in StrongestStreamInfluence streamInfluence)
	{
		float num = Math.Max(0f, (0.5f - rainRel) * 40f);
		num *= RiverProximityRaiseSuppression(riverDistances, columnIndex);
		int num2 = (int)Math.Min(num, WatershedsMod.SeaLevel - rockySurfaceY);
		float bedAlpha = streamInfluence.BedAlpha;
		num2 = (int)((float)num2 * (1f - bedAlpha));
		int val = worldGenTerrainHeightMap[columnIndex];
		worldGenTerrainHeightMap[columnIndex] = (ushort)Math.Max(rockySurfaceY + num2 - 1, val);
		while (num2-- > 0)
		{
			int index3d = Mapping.ChunkIndex3d(x, rockySurfaceY % 32, z);
			IChunkBlocks data = chunks[rockySurfaceY / 32].Data;
			data.SetBlockUnsafe(index3d, rockblockID);
			data.SetFluid(index3d, 0);
			rockySurfaceY++;
		}
	}

	private static float RiverProximityRaiseSuppression(ushort[] riverDistances, int columnIndex)
	{
		if (riverDistances == null)
		{
			return 1f;
		}
		ushort num = riverDistances[columnIndex];
		if (num == 0)
		{
			return 0f;
		}
		if (num <= 10)
		{
			return (float)(int)num / 10f;
		}
		return 1f;
	}
}
