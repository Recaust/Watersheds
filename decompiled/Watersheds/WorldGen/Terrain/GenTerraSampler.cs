using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Terrain.Erosion;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

namespace Watersheds.WorldGen.Terrain;

public class GenTerraSampler(ICoreServerAPI api, WatershedsGenTerra genTerra)
{
	private readonly ICoreServerAPI api = api;

	private readonly WatershedsGenTerra genTerra = genTerra;

	internal readonly BoundedLruDictionary<(int chunkX, int chunkZ, TerrainChunkSize scale, bool ignoreRivers), MultiResolutionSlopeResult> SlopeCellCache = new BoundedLruDictionary<(int, int, TerrainChunkSize, bool), MultiResolutionSlopeResult>(16384);

	public int SampleTerrainHeight(int worldX, int worldZ)
	{
		SmallChunkMapCoordinate chunkCoordinate = new WorldMapCoordinate(worldX, worldZ).ToSmallChunkCoordinate();
		TerrainGenerationLib.TerrainGenerationContext context = CreateContextForChunk(chunkCoordinate, includeClimate: true);
		return SampleHeightWithContextCore(worldX, worldZ, chunkCoordinate, context, WatershedsMod.SeaLevel);
	}

	public PreWatershedsHeightSamples SamplePreWatershedsChunkHeights(SmallChunkMapCoordinate currentChunkCoordinate)
	{
		Dictionary<MapCoordinate, int> dictionary = new Dictionary<MapCoordinate, int>();
		int num = genTerra.MapSizeY;
		int num2 = 0;
		MapCoordinate lowestHeightPoint = new MapCoordinate(0, 0);
		TerrainGenerationLib.TerrainGenerationContext context = CreateContextForChunk(currentChunkCoordinate, includeClimate: true);
		(int, int)[] coordinatesToSample = GetCoordinatesToSample(WatershedsConfigAccess.TERRAIN_SAMPLES_PER_CHUNK, api.WorldManager.Seed, currentChunkCoordinate);
		WorldMapCoordinate[] array = new WorldMapCoordinate[coordinatesToSample.Length];
		for (int i = 0; i < coordinatesToSample.Length; i++)
		{
			array[i] = new WorldMapCoordinate(currentChunkCoordinate.X * 32 + coordinatesToSample[i].Item1, currentChunkCoordinate.Z * 32 + coordinatesToSample[i].Item2);
		}
		TerrainGenerationLib.VectorXZ[] array2 = new TerrainGenerationLib.VectorXZ[coordinatesToSample.Length];
		TerrainGenerationLib.ComputeBaseDistortionBatch(array, genTerra.Distort2dx, genTerra.Distort2dz, array2);
		for (int j = 0; j < coordinatesToSample.Length; j++)
		{
			WorldMapCoordinate worldMapCoordinate = array[j];
			int num3 = SampleHeightWithContextCore(worldMapCoordinate.X, worldMapCoordinate.Z, currentChunkCoordinate, context, WatershedsMod.SeaLevel, ignoreRivers: false, array2[j]);
			MapCoordinate mapCoordinate = new MapCoordinate(worldMapCoordinate.X, worldMapCoordinate.Z);
			dictionary.Add(mapCoordinate, num3);
			if (num > num3)
			{
				num = num3;
				lowestHeightPoint = mapCoordinate;
			}
			if (num2 < num3)
			{
				num2 = num3;
			}
		}
		int medianHeight = SmallSlopeSampleStage.MedianHeight(dictionary.Values);
		int heightRange = SmallSlopeSampleStage.SeaFloorClampedHeightRange(num, num2);
		float roughnessRMSE = TerrainRoughnessCalculator.CalculateRoughnessRMSE(dictionary);
		bool isTerrainRough = TerrainRoughnessCalculator.IsTerrainTooRough(roughnessRMSE, WatershedsConfigAccess.SMALL_CHUNK_ROUGHNESS_THRESHOLD);
		return new PreWatershedsHeightSamples(dictionary, medianHeight, heightRange, roughnessRMSE, isTerrainRough, lowestHeightPoint);
	}

