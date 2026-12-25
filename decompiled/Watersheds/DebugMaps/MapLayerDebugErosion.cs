using System;
using System.Collections.Concurrent;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.Terrain.Erosion;

namespace Watersheds.DebugMaps;

public class MapLayerDebugErosion(long seed, ICoreServerAPI api, GenTerraSampler terrainSampler, ErosionDebugMode mode) : MapLayerBase(seed)
{
	private readonly ICoreServerAPI api = api;

	private readonly GenTerraSampler terrainSampler = terrainSampler;

	private readonly ErosionDebugMode mode = mode;

	public override int[] GenLayer(int xCoordinate, int zCoordinate, int mapSizeX, int mapSizeZ)
	{
		int[] array = new int[mapSizeX * mapSizeZ];
		int num = mapSizeX / 2;
		int num2 = mapSizeZ / 2;
		int num3 = xCoordinate - num;
		int num4 = zCoordinate - num2;
		int seaLevel = WatershedsMod.SeaLevel;
		float num5 = seaLevel;
		float num6 = api.WorldManager.MapSizeY;
		ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> slopeCache = new ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult>();
		bool flag = mode != ErosionDebugMode.RidgeMap;
		int seed = api.World.Seed;
		for (int i = 0; i < mapSizeZ; i++)
		{
			for (int j = 0; j < mapSizeX; j++)
			{
				int num7 = num3 + j;
				int num8 = num4 + i;
				int terrainHeight = (flag ? terrainSampler.SampleTerrainHeight(num7, num8) : 0);
				MultiResolutionSlopeResult multiResolutionSlopeResult = MultiResolutionSlopeCalculator.CalculateInterpolatedSlope(num7, num8, WatershedsConfigAccess.EROSION_SLOPE_RESOLUTION, terrainSampler, seed, slopeCache, ignoreRivers: true);
				Vec2d vec2d = Mapping.SlopeToCardinalVector(multiResolutionSlopeResult.Slope);
				RidgeGullyErosionFilter.ErosionResult erosionResult = RidgeGullyErosionFilter.Evaluate(num7, num8, multiResolutionSlopeResult.Slope.Height, num5, num6, (float)vec2d.X, (float)vec2d.Y);
				float num9 = num6 - num5;
				float heightOffset = ((!(num9 > 0.001f)) ? 0f : ((erosionResult.AbsoluteHeight - (float)multiResolutionSlopeResult.Slope.Height) / num9 * 0.1f));
				array[i * mapSizeX + j] = mode switch
				{
					ErosionDebugMode.HeightDisplacement => HeightDisplacementToColor(heightOffset, terrainHeight, seaLevel, num6), 
					ErosionDebugMode.RidgeMap => RidgeMapToColor(erosionResult.RidgeMap), 
					ErosionDebugMode.Combined => CombinedToColor(heightOffset, erosionResult.RidgeMap, terrainHeight, seaLevel, num6), 
					_ => 0, 
				};
			}
		}
		return array;
	}

	private static int HeightDisplacementToColor(float heightOffset, int terrainHeight, int seaLevel, float peakAltitude)
	{
		if (terrainHeight < seaLevel - 1)
		{
			return -14798186;
		}
		float num = Math.Clamp((float)(terrainHeight - seaLevel) / (peakAltitude - (float)seaLevel), 0f, 1f);
		int num2 = (int)(80f + num * 120f);
		float num3 = Math.Clamp(heightOffset * 10f, -1f, 1f);
		float num4 = (num3 + 1f) * 0.5f;
		int value = (int)((float)num2 * (0.3f + num4 * 0.7f));
		int value2 = (int)((float)num2 * (0.3f + num4 * 0.6f));
		int value3 = (int)((float)num2 * (0.8f - num4 * 0.4f));
		return -16777216 | (Math.Clamp(value, 0, 255) << 16) | (Math.Clamp(value2, 0, 255) << 8) | Math.Clamp(value3, 0, 255);
	}

	private static int RidgeMapToColor(float ridgeMap)
	{
		float num = Math.Clamp(ridgeMap * 3f, -1f, 1f);
		float num2 = (num + 1f) * 0.5f;
		int value;
		int value2;
		int value3;
		if (num2 < 0.5f)
		{
			float num3 = num2 / 0.5f;
			value = (int)(20f + num3 * 100f);
			value2 = (int)(30f + num3 * 100f);
			value3 = (int)(120f + num3 * 20f);
		}
		else
		{
			float num4 = (num2 - 0.5f) / 0.5f;
			value = (int)(120f + num4 * 115f);
			value2 = (int)(130f + num4 * 90f);
			value3 = (int)(140f - num4 * 60f);
		}
		return -16777216 | (Math.Clamp(value, 0, 255) << 16) | (Math.Clamp(value2, 0, 255) << 8) | Math.Clamp(value3, 0, 255);
	}

	private static int CombinedToColor(float heightOffset, float ridgeMap, int terrainHeight, int seaLevel, float peakAltitude)
	{
		if (terrainHeight < seaLevel - 1)
		{
			return -14798186;
		}
		float num = Math.Clamp((float)(terrainHeight - seaLevel) / (peakAltitude - (float)seaLevel), 0f, 1f);
		int num2 = (int)(60f + num * 140f);
		int num3 = (int)(100f + num * 60f);
		int num4 = (int)(40f + num * 40f);
		float num5 = Math.Clamp(1f + heightOffset * 12f, 0.6f, 1.4f);
		num2 = (int)((float)num2 * num5);
		num3 = (int)((float)num3 * num5);
		num4 = (int)((float)num4 * num5);
		float num6 = ridgeMap * 3f;
		if (num6 < -0.2f)
		{
			float num7 = Math.Clamp((0f - num6 - 0.2f) / 0.8f, 0f, 1f);
			num2 = (int)((float)num2 * (1f - num7 * 0.5f));
			num3 = (int)((float)num3 * (1f - num7 * 0.3f));
			num4 = Math.Min(255, num4 + (int)(num7 * 100f));
		}
		return -16777216 | (Math.Clamp(num2, 0, 255) << 16) | (Math.Clamp(num3, 0, 255) << 8) | Math.Clamp(num4, 0, 255);
	}
}
