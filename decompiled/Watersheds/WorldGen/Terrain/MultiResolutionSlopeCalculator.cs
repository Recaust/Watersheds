using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Vintagestory.API.MathTools;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

namespace Watersheds.WorldGen.Terrain;

public static class MultiResolutionSlopeCalculator
{
	private const double PSEUDORANDOM_RATIO = 1.324717957244746;

	public static MultiResolutionSlopeResult CalculateSlope(int worldX, int worldZ, TerrainChunkSize scale, GenTerraSampler terrainSampler, int worldSeed, bool ignoreRivers = false)
	{
		int num = (int)Math.Floor((double)worldX / (double)scale);
		int num2 = (int)Math.Floor((double)worldZ / (double)scale);
		int num3 = num * (int)scale;
		int num4 = num2 * (int)scale;
		int sampleCount = GetSampleCount(scale);
		List<(int, int)> worldCoordinates = GenerateSamplePositions(num3, num4, (int)scale, sampleCount, worldSeed, num, num2);
		Dictionary<(int, int), int> dictionary = terrainSampler.SampleTerrainHeightsBatch(worldCoordinates, ignoreRivers);
		Dictionary<MapCoordinate, int> dictionary2 = new Dictionary<MapCoordinate, int>(dictionary.Count);
		int num5 = int.MaxValue;
		int num6 = int.MinValue;
		foreach (KeyValuePair<(int, int), int> item in dictionary)
		{
			MapCoordinate key = new MapCoordinate(item.Key.Item1, item.Key.Item2);
			dictionary2[key] = item.Value;
			if (item.Value < num5)
			{
				num5 = item.Value;
			}
			if (item.Value > num6)
			{
				num6 = item.Value;
			}
		}
		int num7 = SmallSlopeSampleStage.MedianHeight(dictionary2.Values);
		int heightRange = num6 - num5;
		int x = num3 + (int)scale / 2;
		int z = num4 + (int)scale / 2;
		Vec3i centreOriginVec = new Vec3i(x, num7, z);
		Vec2d cardinalVector = SmallSlopeSampleStage.HeightSamplesToCardinalSlopeVector(dictionary2, centreOriginVec);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		Slope slope = new Slope(polarVector.Length, polarVector.Angle, num7);
		return new MultiResolutionSlopeResult(slope, heightRange, sampleCount);
	}

	public static MultiResolutionSlopeResult CalculateInterpolatedSlope(int worldX, int worldZ, TerrainChunkSize scale, GenTerraSampler terrainSampler, int worldSeed, ConcurrentDictionary<(int chunkX, int chunkZ, TerrainChunkSize scale), MultiResolutionSlopeResult> slopeCache = null, bool ignoreRivers = false)
	{
		double num = (double)scale / 2.0;
		double num2 = (double)worldX - num;
		double num3 = (double)worldZ - num;
		int num4 = (int)Math.Floor(num2 / (double)scale);
		int num5 = (int)Math.Floor(num3 / (double)scale);
		double num6 = (num2 - (double)(num4 * (int)scale)) / (double)scale;
		double num7 = (num3 - (double)(num5 * (int)scale)) / (double)scale;
		MultiResolutionSlopeResult orCalculateChunkSlope = GetOrCalculateChunkSlope(num4, num5, scale, terrainSampler, worldSeed, slopeCache, ignoreRivers);
		MultiResolutionSlopeResult orCalculateChunkSlope2 = GetOrCalculateChunkSlope(num4 + 1, num5, scale, terrainSampler, worldSeed, slopeCache, ignoreRivers);
		MultiResolutionSlopeResult orCalculateChunkSlope3 = GetOrCalculateChunkSlope(num4, num5 + 1, scale, terrainSampler, worldSeed, slopeCache, ignoreRivers);
		MultiResolutionSlopeResult orCalculateChunkSlope4 = GetOrCalculateChunkSlope(num4 + 1, num5 + 1, scale, terrainSampler, worldSeed, slopeCache, ignoreRivers);
		double num8 = (1.0 - num6) * (1.0 - num7);
		double num9 = num6 * (1.0 - num7);
		double num10 = (1.0 - num6) * num7;
		double num11 = num6 * num7;
		Vec2d vec2d = Mapping.SlopeToCardinalVector(orCalculateChunkSlope.Slope);
		Vec2d vec2d2 = Mapping.SlopeToCardinalVector(orCalculateChunkSlope2.Slope);
		Vec2d vec2d3 = Mapping.SlopeToCardinalVector(orCalculateChunkSlope3.Slope);
		Vec2d vec2d4 = Mapping.SlopeToCardinalVector(orCalculateChunkSlope4.Slope);
		Vec2d cardinalVector = new Vec2d(vec2d.X * num8 + vec2d2.X * num9 + vec2d3.X * num10 + vec2d4.X * num11, vec2d.Y * num8 + vec2d2.Y * num9 + vec2d3.Y * num10 + vec2d4.Y * num11);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		int height = (int)Math.Round((double)orCalculateChunkSlope.Slope.Height * num8 + (double)orCalculateChunkSlope2.Slope.Height * num9 + (double)orCalculateChunkSlope3.Slope.Height * num10 + (double)orCalculateChunkSlope4.Slope.Height * num11);
		int heightRange = (int)Math.Round((double)orCalculateChunkSlope.HeightRange * num8 + (double)orCalculateChunkSlope2.HeightRange * num9 + (double)orCalculateChunkSlope3.HeightRange * num10 + (double)orCalculateChunkSlope4.HeightRange * num11);
		Slope slope = new Slope(polarVector.Length, polarVector.Angle, height);
		return new MultiResolutionSlopeResult(slope, heightRange, orCalculateChunkSlope.SampleCount);
	}