	public Dictionary<MapCoordinate, int> ApplyErosionToHeights(Dictionary<MapCoordinate, int> preErosionHeights)
	{
		return ApplyErosionToHeights(preErosionHeights, (MapCoordinate position) => (WorldX: position.X, WorldZ: position.Z));
	}

	public Dictionary<SamplePosition, int> ApplyErosionToHeights(Dictionary<SamplePosition, int> preErosionHeights)
	{
		return ApplyErosionToHeights(preErosionHeights, (SamplePosition position) => (WorldX: position.WorldX, WorldZ: position.WorldZ));
	}

	private Dictionary<TPosition, int> ApplyErosionToHeights<TPosition>(Dictionary<TPosition, int> preErosionHeights, Func<TPosition, (int WorldX, int WorldZ)> getWorldCoordinate)
	{
		if (!WatershedsConfigAccess.EROSION_ENABLED)
		{
			return preErosionHeights;
		}
		float valleyAltitude = WatershedsMod.SeaLevel;
		float peakAltitude = genTerra.MapSizeY;
		int seed = api.World.Seed;
		ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> slopeCache = new ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult>();
		Dictionary<SmallChunkMapCoordinate, List<KeyValuePair<TPosition, int>>> dictionary = GroupByChunk(preErosionHeights, getWorldCoordinate);
		Dictionary<TPosition, int> dictionary2 = new Dictionary<TPosition, int>(preErosionHeights.Count);
		foreach (KeyValuePair<SmallChunkMapCoordinate, List<KeyValuePair<TPosition, int>>> item3 in dictionary)
		{
			SmallChunkMapCoordinate key = item3.Key;
			TerrainGenerationLib.TerrainGenerationContext context = CreateContextForChunk(key);
			foreach (KeyValuePair<TPosition, int> item4 in item3.Value)
			{
				(int, int) tuple = getWorldCoordinate(item4.Key);
				int item = tuple.Item1;
				int item2 = tuple.Item2;
				float erodableLandformWeight = GetErodableLandformWeight(item, item2, key, context);
				if (erodableLandformWeight <= 0f)
				{
					dictionary2[item4.Key] = item4.Value;
					continue;
				}
				MultiResolutionSlopeResult multiResolutionSlopeResult = MultiResolutionSlopeCalculator.CalculateInterpolatedSlope(item, item2, WatershedsConfigAccess.EROSION_SLOPE_RESOLUTION, this, seed, slopeCache, ignoreRivers: true);
				Vec2d vec2d = Mapping.SlopeToCardinalVector(multiResolutionSlopeResult.Slope);
				RidgeGullyErosionFilter.ErosionResult erosionResult = RidgeGullyErosionFilter.Evaluate(item, item2, multiResolutionSlopeResult.Slope.Height, valleyAltitude, peakAltitude, (float)vec2d.X, (float)vec2d.Y);
				float riverLerp = TerrainGenerationLib.GetRiverTerrainInfluenceAt(item, item2).RiverLerp;
				float x = (erosionResult.AbsoluteHeight - (float)item4.Value) * WatershedsConfigAccess.EROSION_STRENGTH * erodableLandformWeight * riverLerp;
				dictionary2[item4.Key] = item4.Value + (int)MathF.Round(x);
			}
		}
		return dictionary2;
	}

	private static float GetErodableLandformWeight(int worldX, int worldZ, SmallChunkMapCoordinate chunkCoordinate, TerrainGenerationLib.TerrainGenerationContext context)
	{
		int num = worldX - chunkCoordinate.X * 32;
		int num2 = worldZ - chunkCoordinate.Z * 32;
		float x = context.RegionMapChunkStartCoordinate.X + (float)num * context.ChunkPixelSize * context.ChunkBlockDelta;
		float z = context.RegionMapChunkStartCoordinate.Z + (float)num2 * context.ChunkPixelSize * context.ChunkBlockDelta;
		return TerrainGenerationLib.SumErodableLandformWeightsAt(context.LandLerpMap, x, z);
	}

