using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Terrain;

public static class TerrainGenerationLib
{
	private sealed class ThreadContextCache
	{
		public readonly Dictionary<(int chunkX, int chunkZ, bool includeClimate), TerrainGenerationContext> Map = new Dictionary<(int, int, bool), TerrainGenerationContext>();

		public readonly Queue<(int chunkX, int chunkZ, bool includeClimate)> InsertionOrder = new Queue<(int, int, bool)>();

		public void Clear()
		{
			Map.Clear();
			InsertionOrder.Clear();
		}
	}

	public struct VectorXZ
	{
		public double X;

		public double Z;

		public static VectorXZ operator *(VectorXZ a, double b)
		{
			return new VectorXZ
			{
				X = a.X * b,
				Z = a.Z * b
			};
		}
	}

	public struct TerrainOctavesSample(double[] lerpedAmplitudes, double[] lerpedThresholds)
	{
		public double[] lerpedAmplitudes = lerpedAmplitudes;

		public double[] lerpedThresholds = lerpedThresholds;
	}

	public readonly ref struct ColumnThresholdSampler(LandformsWorldProperty worldLandforms, int[] landformIndices, float[] landformWeights, int landformWeightCount, float heightDistortion, int mapSizeY, int taperThreshold, double geoUpheavalAmplitude, bool hasRiverInfluence, float riverLerp, float[] riverThresholds, float coastalDistortion, float streamInfluence)
	{
		private readonly LandformVariant[] landformsByIndex = worldLandforms.LandFormsByIndex;

		private readonly int maxThresholdSampleY = MaxThresholdSampleY(mapSizeY);

		public double ThresholdAt(int posY)
		{
			StartSampleDisplacedYThreshold((float)posY + heightDistortion, maxThresholdSampleY, out var yBase, out var ySlide);
			double num = 0.0;
			for (int i = 0; i < landformWeightCount; i++)
			{
				float[] terrainYThresholds = landformsByIndex[landformIndices[i]].TerrainYThresholds;
				float num2 = ContinueSampleDisplacedYThreshold(yBase, ySlide, terrainYThresholds);
				num += (double)(num2 * landformWeights[i]);
			}
			if (hasRiverInfluence)
			{
				StartSampleDisplacedYThreshold((float)posY + heightDistortion - coastalDistortion, maxThresholdSampleY, out var yBase2, out var ySlide2);
				float num3 = ContinueSampleDisplacedYThreshold(yBase2, ySlide2, riverThresholds);
				num = GameMath.Lerp(num3, num, riverLerp);
			}
			double num4 = CalcGeoUpheavalTaper(posY, heightDistortion, taperThreshold, geoUpheavalAmplitude, mapSizeY);
			num4 *= (double)riverLerp;
			num += num4;
			return ApplyStreamThresholdReduction(num, streamInfluence);
		}
	}

	private sealed class LandformMonotonicityCache
	{
		public LandformsWorldProperty Landforms;

		public bool[] MonotoneByIndex;
	}

	public struct TerrainGenerationContext
	{
		public SmallChunkMapCoordinate CurrentChunkCoordinate;

		public MapCoordinate RegionCoordinate;

		public MapCoordinate ChunkInRegionCoordinate;

		public Mapping.MapCoordinateFloat RegionMapChunkStartCoordinate;

		public float ChunkPixelSize;

		public float ChunkBlockDelta;

		public Mapping.RegionMapCorners UpheavalMapCorners;

		public Mapping.RegionMapCorners OceanMapCorners;

		public Mapping.RegionMapCorners CoastalMapCorners;

		public Mapping.RegionMapCorners ClimateMapCorners;

		public LerpedWeightedIndex2DMap LandLerpMap;

		public TerrainOctaves TerrainOctaves;
	}

	private struct DominantStreamSample
	{
		public float StreamInfluence;

		public float LargestHeightDisplacement;

		public float StreamWidthFactor;

		public float BedAlpha;

		public float BankAlpha;

		public float ValleyAlpha;

		private float dominantHeightDisplacement;

		private bool hasDominantStream;

		public void Fold(StreamMapSample sample)
		{
			if (LargestHeightDisplacement < sample.totalHeightDisplacement)
			{
				LargestHeightDisplacement = sample.totalHeightDisplacement;
			}
			if (sample.streamLayer != StreamLayerType.unaffected && (!hasDominantStream || !(sample.totalHeightDisplacement <= dominantHeightDisplacement)))
			{
				hasDominantStream = true;
				dominantHeightDisplacement = sample.totalHeightDisplacement;
				StreamInfluence = sample.streamInfluenceOnTerrain;
				StreamWidthFactor = sample.WidthFactor;
				BedAlpha = sample.bedAlpha;
				BankAlpha = sample.bankAlpha;
				ValleyAlpha = sample.valleyAlpha;
			}
		}
	}

	private static ThreadLocal<ThreadContextCache> contextCache = new ThreadLocal<ThreadContextCache>(() => new ThreadContextCache());

	private const int MaxContextCacheSize = 256;

	public const double terrainDistortionMultiplier = 4.0;

	public const double terrainDistortionThreshold = 40.0;

	public const double geoDistortionMultiplier = 10.0;

	public const double geoDistortionThreshold = 10.0;

	public const double maxDistortionAmount = 190.91883092036784;

	public const int terrainGenOctaves = 9;

	public const int STREAM_INFLUENCE_NUM_OCTAVES_TO_SKIP = 5;

	[ThreadStatic]
	private static float[] _columnWeightsDense;

	[ThreadStatic]
	private static int[] _columnWeightIndicesScratch;

	[ThreadStatic]
	private static float[] _columnWeightValuesScratch;

	private static volatile LandformMonotonicityCache landformMonotonicityCache;

	private static volatile float[] checkedRiverThresholds;

	private static volatile bool riverThresholdsMonotone;

	private static volatile HashSet<int> _erodableLandformIndices = new HashSet<int>();

	private static volatile int[] _erodableLandformIndicesArray = Array.Empty<int>();

	private static volatile HashSet<int> _coastalBlacklistLandformIndices = new HashSet<int>();

	private static volatile int[] _coastalBlacklistLandformIndicesArray = Array.Empty<int>();

	private static volatile int _landformCount;

	[ThreadStatic]
	private static float[] _landformWeightsBuffer;

	public static HashSet<int> ErodableLandformIndices => _erodableLandformIndices;

	public static void ClearContextCache()
	{
		if (contextCache.IsValueCreated)
		{
			contextCache.Value.Clear();
		}
	}