	private static MultiResolutionSlopeResult GetOrCalculateChunkSlope(int chunkX, int chunkZ, TerrainChunkSize scale, GenTerraSampler terrainSampler, int worldSeed, ConcurrentDictionary<(int chunkX, int chunkZ, TerrainChunkSize scale), MultiResolutionSlopeResult> slopeCache, bool ignoreRivers = false)
	{
		if (slopeCache != null && slopeCache.TryGetValue((chunkX, chunkZ, scale), out var value))
		{
			return value;
		}
		bool flag = terrainSampler != null;
		(int, int, TerrainChunkSize, bool) key = (chunkX, chunkZ, scale, ignoreRivers);
		if (flag && terrainSampler.SlopeCellCache.TryGetValue(key, out var value2))
		{
			slopeCache?.TryAdd((chunkX, chunkZ, scale), value2);
			return value2;
		}
		int worldX = chunkX * (int)scale + (int)scale / 2;
		int worldZ = chunkZ * (int)scale + (int)scale / 2;
		MultiResolutionSlopeResult multiResolutionSlopeResult = CalculateSlope(worldX, worldZ, scale, terrainSampler, worldSeed, ignoreRivers);
		if (flag)
		{
			terrainSampler.SlopeCellCache.Set(key, multiResolutionSlopeResult);
		}
		slopeCache?.TryAdd((chunkX, chunkZ, scale), multiResolutionSlopeResult);
		return multiResolutionSlopeResult;
	}

	private static int GetSampleCount(TerrainChunkSize scale)
	{
		return scale switch
		{
			TerrainChunkSize._2x2Chunks => 4, 
			TerrainChunkSize._4x4Chunks => 4, 
			TerrainChunkSize._8x8Chunks => 8, 
			TerrainChunkSize._16x16Chunks => 12, 
			TerrainChunkSize._32x32Chunks => 16, 
			TerrainChunkSize._64x64Chunks => 24, 
			_ => 4, 
		};
	}

	private static List<(int worldX, int worldZ)> GenerateSamplePositions(int chunkWorldBaseX, int chunkWorldBaseZ, int chunkSize, int sampleCount, int worldSeed, int chunkX, int chunkZ)
	{
		if (chunkSize <= 4)
		{
			return GenerateGridSamplePositions(chunkWorldBaseX, chunkWorldBaseZ, chunkSize, sampleCount);
		}
		return GeneratePseudoRandomSamplePositions(chunkWorldBaseX, chunkWorldBaseZ, chunkSize, sampleCount, worldSeed, chunkX, chunkZ);
	}

	private static List<(int worldX, int worldZ)> GenerateGridSamplePositions(int chunkWorldBaseX, int chunkWorldBaseZ, int regionSize, int sampleCount)
	{
		List<(int, int)> list = new List<(int, int)>(sampleCount);
		if (regionSize == 2)
		{
			for (int i = 0; i < 2; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					list.Add((chunkWorldBaseX + i, chunkWorldBaseZ + j));
				}
			}
			return list;
		}
		int num = regionSize / 2;
		int num2 = num / 2;
		for (int k = 0; k < 2; k++)
		{
			for (int l = 0; l < 2; l++)
			{
				list.Add((chunkWorldBaseX + num2 + k * num, chunkWorldBaseZ + num2 + l * num));
			}
		}
		return list;
	}

	private static List<(int worldX, int worldZ)> GeneratePseudoRandomSamplePositions(int chunkWorldBaseX, int chunkWorldBaseZ, int chunkSize, int sampleCount, int worldSeed, int chunkX, int chunkZ)
	{
		double num = (double)chunkSize / 1.324717957244746;
		double num2 = (double)chunkSize / 1.754877666246693;
		int seed = HashCode.Combine(worldSeed, chunkX, chunkZ, chunkSize);
		Random random = new Random(seed);
		int num3 = random.Next(0, chunkSize - 1);
		List<(int, int)> list = new List<(int, int)>(sampleCount);
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>(sampleCount);
		for (int i = 1 + num3; i <= sampleCount + num3; i++)
		{
			int num4 = (int)((double)(chunkSize / 2) + num * (double)i) % chunkSize;
			int num5 = (int)((double)(chunkSize / 2) + num2 * (double)i) % chunkSize;
			if (num4 < 0)
			{
				num4 += chunkSize;
			}
			if (num5 < 0)
			{
				num5 += chunkSize;
			}
			(int, int) item = (chunkWorldBaseX + num4, chunkWorldBaseZ + num5);
			if (hashSet.Add(item))
			{
				list.Add(item);
			}
		}
		return list;
	}
}