	internal static (int localX, int localZ)[] GetCoordinatesToSample(int samplesPerChunkSlope, int seed, SmallChunkMapCoordinate chunkCoordinate)
	{
		double num = 24.156085319894167;
		double num2 = 18.234889311937703;
		Random random = new Random(seed + chunkCoordinate.X + chunkCoordinate.Z);
		int num3 = random.Next(0, 31);
		(int, int)[] array = new (int, int)[samplesPerChunkSlope];
		for (int i = 0; i < samplesPerChunkSlope; i++)
		{
			int num4 = 1 + num3 + i;
			int item = (int)(16.0 + num * (double)num4) % 32;
			int item2 = (int)(16.0 + num2 * (double)num4) % 32;
			array[i] = (item, item2);
		}
		return array;
	}

	public Dictionary<SamplePosition, int> SampleTerrainHeightsBatch(IEnumerable<SamplePosition> samplePositions)
	{
		return SampleTerrainHeightsBatch(samplePositions, (SamplePosition position) => (WorldX: position.WorldX, WorldZ: position.WorldZ), ignoreRivers: false);
	}

	public Dictionary<(int worldX, int worldZ), int> SampleTerrainHeightsBatch(IEnumerable<(int worldX, int worldZ)> worldCoordinates, bool ignoreRivers = false)
	{
		return SampleTerrainHeightsBatch(worldCoordinates, ((int worldX, int worldZ) position) => ((int WorldX, int WorldZ))position, ignoreRivers);
	}

	private Dictionary<TPosition, int> SampleTerrainHeightsBatch<TPosition>(IEnumerable<TPosition> samplePositions, Func<TPosition, (int WorldX, int WorldZ)> getWorldCoordinate, bool ignoreRivers)
	{
		Dictionary<TPosition, int> dictionary = new Dictionary<TPosition, int>();
		Dictionary<SmallChunkMapCoordinate, List<TPosition>> dictionary2 = new Dictionary<SmallChunkMapCoordinate, List<TPosition>>();
		foreach (TPosition samplePosition in samplePositions)
		{
			(int, int) tuple = getWorldCoordinate(samplePosition);
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			SmallChunkMapCoordinate key = new WorldMapCoordinate(item, item2).ToSmallChunkCoordinate();
			if (!dictionary2.TryGetValue(key, out var value))
			{
				value = (dictionary2[key] = new List<TPosition>());
			}
			value.Add(samplePosition);
		}
		int seaLevel = WatershedsMod.SeaLevel;
		foreach (KeyValuePair<SmallChunkMapCoordinate, List<TPosition>> item3 in dictionary2)
		{
			SmallChunkMapCoordinate key2 = item3.Key;
			List<TPosition> value2 = item3.Value;
			TerrainGenerationLib.TerrainGenerationContext context = CreateContextForChunk(key2, includeClimate: true);
			WorldMapCoordinate[] array = new WorldMapCoordinate[value2.Count];
			for (int i = 0; i < value2.Count; i++)
			{
				var (x, z) = getWorldCoordinate(value2[i]);
				array[i] = new WorldMapCoordinate(x, z);
			}
			TerrainGenerationLib.VectorXZ[] array2 = new TerrainGenerationLib.VectorXZ[value2.Count];
			TerrainGenerationLib.ComputeBaseDistortionBatch(array, genTerra.Distort2dx, genTerra.Distort2dz, array2);
			for (int j = 0; j < value2.Count; j++)
			{
				dictionary[value2[j]] = SampleHeightWithContext(array[j].X, array[j].Z, key2, context, seaLevel, ignoreRivers, array2[j]);
			}
		}
		return dictionary;
	}

	private static Dictionary<SmallChunkMapCoordinate, List<KeyValuePair<TPosition, int>>> GroupByChunk<TPosition>(Dictionary<TPosition, int> heightsByPosition, Func<TPosition, (int WorldX, int WorldZ)> getWorldCoordinate)
	{
		Dictionary<SmallChunkMapCoordinate, List<KeyValuePair<TPosition, int>>> dictionary = new Dictionary<SmallChunkMapCoordinate, List<KeyValuePair<TPosition, int>>>();
		foreach (KeyValuePair<TPosition, int> item3 in heightsByPosition)
		{
			(int, int) tuple = getWorldCoordinate(item3.Key);
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			SmallChunkMapCoordinate key = new WorldMapCoordinate(item, item2).ToSmallChunkCoordinate();
			if (!dictionary.TryGetValue(key, out var value))
			{
				value = (dictionary[key] = new List<KeyValuePair<TPosition, int>>());
			}
			value.Add(item3);
		}
		return dictionary;
	}