	public static void DisposeContextCache()
	{
		contextCache?.Dispose();
		contextCache = new ThreadLocal<ThreadContextCache>(() => new ThreadContextCache());
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double[] ScaleAdjustedFreqs(double[] vs, float horizontalScale)
	{
		for (int i = 0; i < vs.Length; i++)
		{
			vs[i] /= horizontalScale;
		}
		return vs;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static VectorXZ NewDistortionNoise(WorldMapCoordinate worldCoordinate, SimplexNoise distort2dx, SimplexNoise distort2dz)
	{
		double x = (double)worldCoordinate.X / 400.0;
		double y = (double)worldCoordinate.Z / 400.0;
		WatershedsFairWarpNoise orCreate = WatershedsFairWarpNoise.GetOrCreate(distort2dx, distort2dz);
		double distX;
		double distY;
		if (orCreate != null)
		{
			orCreate.WarpVector(x, y, out distX, out distY);
		}
		else
		{
			SimplexNoise.NoiseFairWarpVector(distort2dx, distort2dz, x, y, out distX, out distY);
		}
		return new VectorXZ
		{
			X = distX,
			Z = distY
		};
	}

	public static void ComputeBaseDistortionBatch(ReadOnlySpan<WorldMapCoordinate> worldCoordinates, SimplexNoise distort2dx, SimplexNoise distort2dz, Span<VectorXZ> baseDistortions)
	{
		WatershedsFairWarpNoise orCreate = WatershedsFairWarpNoise.GetOrCreate(distort2dx, distort2dz);
		if (orCreate == null)
		{
			for (int i = 0; i < worldCoordinates.Length; i++)
			{
				baseDistortions[i] = NewDistortionNoise(worldCoordinates[i], distort2dx, distort2dz);
			}
			return;
		}
		Span<double> span = stackalloc double[64];
		Span<double> span2 = stackalloc double[64];
		Span<double> span3 = stackalloc double[64];
		Span<double> span4 = stackalloc double[64];
		for (int j = 0; j < worldCoordinates.Length; j += 64)
		{
			int num = Math.Min(64, worldCoordinates.Length - j);
			for (int k = 0; k < num; k++)
			{
				span[k] = (double)worldCoordinates[j + k].X / 400.0;
				span2[k] = (double)worldCoordinates[j + k].Z / 400.0;
			}
			orCreate.WarpVectorBatch(span.Slice(0, num), span2.Slice(0, num), span3.Slice(0, num), span4.Slice(0, num));
			for (int l = 0; l < num; l++)
			{
				baseDistortions[j + l] = new VectorXZ
				{
					X = span3[l],
					Z = span4[l]
				};
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int EffectiveMapSizeY(int mapSizeY)
	{
		if (!WatershedsMod.IsTerraPretyRiversGen)
		{
			return mapSizeY;
		}
		return mapSizeY - 64;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int DefaultSeaLevelFor(int mapSizeY)
	{
		return (int)(0.4313725490196078 * (double)mapSizeY);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int SeaLevelDropFromWorldLowering(int mapSizeY)
	{
		return DefaultSeaLevelFor(mapSizeY) - DefaultSeaLevelFor(EffectiveMapSizeY(mapSizeY));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int MaxTerrainPosY(int mapSizeY)
	{
		if (!WatershedsMod.IsTerraPretyRiversGen || TerraPretyUpliftBridge.Active)
		{
			return mapSizeY - 2;
		}
		return mapSizeY - 66;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int MaxThresholdSampleY(int mapSizeY)
	{
		return EffectiveMapSizeY(mapSizeY) - 2;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CalcOceanDistortion(Mapping.RegionMapCorners oceanMapCorners, MapCoordinate blockColumnInChunkCoord, int chunkSize, int mapSizeY)
	{
		float num = (float)(EffectiveMapSizeY(mapSizeY) / 256) * 0.33333f;
		float num2 = 1f / (float)chunkSize;
		return num * GameMath.BiLerp(oceanMapCorners.UpLeft, oceanMapCorners.UpRight, oceanMapCorners.BotLeft, oceanMapCorners.BotRight, (float)blockColumnInChunkCoord.X * num2, (float)blockColumnInChunkCoord.Z * num2);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CalcUpheavalDistortion(Mapping.RegionMapCorners upheavalMapCorners, MapCoordinate blockColumnInChunkCoord, WorldMapCoordinate worldCoordinate, VectorXZ distGeo, NormalizedSimplexNoise geoUpheavalNoise, int chunkSize)
	{
		float num = 1f / (float)chunkSize;
		float num2 = GameMath.BiLerp(upheavalMapCorners.UpLeft, upheavalMapCorners.UpRight, upheavalMapCorners.BotLeft, upheavalMapCorners.BotRight, (float)blockColumnInChunkCoord.X * num, (float)blockColumnInChunkCoord.Z * num);
		if (num2 == 0f)
		{
			return 0f;
		}
		if (TerraPretyUpliftBridge.Active)
		{
			return num2;
		}
		float num3 = (float)geoUpheavalNoise.Noise(((double)worldCoordinate.X + distGeo.X) / 400.0, ((double)worldCoordinate.Z + distGeo.Z) / 400.0) * 0.9f;
		float num4 = Math.Min(0f, 0.5f - num3);
		return num2 * num4;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float FadeUpheavalUnderStreams(float upheavalDistortion, float streamInfluence)
	{
		if (!TerraPretyUpliftBridge.Active)
		{
			return upheavalDistortion * (1f - streamInfluence);
		}
		return upheavalDistortion;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double ApplyStreamThresholdReduction(double threshold, float streamInfluence)
	{
		if (streamInfluence > 0f && threshold > 0.0 && WatershedsConfigAccess.ENABLE_STREAM_LANDFORM_CANYONING)
		{
			double num = ((!WatershedsConfigAccess.USE_EXPONENTIAL_LANDFORM_CANYONING) ? (threshold * (double)(0f - WatershedsConfigAccess.STREAM_LANDFORM_CANYONING_STRENGTH)) : ((Math.Pow(WatershedsConfigAccess.STREAM_LANDFORM_CANYONING_POWER, threshold) - 1.0) * (double)(0f - WatershedsConfigAccess.STREAM_LANDFORM_CANYONING_STRENGTH)));
			threshold *= 1.0 - (double)streamInfluence * num;
		}
		return threshold;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double FindNoiseSignAtHeight(WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, int posY, double threshold, float streamInfluence = 0f, float canyonNoiseReduction = 0f)
	{
		if (!(threshold < columnNoise.BoundMax))
		{
			return double.NegativeInfinity;
		}
		if (threshold <= columnNoise.BoundMin)
		{
			return double.PositiveInfinity;
		}
		double inverseCurvedThresholder = 0.0 - WatershedsNormalizedSimplexFractalNoise.NoiseValueCurveInverse(threshold);
		return columnNoise.NoiseSign(posY, inverseCurvedThresholder, streamInfluence, canyonNoiseReduction);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void StartSampleDisplacedYThreshold(float distortedPosY, int mapSizeYm2, out int yBase, out float ySlide)
	{
		int num = (int)Math.Floor(distortedPosY);
		yBase = GameMath.Clamp(num, 0, mapSizeYm2);
		ySlide = distortedPosY - (float)num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float ContinueSampleDisplacedYThreshold(int yBase, float ySlide, float[] thresholds)
	{
		return GameMath.Lerp(thresholds[yBase], thresholds[yBase + 1], ySlide);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double CalcGeoUpheavalTaper(double posY, double distY, double taperThreshold, double geoUpheavalAmplitude, double mapSizeY)
	{
		if (posY > taperThreshold && distY < -2.0)
		{
			double num = GameMath.Clamp(0.0 - distY, posY - mapSizeY, posY);
			double num2 = posY - taperThreshold;
			return num2 * num / (40.0 * geoUpheavalAmplitude);
		}
		return 0.0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static VectorXZ ApplyIsotropicDistortionThreshold(VectorXZ distortion, double threshold, double maximum)
	{
		double num = distortion.X * distortion.X + distortion.Z * distortion.Z;
		double num2 = threshold * threshold;
		if (num <= num2)
		{
			distortion.X = (distortion.Z = 0.0);
		}
		else
		{
			double num3 = (num - num2) / num;
			double num4 = maximum * maximum;
			double num5 = num4 / (num4 - num2);
			double num6 = num3 * num5;
			num6 *= num6;
			double num7 = maximum - threshold;
			double num8 = num6 * (num7 / maximum);
			distortion *= num8;
		}
		return distortion;
	}

	public static LerpedWeightedIndex2DMap GetOrLoadLerpedLandformMap(IntDataMap2D landformMap, int regionX, int regionZ, ConcurrentDictionary<int, LerpedWeightedIndex2DMap> LandformMapByRegion, int regionMapSize)
	{
		int key = regionZ * regionMapSize + regionX;
		return LandformMapByRegion.GetOrAdd(key, (int _) => new LerpedWeightedIndex2DMap(landformMap.Data, landformMap.Size, TerraGenConfig.landFormSmoothingRadius, landformMap.TopLeftPadding, landformMap.BottomRightPadding));
	}

	public static (IntDataMap2D landforms, IntDataMap2D upheaval, IntDataMap2D ocean, IntDataMap2D coastal, IntDataMap2D climate) CreateAllRegionMaps(MapCoordinate regionCoordinate, int regionSize, bool includeClimate = false)
	{
		WatershedsMod watershedsMod = WatershedsMod.Instance ?? throw new OperationCanceledException("WatershedsMod.Instance is null.");
		MapLayerBase mapGen = watershedsMod.LandformsGenerator ?? throw new InvalidOperationException("Watersheds landforms generator is null.");
		MapLayerBase mapGen2 = watershedsMod.TerrainUpheavalGenerator ?? throw new InvalidOperationException("Watersheds upheaval generator is null.");
		MapLayerBase mapGen3 = watershedsMod.OceanDepthGenerator ?? throw new InvalidOperationException("Watersheds ocean generator is null.");
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, TerraGenConfig.landformMapPadding, TerraGenConfig.landformMapScale, mapGen, "landform");
		IntDataMap2D item = (TerraPretyUpliftBridge.Active ? TerraPretyUpliftBridge.GetUpheavalMap(regionCoordinate, regionSize) : Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, TerraGenConfig.geoProvMapPadding, TerraGenConfig.geoProvMapScale, mapGen2, "upheaval"));
		IntDataMap2D regionMap2 = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, 5, TerraGenConfig.oceanMapScale, mapGen3, "ocean");
		IntDataMap2D item2 = null;
		if (WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			MapLayerBase coastalGenerator = watershedsMod.CoastalGenerator;
			if (coastalGenerator != null)
			{
				int cOASTAL_EROSION_SLOPE_BLUR_RADIUS = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS;
				item2 = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, cOASTAL_EROSION_SLOPE_BLUR_RADIUS, TerraGenConfig.oceanMapScale, coastalGenerator, "coastal");
			}
		}
		IntDataMap2D item3 = null;
		if (includeClimate)
		{
			MapLayerBase climateZoneGenerator = watershedsMod.ClimateZoneGenerator;
			if (climateZoneGenerator != null)
			{
				item3 = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, 2, TerraGenConfig.climateMapScale, climateZoneGenerator, "climate");
			}
		}
		return (landforms: regionMap, upheaval: item, ocean: regionMap2, coastal: item2, climate: item3);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float GetCoastalOpacity(Mapping.RegionMapCorners coastalMapCorners, MapCoordinate blockColumnInChunkCoordinate, int chunkSize)
	{
		if (!WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			return 1f;
		}
		float num = 1f / (float)chunkSize;
		float num2 = GameMath.BiLerp(coastalMapCorners.UpLeft, coastalMapCorners.UpRight, coastalMapCorners.BotLeft, coastalMapCorners.BotRight, (float)blockColumnInChunkCoordinate.X * num, (float)blockColumnInChunkCoordinate.Z * num);
		return num2 / 255f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CalcCoastalErosionSlopeDistortion(float coastalOpacity)
	{
		if (!WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			return 0f;
		}
		float cOASTAL_EROSION_SLOPE_MAX_LOWERING = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_MAX_LOWERING;
		float cOASTAL_EROSION_SLOPE_INLAND_MAX_RAISING = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_INLAND_MAX_RAISING;
		float cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE;
		float cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE;
		if (coastalOpacity >= cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE)
		{
			return cOASTAL_EROSION_SLOPE_MAX_LOWERING;
		}
		if (coastalOpacity < cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE)
		{
			float num = 1f - coastalOpacity / cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE;
			return (0f - cOASTAL_EROSION_SLOPE_INLAND_MAX_RAISING) * num;
		}
		float num2 = (coastalOpacity - cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE) / (cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE - cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE);
		return cOASTAL_EROSION_SLOPE_MAX_LOWERING * num2;
	}

	public static int CalculateColumnHeight(MapCoordinate blockColumnInChunkCoordinate, TerrainGenerationContext context, LandformsWorldProperty worldLandforms, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float heightDistortion, int mapSizeY, float streamInfluence = 0f, float canyonNoiseReduction = 0f, float riverLerp = 1f, float[] riverThresholds = null, float coastalDistortion = 0f)
	{
		int taperThreshold = (int)((float)mapSizeY * 0.9f);
		double geoUpheavalAmplitude = 255.0;
		bool hasRiverInfluence = riverLerp < 1f && riverThresholds != null;
		float num = context.ChunkPixelSize * context.ChunkBlockDelta;
		int columnLandformWeights = GetColumnLandformWeights(context.LandLerpMap, context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * num, context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * num, worldLandforms.LandFormsByIndex.Length, out var landformIndices, out var landformWeights);
		ColumnThresholdSampler thresholdSampler = new ColumnThresholdSampler(worldLandforms, landformIndices, landformWeights, columnLandformWeights, heightDistortion, mapSizeY, taperThreshold, geoUpheavalAmplitude, hasRiverInfluence, riverLerp, riverThresholds, coastalDistortion, streamInfluence);
		int num2 = MaxTerrainPosY(mapSizeY);
		if (streamInfluence <= 0f && AreColumnThresholdsMonotone(worldLandforms, landformIndices, columnLandformWeights, hasRiverInfluence, riverThresholds, mapSizeY))
		{
			(int yLo, int yHi) tuple = FindColumnThresholdBrackets(in thresholdSampler, columnNoise.BoundMin, columnNoise.BoundMax, num2);
			int item = tuple.yLo;
			int item2 = tuple.yHi;
			for (int num3 = item2 - 1; num3 > item; num3--)
			{
				double threshold = thresholdSampler.ThresholdAt(num3);
				double num4 = FindNoiseSignAtHeight(columnNoise, num3, threshold, streamInfluence, canyonNoiseReduction);
				if (num4 > 0.0)
				{
					return num3;
				}
			}
			return item;
		}
		int result = 0;
		for (int i = 1; i <= num2; i++)
		{
			double threshold2 = thresholdSampler.ThresholdAt(i);
			double num5 = FindNoiseSignAtHeight(columnNoise, i, threshold2, streamInfluence, canyonNoiseReduction);
			if (double.IsNegativeInfinity(num5))
			{
				break;
			}
			if (num5 > 0.0)
			{
				result = i;
			}
		}
		return result;
	}

	public static (int yLo, int yHi) FindColumnThresholdBrackets(in ColumnThresholdSampler thresholdSampler, double boundMin, double boundMax, int maxTerrainPosY)
	{
		int num = 1;
		int num2 = maxTerrainPosY + 1;
		while (num < num2)
		{
			int num3 = num + (num2 - num >> 1);
			if (!(thresholdSampler.ThresholdAt(num3) < boundMax))
			{
				num2 = num3;
			}
			else
			{
				num = num3 + 1;
			}
		}
		int num4 = num;
		num = 1;
		num2 = num4;
		while (num < num2)
		{
			int num5 = num + (num2 - num >> 1);
			if (thresholdSampler.ThresholdAt(num5) <= boundMin)
			{
				num = num5 + 1;
			}
			else
			{
				num2 = num5;
			}
		}
		return (yLo: num - 1, yHi: num4);
	}

	public static int GetColumnLandformWeights(LerpedWeightedIndex2DMap landLerpMap, float x, float z, int landformCount, out int[] landformIndices, out float[] landformWeights)
	{
		float[] array = _columnWeightsDense;
		if (array == null || array.Length != landformCount)
		{
			array = (_columnWeightsDense = new float[landformCount]);
			_columnWeightIndicesScratch = new int[landformCount];
			_columnWeightValuesScratch = new float[landformCount];
		}
		landLerpMap.WeightsAt(x, z, array);
		landformIndices = _columnWeightIndicesScratch;
		landformWeights = _columnWeightValuesScratch;
		int num = 0;
		for (int i = 0; i < landformCount; i++)
		{
			float num2 = array[i];
			if (num2 != 0f)
			{
				landformIndices[num] = i;
				landformWeights[num] = num2;
				num++;
			}
		}
		return num;
	}

	private static int SampledThresholdLength(int mapSizeY, int curveLength)
	{
		return Math.Min(curveLength, MaxThresholdSampleY(mapSizeY) + 2);
	}

	internal static bool AreColumnThresholdsMonotone(LandformsWorldProperty worldLandforms, int[] landformIndices, int landformWeightCount, bool hasRiverInfluence, float[] riverThresholds, int mapSizeY)
	{
		LandformMonotonicityCache landformMonotonicityCache = TerrainGenerationLib.landformMonotonicityCache;
		if (landformMonotonicityCache == null || landformMonotonicityCache.Landforms != worldLandforms)
		{
			LandformVariant[] landFormsByIndex = worldLandforms.LandFormsByIndex;
			bool[] array = new bool[landFormsByIndex.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = IsNonDecreasing(landFormsByIndex[i].TerrainYThresholds, mapSizeY);
			}
			landformMonotonicityCache = (TerrainGenerationLib.landformMonotonicityCache = new LandformMonotonicityCache
			{
				Landforms = worldLandforms,
				MonotoneByIndex = array
			});
		}
		for (int j = 0; j < landformWeightCount; j++)
		{
			if (!landformMonotonicityCache.MonotoneByIndex[landformIndices[j]])
			{
				return false;
			}
		}
		if (hasRiverInfluence)
		{
			if (checkedRiverThresholds != riverThresholds)
			{
				riverThresholdsMonotone = IsNonDecreasing(riverThresholds, mapSizeY);
				checkedRiverThresholds = riverThresholds;
			}
			if (!riverThresholdsMonotone)
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsNonDecreasing(float[] values, int mapSizeY)
	{
		if (values == null)
		{
			return false;
		}
		int num = SampledThresholdLength(mapSizeY, values.Length);
		for (int i = 1; i < num; i++)
		{
			if (values[i] < values[i - 1])
			{
				return false;
			}
		}
		return true;
	}

	public static float CalculateStreamWidthFactor(float proximityToDrainInBlocks, int actualStreamLengthInChunks, int maxStreamLengthInChunks, int chunkSize)
	{
		if (actualStreamLengthInChunks <= 0 || maxStreamLengthInChunks <= 0 || chunkSize <= 0)
		{
			return 0f;
		}
		float num = proximityToDrainInBlocks / (float)chunkSize;
		float num2 = Math.Max(0f, (float)actualStreamLengthInChunks - num);
		return Math.Min(num2 / (float)maxStreamLengthInChunks, 1f);
	}

	public static float CalculateOctaveBasedDisplacement(SimplexNoise[] roughnessOctaves, WorldMapCoordinate worldCoordinate, float streamInfluence, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, int numberOfOctaves)
	{
		if (!WatershedsConfigAccess.ENABLE_STREAMBANK_HEIGHT_VARIATION)
		{
			return 0f;
		}
		if (streamInfluence <= 0f || roughnessOctaves == null)
		{
			return 0f;
		}
		float[] sTREAMBANK_HEIGHT_FACTORS_AT_SOURCE = WatershedsConfigAccess.STREAMBANK_HEIGHT_FACTORS_AT_SOURCE;
		float[] sTREAMBANK_HEIGHT_FACTORS_AT_MOUTH = WatershedsConfigAccess.STREAMBANK_HEIGHT_FACTORS_AT_MOUTH;
		float num = valleyAlpha * 0.5f + bankAlpha * 0.5f;
		float num2 = num * (1f - bedAlpha);
		float num3 = 0f;
		for (int i = 0; i < numberOfOctaves && i < roughnessOctaves.Length; i++)
		{
			float num4 = ((i < sTREAMBANK_HEIGHT_FACTORS_AT_SOURCE.Length) ? sTREAMBANK_HEIGHT_FACTORS_AT_SOURCE[i] : 0f);
			float num5 = ((i < sTREAMBANK_HEIGHT_FACTORS_AT_MOUTH.Length) ? sTREAMBANK_HEIGHT_FACTORS_AT_MOUTH[i] : 0f);
			if (num4 != 0f || num5 != 0f)
			{
				float num6 = GameMath.Lerp(num4, num5, streamWidthFactor);
				num6 *= num2;
				if (num6 != 0f)
				{
					float num7 = (float)roughnessOctaves[i].Noise(worldCoordinate.X, worldCoordinate.Z);
					num3 += num7 * num6 * streamInfluence;
				}
			}
		}
		return Math.Clamp(num3, 0f - WatershedsConfigAccess.MAX_STREAMBANK_HEIGHT_VARIATION, WatershedsConfigAccess.MAX_STREAMBANK_HEIGHT_VARIATION);
	}

	public static float CalculateCanyonNoiseReduction(SimplexNoise[] roughnessOctaves, WorldMapCoordinate worldCoordinate, float streamInfluence, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, int numberOfOctaves)
	{
		if (!WatershedsConfigAccess.ENABLE_CANYON_WALL_ROCKINESS)
		{
			return 0f;
		}
		if (streamInfluence <= 0f || roughnessOctaves == null)
		{
			return 0f;
		}
		float[] cANYON_ROCKINESS_FACTORS_AT_SOURCE = WatershedsConfigAccess.CANYON_ROCKINESS_FACTORS_AT_SOURCE;
		float[] cANYON_ROCKINESS_FACTORS_AT_MOUTH = WatershedsConfigAccess.CANYON_ROCKINESS_FACTORS_AT_MOUTH;
		float mAX_CANYON_WALL_ROCKINESS = WatershedsConfigAccess.MAX_CANYON_WALL_ROCKINESS;
		float num = valleyAlpha * 0.5f + bankAlpha * 0.5f;
		float num2 = bedAlpha + (1f - bedAlpha) * num * 0.3f;
		float num3 = 0f;
		for (int i = 0; i < numberOfOctaves && i < roughnessOctaves.Length; i++)
		{
			float num4 = ((i < cANYON_ROCKINESS_FACTORS_AT_SOURCE.Length) ? cANYON_ROCKINESS_FACTORS_AT_SOURCE[i] : 0f);
			float num5 = ((i < cANYON_ROCKINESS_FACTORS_AT_MOUTH.Length) ? cANYON_ROCKINESS_FACTORS_AT_MOUTH[i] : 0f);
			if (num4 != 0f || num5 != 0f)
			{
				float num6 = GameMath.Lerp(num4, num5, streamWidthFactor);
				num6 *= num2;
				if (num6 != 0f)
				{
					float num7 = Math.Abs((float)roughnessOctaves[i].Noise(worldCoordinate.X, worldCoordinate.Z));
					num3 += num7 * num6;
				}
			}
		}
		return Math.Clamp(num3 * streamInfluence, 0f, mAX_CANYON_WALL_ROCKINESS);
	}

	public static TerrainGenerationContext CreateTerrainGenerationContext(SmallChunkMapCoordinate currentChunkCoordinate, int regionChunkSize, int regionSize, ConcurrentDictionary<int, LerpedWeightedIndex2DMap> landformMapByRegion, int regionMapSize, LandformsWorldProperty landforms, int numberOfOctaves, int chunkSize, bool includeClimate = false)
	{
		ThreadContextCache value = contextCache.Value;
		Dictionary<(int, int, bool), TerrainGenerationContext> map = value.Map;
		(int, int, bool) tuple = (currentChunkCoordinate.X, currentChunkCoordinate.Z, includeClimate);
		if (map.TryGetValue(tuple, out var value2))
		{
			return value2;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(currentChunkCoordinate.X % regionChunkSize, currentChunkCoordinate.Z % regionChunkSize);
		MapCoordinate regionCoordinate = new MapCoordinate(currentChunkCoordinate.X / MagicNum.ChunkRegionSizeInChunks, currentChunkCoordinate.Z / MagicNum.ChunkRegionSizeInChunks);
		(IntDataMap2D landforms, IntDataMap2D upheaval, IntDataMap2D ocean, IntDataMap2D coastal, IntDataMap2D climate) tuple2 = CreateAllRegionMaps(regionCoordinate, regionSize, includeClimate);
		IntDataMap2D item = tuple2.landforms;
		IntDataMap2D item2 = tuple2.upheaval;
		IntDataMap2D item3 = tuple2.ocean;
		IntDataMap2D item4 = tuple2.coastal;
		IntDataMap2D item5 = tuple2.climate;
		Mapping.RegionMapCorners upheavalMapCorners = new Mapping.RegionMapCorners(item2, regionChunkSize, chunkInRegionCoordinate);
		Mapping.RegionMapCorners oceanMapCorners = new Mapping.RegionMapCorners(item3, regionChunkSize, chunkInRegionCoordinate);
		Mapping.RegionMapCorners coastalMapCorners = default;
		if (item4 != null)
		{
			coastalMapCorners = new Mapping.RegionMapCorners(item4, regionChunkSize, chunkInRegionCoordinate);
		}
		Mapping.RegionMapCorners climateMapCorners = default;
		if (includeClimate)
		{
			climateMapCorners = new Mapping.RegionMapCorners(item5, regionChunkSize, chunkInRegionCoordinate);
		}
		LerpedWeightedIndex2DMap orLoadLerpedLandformMap = GetOrLoadLerpedLandformMap(item, currentChunkCoordinate.X / regionChunkSize, currentChunkCoordinate.Z / regionChunkSize, landformMapByRegion, regionMapSize);
		float num = item.InnerSize / regionChunkSize;
		float chunkBlockDelta = 1f / (float)chunkSize;
		Mapping.MapCoordinateFloat mapCoordinateFloat = new Mapping.MapCoordinateFloat((float)chunkInRegionCoordinate.X * num, (float)chunkInRegionCoordinate.Z * num);
		TerrainOctaves terrainOctaves = new TerrainOctaves(orLoadLerpedLandformMap, num, mapCoordinateFloat, numberOfOctaves, landforms);
		TerrainGenerationContext terrainGenerationContext = new TerrainGenerationContext
		{
			CurrentChunkCoordinate = currentChunkCoordinate,
			RegionCoordinate = regionCoordinate,
			ChunkInRegionCoordinate = chunkInRegionCoordinate,
			RegionMapChunkStartCoordinate = mapCoordinateFloat,
			ChunkPixelSize = num,
			ChunkBlockDelta = chunkBlockDelta,
			UpheavalMapCorners = upheavalMapCorners,
			OceanMapCorners = oceanMapCorners,
			CoastalMapCorners = coastalMapCorners,
			ClimateMapCorners = climateMapCorners,
			LandLerpMap = orLoadLerpedLandformMap,
			TerrainOctaves = terrainOctaves
		};
		stopwatch.Stop();
		while (map.Count >= 256 && value.InsertionOrder.Count > 0)
		{
			map.Remove(value.InsertionOrder.Dequeue());
		}
		value.InsertionOrder.Enqueue(tuple);
		map[tuple] = terrainGenerationContext;
		return terrainGenerationContext;
	}

	public static (float largestStreamInfluence, float heightDisplacementFromStream, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, float canyonNoiseReduction) CalculateStreamInfluenceForCoordinate(WorldMapCoordinate worldCoordinate, bool isChunkInfluencedByAStream, SmallWatershedChunk watershedChunk, WatershedGeneration watershedGeneration, LargeWatershedChunk largeWatershedChunk = null, SimplexNoise[] roughnessOctaves = null, int numberOfOctaves = 9, Dictionary<(int X, int Z), SmallStreamMap> resolvedSmallStreamMaps = null, Dictionary<(int X, int Z), LargeStreamMap> resolvedLargeStreamMaps = null, MassiveWatershedChunk massiveWatershedChunk = null, Dictionary<(int X, int Z), MassiveStreamMap> resolvedMassiveStreamMaps = null)
	{
		if (!isChunkInfluencedByAStream)
		{
			return (largestStreamInfluence: 0f, heightDisplacementFromStream: 0f, streamWidthFactor: 0f, bedAlpha: 0f, bankAlpha: 0f, valleyAlpha: 0f, canyonNoiseReduction: 0f);
		}
		DominantStreamSample dominantSample = default;
		if (watershedChunk?.StreamsInfluencingThisChunk.Value != null)
		{
			foreach (SmallChunkMapCoordinate item in watershedChunk.StreamsInfluencingThisChunk.Value)
			{
				SmallStreamMap value;
				if (resolvedSmallStreamMaps != null)
				{
					if (!resolvedSmallStreamMaps.TryGetValue((item.X, item.Z), out value))
					{
						continue;
					}
				}
				else
				{
					value = watershedGeneration.chunkStorage.GetCachedStreamMapAsync((X: item.X, Z: item.Z)).Result;
					if (value == null)
					{
						continue;
					}
				}
				FoldStreamSampleAtCoordinate(value, worldCoordinate, ref dominantSample);
			}
		}
		if (largeWatershedChunk?.LargeStreamsInfluencingThisChunk.Value != null)
		{
			foreach (LargeChunkMapCoordinate item2 in largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value)
			{
				LargeStreamMap value2;
				if (resolvedLargeStreamMaps != null)
				{
					if (!resolvedLargeStreamMaps.TryGetValue((item2.X, item2.Z), out value2))
					{
						continue;
					}
				}
				else
				{
					value2 = watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: item2.X, Z: item2.Z)).Result;
					if (value2 == null)
					{
						continue;
					}
				}
				FoldStreamSampleAtCoordinate(value2, worldCoordinate, ref dominantSample);
			}
		}
		if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk.Value != null)
		{
			foreach (MassiveChunkMapCoordinate item3 in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
			{
				MassiveStreamMap value3;
				if (resolvedMassiveStreamMaps != null)
				{
					if (!resolvedMassiveStreamMaps.TryGetValue((item3.X, item3.Z), out value3))
					{
						continue;
					}
				}
				else
				{
					value3 = watershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync((X: item3.X, Z: item3.Z)).Result;
					if (value3 == null)
					{
						continue;
					}
				}
				FoldStreamSampleAtCoordinate(value3, worldCoordinate, ref dominantSample);
			}
		}
		return FinalizeStreamInfluence(in dominantSample, worldCoordinate, roughnessOctaves, numberOfOctaves);
	}

	public static (float largestStreamInfluence, float heightDisplacementFromStream, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, float canyonNoiseReduction) CalculateSingleStreamInfluenceForCoordinate<TCoordinate>(StreamMap<TCoordinate> streamMap, WorldMapCoordinate worldCoordinate, SimplexNoise[] roughnessOctaves, int numberOfOctaves) where TCoordinate : IChunkCoordinate
	{
		DominantStreamSample dominantSample = default;
		FoldStreamSampleAtCoordinate(streamMap, worldCoordinate, ref dominantSample);
		return FinalizeStreamInfluence(in dominantSample, worldCoordinate, roughnessOctaves, numberOfOctaves);
	}

	private static (float largestStreamInfluence, float heightDisplacementFromStream, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, float canyonNoiseReduction) FinalizeStreamInfluence(in DominantStreamSample dominantSample, WorldMapCoordinate worldCoordinate, SimplexNoise[] roughnessOctaves, int numberOfOctaves)
	{
		float streamInfluence = dominantSample.StreamInfluence;
		float num = dominantSample.LargestHeightDisplacement;
		float streamWidthFactor = dominantSample.StreamWidthFactor;
		float bedAlpha = dominantSample.BedAlpha;
		float bankAlpha = dominantSample.BankAlpha;
		float valleyAlpha = dominantSample.ValleyAlpha;
		float item = 0f;
		if (streamInfluence > 0f && roughnessOctaves != null)
		{
			float num2 = CalculateOctaveBasedDisplacement(roughnessOctaves, worldCoordinate, streamInfluence, streamWidthFactor, bedAlpha, bankAlpha, valleyAlpha, numberOfOctaves);
			num += num2;
			item = CalculateCanyonNoiseReduction(roughnessOctaves, worldCoordinate, streamInfluence, streamWidthFactor, bedAlpha, bankAlpha, valleyAlpha, numberOfOctaves);
		}
		return (largestStreamInfluence: streamInfluence, heightDisplacementFromStream: num, streamWidthFactor: streamWidthFactor, bedAlpha: bedAlpha, bankAlpha: bankAlpha, valleyAlpha: valleyAlpha, canyonNoiseReduction: item);
	}

	private static void FoldStreamSampleAtCoordinate<TCoordinate>(StreamMap<TCoordinate> streamMap, WorldMapCoordinate worldCoordinate, ref DominantStreamSample dominantSample) where TCoordinate : IChunkCoordinate
	{
		PixelMapCoordinate? pixelMapCoordinate = streamMap.coordinateTransformer.WorldToPixelCoordinate(worldCoordinate);
		if (pixelMapCoordinate.HasValue)
		{
			dominantSample.Fold(streamMap.SampleAtPoint(pixelMapCoordinate.Value));
		}
	}

	public static (TerrainOctavesSample terrainOctavesSample, VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) GenerateTerrainNoiseDataForColumn(MapCoordinate blockColumnInChunkCoordinate, WorldMapCoordinate worldCoordinate, TerrainGenerationContext context, WatershedsGenTerra genTerra, float streamInfluence = 0f, float heightDisplacementFromStream = 0f, float heightDisplacementFromErosion = 0f, VectorXZ? precomputedBaseDistortion = null)
	{
		TerrainOctavesSample terrainOctavesSample = genTerra.SampleTerrainOctavesForColumn(blockColumnInChunkCoordinate, context.TerrainOctaves);
		VectorXZ vectorXZ;
		float item;
		float num;
		if (precomputedBaseDistortion.HasValue)
		{
			(vectorXZ, num, item) = genTerra.CreateDistortionEffectsForColumn(precomputedBaseDistortion.Value, worldCoordinate, blockColumnInChunkCoordinate, context.UpheavalMapCorners, context.OceanMapCorners, streamInfluence);
		}
		else
		{
			(vectorXZ, num, item) = genTerra.CreateDistortionEffectsForColumn(worldCoordinate, blockColumnInChunkCoordinate, context.UpheavalMapCorners, context.OceanMapCorners, streamInfluence);
		}
		num += heightDisplacementFromStream;
		num += heightDisplacementFromErosion;
		float coastalOpacity = GetCoastalOpacity(context.CoastalMapCorners, blockColumnInChunkCoordinate, 32);
		coastalOpacity = StoryStructureCoastalOverride.GetOverriddenCoastalOpacity(worldCoordinate.X, worldCoordinate.Z, coastalOpacity);
		float coastalDistortion = CalcCoastalErosionSlopeDistortion(coastalOpacity);
		coastalDistortion = FadeCoastalDistortionByLandformBlacklist(coastalDistortion, context, blockColumnInChunkCoordinate);
		num += coastalDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item2 = genTerra.CreateColumnNoise(terrainOctavesSample, worldCoordinate, vectorXZ);
		return (terrainOctavesSample: terrainOctavesSample, terrainDistortion: vectorXZ, heightDistortion: num, oceanDistortion: item, columnNoise: item2, coastalDistortion: coastalDistortion);
	}

	public static int DetermineWaterBlockType(int waterID, int waterY, SmallChunkMapCoordinate chunkCoordinate, MapCoordinate blockInChunkCoordinate, Mapping.RegionMapCorners climateMapCorners, SimplexNoise distort2dx, int chunkSize, int saltWaterBlockId, int lakeIceBlockId)
	{
		int num = chunkCoordinate.Z * chunkSize + blockInChunkCoordinate.Z;
		int num2 = chunkCoordinate.X * chunkSize + blockInChunkCoordinate.X;
		float num3 = 1f / (float)chunkSize;
		int unscaledTemp = (GameMath.BiLerpRgbColor((float)blockInChunkCoordinate.X * num3, (float)blockInChunkCoordinate.Z * num3, climateMapCorners.UpLeft, climateMapCorners.UpRight, climateMapCorners.BotLeft, climateMapCorners.BotRight) >> 16) & 0xFF;
		float num4 = (float)distort2dx.Noise(num2, num) / 20f;
		float num5 = Climate.GetScaledAdjustedTemperatureFloat(unscaledTemp, 0) + num4;
		if (num5 < (float)TerraGenConfig.WaterFreezingTempOnGen && waterID != saltWaterBlockId && waterY >= WatershedsMod.SeaLevel - 1)
		{
			return lakeIceBlockId;
		}
		return waterID;
	}

	public static (int worldX, int worldZ) CalculateWorldCoordinates(SmallChunkMapCoordinate chunkCoordinate, MapCoordinate blockColumnInChunkCoordinate)
	{
		return (worldX: chunkCoordinate.X * 32 + blockColumnInChunkCoordinate.X, worldZ: chunkCoordinate.Z * 32 + blockColumnInChunkCoordinate.Z);
	}

	public static float CalculateRainfallFromClimate(MapCoordinate blockColumnInChunkCoordinate, TerrainGenerationContext context, int chunkSize, int terrainHeight, WorldMapCoordinate worldCoordinate, SimplexNoise distort2dx, SimplexNoise distort2dz)
	{
		if (context.ClimateMapCorners.UpLeft == 0 && context.ClimateMapCorners.UpRight == 0 && context.ClimateMapCorners.BotLeft == 0 && context.ClimateMapCorners.BotRight == 0)
		{
			return -1f;
		}
		double num = distort2dx.Noise(worldCoordinate.X, worldCoordinate.Z);
		double num2 = distort2dz.Noise(worldCoordinate.X, worldCoordinate.Z);
		float num3 = 1f / (float)chunkSize;
		float lx = (float)blockColumnInChunkCoordinate.X * num3 + (float)num / (float)chunkSize;
		float ly = (float)blockColumnInChunkCoordinate.Z * num3 + (float)num2 / (float)chunkSize;
		int num4 = GameMath.BiLerpRgbColor(lx, ly, context.ClimateMapCorners.UpLeft, context.ClimateMapCorners.UpRight, context.ClimateMapCorners.BotLeft, context.ClimateMapCorners.BotRight);
		int rainfall = (num4 >> 8) & 0xFF;
		int num5 = (int)(num / 5.0);
		int rainFall = Climate.GetRainFall(rainfall, terrainHeight + num5);
		return (float)rainFall / 255f;
	}

	public static RiverTerrainInfluence GetRiverTerrainInfluenceAt(int worldX, int worldZ, bool ignoreRivers = false)
	{
		if (!WatershedsMod.IsRiversLoaded || ignoreRivers)
		{
			return RiverTerrainInfluence.None;
		}
		return RiversCompatibility.GetRiverTerrainInfluenceAtWorldPosition(worldX, worldZ);
	}

	public static float ReduceUpheavalInRiverValleys(float heightDistortion, float riverLerp, float nonUpheavalDistortion)
	{
		if (riverLerp >= 1f)
		{
			return heightDistortion;
		}
		float num = heightDistortion - nonUpheavalDistortion;
		return heightDistortion - num * (1f - riverLerp);
	}

	public static int ApplySeaLevelRiseAdjustment(int baseHeight, float rainfall, int seaLevel, float carveThrough = 0f)
	{
		if (WatershedsMod.IsSeaLevelRiseEffectDisabled)
		{
			return baseHeight;
		}
		if (baseHeight < seaLevel)
		{
			int num = (int)Math.Min(Math.Max(0f, (0.5f - rainfall) * 40f), seaLevel - baseHeight);
			num = (int)((float)num * (1f - carveThrough));
			return Math.Max(baseHeight + num - 1, baseHeight);
		}
		return baseHeight;
	}

	public static int ApplySeaLevelRiseAdjustmentWithClimate(MapCoordinate blockColumnInChunkCoordinate, TerrainGenerationContext context, int chunkSize, int baseHeight, WorldMapCoordinate worldCoordinate, SimplexNoise distort2dx, SimplexNoise distort2dz, int seaLevel, float carveThrough = 0f)
	{
		if (baseHeight >= seaLevel || WatershedsMod.IsSeaLevelRiseEffectDisabled)
		{
			return baseHeight;
		}
		float num = CalculateRainfallFromClimate(blockColumnInChunkCoordinate, context, chunkSize, baseHeight, worldCoordinate, distort2dx, distort2dz);
		if (num < 0f)
		{
			return baseHeight;
		}
		return ApplySeaLevelRiseAdjustment(baseHeight, num, seaLevel, carveThrough);
	}

	public static float GenerateChunkRainfall(BlockPos blockPos, int regionSize)
	{
		int padding = 2;
		MapCoordinate regionCoordinate = new MapCoordinate(blockPos.X / regionSize, blockPos.Z / regionSize);
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, padding, TerraGenConfig.climateMapScale, WatershedsMod.Instance.ClimateZoneGenerator, "climate");
		float x = (float)((double)blockPos.X / (double)regionSize % 1.0);
		float z = (float)((double)blockPos.Z / (double)regionSize % 1.0);
		int unpaddedColorLerpedForNormalizedPos = regionMap.GetUnpaddedColorLerpedForNormalizedPos(x, z);
		float num = GetRainFall((unpaddedColorLerpedForNormalizedPos >> 8) & 0xFF, blockPos.Y);
		return num / 255f;
		static int GetRainFall(int rainfall, int y)
		{
			return GameMath.Clamp(rainfall + (y - WatershedsMod.SeaLevel) / 2 + 5 * GameMath.Clamp(8 + WatershedsMod.SeaLevel - y, 0, 8), 0, 255);
		}
	}

	public static void BuildLandformIndexSets(LandformsWorldProperty landforms)
	{
		_landformCount = landforms.LandFormsByIndex.Length;
		(_erodableLandformIndices, _erodableLandformIndicesArray) = BuildLandformIndices(landforms, WatershedsConfigAccess.Instance.ErodableLandforms.ErodableLandforms);
		(_coastalBlacklistLandformIndices, _coastalBlacklistLandformIndicesArray) = BuildLandformIndices(landforms, WatershedsConfigAccess.Instance.CoastalErosionSlopeLandformBlacklist.BlacklistedLandforms);
	}

	private static (HashSet<int> Set, int[] Array) BuildLandformIndices(LandformsWorldProperty landforms, List<string> landformNames)
	{
		HashSet<string> hashSet = new HashSet<string>();
		foreach (string landformName in landformNames)
		{
			hashSet.Add(landformName);
		}
		HashSet<string> hashSet2 = hashSet;
		HashSet<int> hashSet3 = new HashSet<int>();
		for (int i = 0; i < landforms.LandFormsByIndex.Length; i++)
		{
			LandformVariant landformVariant = landforms.LandFormsByIndex[i];
			if (landformVariant?.Code != null && hashSet2.Contains(landformVariant.Code.Path))
			{
				hashSet3.Add(i);
			}
		}
		int[] array = new int[hashSet3.Count];
		int num = 0;
		foreach (int item in hashSet3)
		{
			array[num++] = item;
		}
		return (Set: hashSet3, Array: array);
	}

	public static float SumErodableLandformWeights(WeightedIndex[] columnLandforms)
	{
		HashSet<int> erodableLandformIndices = _erodableLandformIndices;
		float num = 0f;
		for (int i = 0; i < columnLandforms.Length; i++)
		{
			if (erodableLandformIndices.Contains(columnLandforms[i].Index))
			{
				num += columnLandforms[i].Weight;
			}
		}
		if (num > 1f)
		{
			num = 1f;
		}
		return num;
	}

	public static float SumErodableLandformWeightsAt(LerpedWeightedIndex2DMap landLerpMap, float x, float z)
	{
		return SumSelectedLandformWeightsAt(landLerpMap, x, z, _erodableLandformIndicesArray);
	}

	public static float GetCoastalBlacklistedLandformWeight(TerrainGenerationContext context, MapCoordinate blockColumnInChunkCoordinate)
	{
		if (_coastalBlacklistLandformIndicesArray.Length == 0)
		{
			return 0f;
		}
		float num = context.ChunkPixelSize * context.ChunkBlockDelta;
		float x = context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * num;
		float z = context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * num;
		return SumSelectedLandformWeightsAt(context.LandLerpMap, x, z, _coastalBlacklistLandformIndicesArray);
	}

	public static float FadeCoastalDistortionByLandformBlacklist(float coastalDistortion, TerrainGenerationContext context, MapCoordinate blockColumnInChunkCoordinate)
	{
		if (coastalDistortion == 0f)
		{
			return coastalDistortion;
		}
		return coastalDistortion * (1f - GetCoastalBlacklistedLandformWeight(context, blockColumnInChunkCoordinate));
	}

	private static float SumSelectedLandformWeightsAt(LerpedWeightedIndex2DMap landLerpMap, float x, float z, int[] selectedIndices)
	{
		int landformCount = _landformCount;
		if (landformCount == 0 || selectedIndices.Length == 0)
		{
			return 0f;
		}
		float[] array = _landformWeightsBuffer;
		if (array == null || array.Length != landformCount)
		{
			array = (_landformWeightsBuffer = new float[landformCount]);
		}
		landLerpMap.WeightsAt(x, z, array);
		float num = 0f;
		for (int i = 0; i < selectedIndices.Length; i++)
		{
			num += array[selectedIndices[i]];
		}
		if (!(num > 1f))
		{
			return num;
		}
		return 1f;
	}
}