	private TerrainGenerationLib.TerrainGenerationContext CreateContextForChunk(SmallChunkMapCoordinate chunkCoordinate, bool includeClimate = false)
	{
		return TerrainGenerationLib.CreateTerrainGenerationContext(chunkCoordinate, genTerra.RegionChunkSize, genTerra.RegionSize, genTerra.LandformMapByRegion, genTerra.RegionMapSize, genTerra.landforms, genTerra.NumberOfOctaves, 32, includeClimate);
	}

	private int SampleHeightWithContext(int worldX, int worldZ, SmallChunkMapCoordinate chunkCoordinate, TerrainGenerationLib.TerrainGenerationContext context, int seaLevel, bool ignoreRivers = false, TerrainGenerationLib.VectorXZ? baseDistortion = null)
	{
		return SampleHeightWithContextCore(worldX, worldZ, chunkCoordinate, context, seaLevel, ignoreRivers, baseDistortion);
	}

	private int SampleHeightWithContextCore(int worldX, int worldZ, SmallChunkMapCoordinate chunkCoordinate, TerrainGenerationLib.TerrainGenerationContext context, int seaLevel, bool ignoreRivers = false, TerrainGenerationLib.VectorXZ? baseDistortion = null)
	{
		int x = worldX - chunkCoordinate.X * 32;
		int z = worldZ - chunkCoordinate.Z * 32;
		MapCoordinate mapCoordinate = new MapCoordinate(x, z);
		WorldMapCoordinate worldMapCoordinate = new WorldMapCoordinate(worldX, worldZ);
		TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample = genTerra.SampleTerrainOctavesForColumn(mapCoordinate, context.TerrainOctaves);
		TerrainGenerationLib.VectorXZ terrainDistortion;
		float num2;
		float num;
		if (baseDistortion.HasValue)
		{
			(terrainDistortion, num, num2) = genTerra.CreateDistortionEffectsForColumn(baseDistortion.Value, worldMapCoordinate, mapCoordinate, context.UpheavalMapCorners, context.OceanMapCorners);
		}
		else
		{
			(terrainDistortion, num, num2) = genTerra.CreateDistortionEffectsForColumn(worldMapCoordinate, mapCoordinate, context.UpheavalMapCorners, context.OceanMapCorners);
		}
		float coastalOpacity = TerrainGenerationLib.GetCoastalOpacity(context.CoastalMapCorners, mapCoordinate, 32);
		coastalOpacity = StoryStructureCoastalOverride.GetOverriddenCoastalOpacity(worldMapCoordinate.X, worldMapCoordinate.Z, coastalOpacity);
		float coastalDistortion = TerrainGenerationLib.CalcCoastalErosionSlopeDistortion(coastalOpacity);
		coastalDistortion = TerrainGenerationLib.FadeCoastalDistortionByLandformBlacklist(coastalDistortion, context, mapCoordinate);
		num += coastalDistortion;
		RiverTerrainInfluence riverTerrainInfluenceAt = TerrainGenerationLib.GetRiverTerrainInfluenceAt(worldX, worldZ, ignoreRivers);
		num = TerrainGenerationLib.ReduceUpheavalInRiverValleys(num, riverTerrainInfluenceAt.RiverLerp, num2 + coastalDistortion);
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise = genTerra.CreateColumnNoise(terrainOctavesSample, worldMapCoordinate, terrainDistortion);
		int baseHeight = TerrainGenerationLib.CalculateColumnHeight(mapCoordinate, context, genTerra.landforms, columnNoise, num, genTerra.MapSizeY, 0f, 0f, riverTerrainInfluenceAt.RiverLerp, ignoreRivers ? null : RiversCompatibility.RiverTerrainYThresholds, coastalDistortion);
		return TerrainGenerationLib.ApplySeaLevelRiseAdjustmentWithClimate(mapCoordinate, context, 32, baseHeight, worldMapCoordinate, genTerra.Distort2dx, genTerra.Distort2dz, seaLevel);
	}
}
