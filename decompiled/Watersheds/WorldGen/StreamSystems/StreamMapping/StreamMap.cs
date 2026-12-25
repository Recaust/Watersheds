using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Vintagestory.API.MathTools;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class StreamMap<TCoordinate> : IDisposable where TCoordinate : IChunkCoordinate
{
	private readonly int heightPixels;

	private readonly int widthPixels;

	private readonly int maxStreamSizeInChunks;

	public readonly StreamCoordinateTransformerBase<TCoordinate> coordinateTransformer;

	public const int WINDOW_SIZE = 4;

	public const int KERNEL_SIZE = 30;

	private readonly BoundedLruDictionary<PixelMapCoordinate, StreamMapSampleWithStream<TCoordinate>> sampleCache;

	private readonly BoundedLruDictionary<WorldMapCoordinate, (WorldMapCoordinate?, WorldMapCoordinate?)> bankPointsCache;

	private bool _disposed;

	internal IStreamMapLayer BlendedStreamMouthFade => MainStreamOfStreamSystem.StreamMouthFade;

	internal MainStreamMap<TCoordinate> MainStream => MainStreamOfStreamSystem;

	public ProfilingData Profiling { get; private set; }

	public MainStreamMap<TCoordinate> MainStreamOfStreamSystem { get; }

	private protected static (bool Meandering, bool Braided) ResolveMeanderAndBraidFlags(TCoordinate drainCoordinate)
	{
		int drainX = drainCoordinate.X;
		int drainZ = drainCoordinate.Z;
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage != null)
		{
			(drainX, drainZ) = watershedChunkStorage.ResolveStreamTypeSourceDrain(drainX, drainZ, drainCoordinate.Scale);
		}
		return (Meandering: WatershedsConfigAccess.IsMeanderingEnabled(drainX, drainZ), Braided: WatershedsConfigAccess.IsBraidedStreamEnabled(drainX, drainZ));
	}

	protected StreamMap(MainStreamMap<TCoordinate> mainStreamMap)
	{
		maxStreamSizeInChunks = WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER;
		MainStreamOfStreamSystem = mainStreamMap;
		coordinateTransformer = mainStreamMap.CoordinateTransformer;
		widthPixels = mainStreamMap.WidthPixels;
		heightPixels = mainStreamMap.HeightPixels;
		sampleCache = new BoundedLruDictionary<PixelMapCoordinate, StreamMapSampleWithStream<TCoordinate>>(WatershedsConfigAccess.STREAM_MAP_SAMPLE_CACHE_SIZE_LIMIT);
		bankPointsCache = new BoundedLruDictionary<WorldMapCoordinate, (WorldMapCoordinate?, WorldMapCoordinate?)>(WatershedsConfigAccess.STREAM_MAP_BANK_POINTS_CACHE_SIZE_LIMIT);
		Profiling = new ProfilingData
		{
			GenerationStartTime = DateTime.Now,
			GenerationEndTime = DateTime.Now,
			DrainCoordinateX = mainStreamMap.MainStreamDrainChunkCoordinate.X,
			DrainCoordinateZ = mainStreamMap.MainStreamDrainChunkCoordinate.Z,
			LoadedFromDisk = true,
			MainStreamChunksCount = 0,
			CurveGeometry = mainStreamMap.BuildCurveGeometrySummary()
		};
	}

	public StreamMap(TCoordinate drainCoordinate, MainStreamMap<TCoordinate> mainStreamMap, int? mainStreamChunkCount = null)
	{
		Profiling = new ProfilingData
		{
			GenerationStartTime = DateTime.Now,
			DrainCoordinateX = drainCoordinate.X,
			DrainCoordinateZ = drainCoordinate.Z,
			MainStreamChunksCount = mainStreamChunkCount.GetValueOrDefault()
		};
		DateTime now = DateTime.Now;
		maxStreamSizeInChunks = WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER;
		MainStreamOfStreamSystem = mainStreamMap;
		coordinateTransformer = mainStreamMap.CoordinateTransformer;
		widthPixels = mainStreamMap.WidthPixels;
		heightPixels = mainStreamMap.HeightPixels;
		sampleCache = new BoundedLruDictionary<PixelMapCoordinate, StreamMapSampleWithStream<TCoordinate>>(WatershedsConfigAccess.STREAM_MAP_SAMPLE_CACHE_SIZE_LIMIT);
		bankPointsCache = new BoundedLruDictionary<WorldMapCoordinate, (WorldMapCoordinate?, WorldMapCoordinate?)>(WatershedsConfigAccess.STREAM_MAP_BANK_POINTS_CACHE_SIZE_LIMIT);
		if (mainStreamMap.BraidedStreamEnabled && mainStreamMap.MeanderingEnabled && mainStreamMap.CurrentMeanderIteration == 0)
		{
			DateTime now2 = DateTime.Now;
			MeanderingAlgorithm.MeanderingProfile methodTiming = null;
			while (MainStreamOfStreamSystem.ApplySingleMeanderIteration(methodTiming))
			{
			}
			MainStreamOfStreamSystem.FinalizeParentConnection();
			FinalizeStreamMap(MainStreamOfStreamSystem);
			Profiling.LockstepMeanderingTimeMs = (DateTime.Now - now2).TotalMilliseconds;
		}
		DateTime now3 = DateTime.Now;
		BlendLayers();
		Profiling.BlendLayersTimeMs = (DateTime.Now - now3).TotalMilliseconds;
		MainStreamOfStreamSystem.TrimDecompressedLayerCaches();
		Profiling.MainStreamDetail = mainStreamMap.MainStreamProfilingData;
		if (Profiling.MainStreamDetail != null)
		{
			Profiling.MainStreamProcessingTimeMs = SumMainStreamSubPhases(Profiling.MainStreamDetail);
		}
		Profiling.CurveGeometry = mainStreamMap.BuildCurveGeometrySummary();
		Profiling.GenerationEndTime = DateTime.Now;
		Profiling.TotalGenerationTimeMs = (Profiling.GenerationEndTime - now).TotalMilliseconds;
	}

	private static double SumMainStreamSubPhases(StreamProfilingData detail)
	{
		double num = detail.ChunkPointsTimeMs + detail.DistanceCalculationTimeMs + detail.TerrainSamplingTimeMs;
		if (detail.CurveGeneration != null)
		{
			num += detail.CurveGeneration.BezierComputationTimeMs;
			num += detail.CurveGeneration.Meandering?.IterationTimesMs.Sum() ?? 0.0;
		}
		if (detail.LayerComputation != null)
		{
			num += detail.LayerComputation.StampingTimeMs + detail.LayerComputation.StreamMouthLayerTimeMs;
		}
		return num;
	}

	private static void FinalizeStreamMap(StreamMapBase<TCoordinate> stream)
	{
		stream.ApplyDistributaryFanIfApplicible();
		stream.RecomputeCurveDerivedData();
	}

	private void BlendLayers()
	{
		if (Profiling != null)
		{
			Profiling.BlendLayersDetail = new BlendLayersProfilingData();
		}
	}

	private StreamMapBase<TCoordinate> FindStreamWithStrongestAlpha(PixelMapCoordinate pixelCoord, StreamLayerType layerType)
	{
		if (!(layerType switch
		{
			StreamLayerType.bed => MainStreamOfStreamSystem.SampleBedAlpha(pixelCoord.X, pixelCoord.Z), 
			StreamLayerType.bank => MainStreamOfStreamSystem.SampleBankAlpha(pixelCoord.X, pixelCoord.Z), 
			StreamLayerType.valley => MainStreamOfStreamSystem.SampleValleyAlpha(pixelCoord.X, pixelCoord.Z), 
			_ => 0f, 
		} > 0f))
		{
			return null;
		}
		return MainStreamOfStreamSystem;
	}

	private static StreamMapSample GetUnaffectedSample(PixelMapCoordinate streamMapPixelCoordinate)
	{
		return new StreamMapSample
		{
			worldCoordinate = new WorldMapCoordinate((int)streamMapPixelCoordinate.X, (int)streamMapPixelCoordinate.Z),
			streamLayer = StreamLayerType.unaffected,
			nearestPointOnCurveLine = null,
			nearestLeftBankPoint = null,
			nearestRightBankPoint = null,
			blockDistanceFromCentreStreamLine = float.MaxValue,
			regionBasedDisplacement = 0f,
			slopeBasedDisplacement = 0f,
			envelopeCarveDisplacement = 0f,
			totalHeightDisplacement = 0f,
			streamInfluenceOnTerrain = 0f,
			bedAlpha = 0f,
			bankAlpha = 0f,
			valleyAlpha = 0f,
			WidthFactor = 0f,
			streamMouthFade = 0f,
			bankInfluenceModifier = 0f,
			bedInfluenceModifier = 0f,
			nearestCurvePointIndex = -1,
			flowDirection = null
		};
	}

	public bool TrySampleAtWorldPosition(WorldMapCoordinate worldCoordinate, out StreamMapSample sample)
	{
		PixelMapCoordinate? pixelMapCoordinate = coordinateTransformer.WorldToPixelCoordinate(worldCoordinate);
		if (!pixelMapCoordinate.HasValue)
		{
			sample = null;
			return false;
		}
		sample = SampleAtPoint(pixelMapCoordinate.Value);
		return true;
	}

	public StreamMapSampleWithStream<TCoordinate> SampleAtPoint(PixelMapCoordinate streamMapPixelCoordinate)
	{
		if (sampleCache.TryGetValue(streamMapPixelCoordinate, out var value))
		{
			return value;
		}
		StreamMapBase<TCoordinate> streamMapBase = null;
		var (num, num2, num3) = MainStreamOfStreamSystem.SampleLayerAlphas(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		if (num > 0f)
		{
			streamMapBase = FindStreamWithStrongestAlpha(streamMapPixelCoordinate, StreamLayerType.bed);
		}
		else if (num2 > 0f)
		{
			streamMapBase = FindStreamWithStrongestAlpha(streamMapPixelCoordinate, StreamLayerType.bank);
		}
		else if (num3 > 0f)
		{
			streamMapBase = FindStreamWithStrongestAlpha(streamMapPixelCoordinate, StreamLayerType.valley);
		}
		if (streamMapBase == null)
		{
			StreamMapSampleWithStream<TCoordinate> streamMapSampleWithStream = new StreamMapSampleWithStream<TCoordinate>(GetUnaffectedSample(streamMapPixelCoordinate), null);
			sampleCache.Set(streamMapPixelCoordinate, streamMapSampleWithStream);
			return streamMapSampleWithStream;
		}
		float value2 = streamMapBase.CalculateDistanceFromValleyStart(streamMapPixelCoordinate);
		(int, float) tuple2 = streamMapBase.FindNearestCurvePointForWaterHeight(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z, value2);
		int item = tuple2.Item1;
		float item2 = tuple2.Item2;
		Vector2[] array = streamMapBase.CurvePoints;
		int num4 = item;
		if (num > 0f && streamMapBase.BedHistoricalPathIndex != null)
		{
			float num5 = streamMapBase.BedHistoricalPathIndex.SamplePoint((int)streamMapPixelCoordinate.X, (int)streamMapPixelCoordinate.Z);
			int pathIndex = (int)(num5 * 65535f);
			array = streamMapBase.GetCurvePointsForHistoricalPathIndex(pathIndex);
			num4 = StreamMapBase<TCoordinate>.FindNearestCurvePointOnPath(array, streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z).nearestIdx;
		}
		int num6 = Math.Min(num4 + WatershedsConfigAccess.WATER_FORWARD_OFFSET(streamMapBase.StreamType), array.Length - 1);
		WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(SmallStreamCoordinateTransformer.Vector2ToMapCoordinate(array[num6]));
		float streamWidthFactor = GetStreamWidthFactor(streamMapBase, item, item2);
		GetStreamInfluenceOnTerrain(streamMapPixelCoordinate, num, num2, num3, out var streamInfluenceOnTerrain, out var streamLayer, out var bankInfluenceModifier, out var bedInfluenceModifier, out var streamMouthFade);
		CalculateHeightDisplacement(streamMapPixelCoordinate, streamMapBase, num, item, streamLayer, bankInfluenceModifier, bedInfluenceModifier, streamMouthFade, out var regionBasedDisplacement, out var slopeBasedDisplacement, out var envelopeCarveDisplacement, out var totalHeightDisplacement, out var seaLevelFade);
		(WorldMapCoordinate?, WorldMapCoordinate?) tuple3 = FindNearestBankPoints(worldMapCoordinate, streamMapBase);
		WorldMapCoordinate? item3 = tuple3.Item1;
		WorldMapCoordinate? item4 = tuple3.Item2;
		WorldMapCoordinate? flowDirection = CalculateFlowDirection(streamMapBase, item);
		float backfillWaterBoost = 0f;
		float[] array2 = streamMapBase?.CurvePointBackfillBoosts;
		if (array2 != null && item >= 0 && item < array2.Length)
		{
			backfillWaterBoost = array2[item] * (1f - streamMouthFade);
		}
		StreamMapSample baseSample = new StreamMapSample
		{
			worldCoordinate = new WorldMapCoordinate((int)streamMapPixelCoordinate.X, (int)streamMapPixelCoordinate.Z),
			streamLayer = streamLayer,
			nearestPointOnCurveLine = worldMapCoordinate,
			nearestLeftBankPoint = item3,
			nearestRightBankPoint = item4,
			blockDistanceFromCentreStreamLine = item2,
			regionBasedDisplacement = regionBasedDisplacement,
			slopeBasedDisplacement = slopeBasedDisplacement,
			envelopeCarveDisplacement = envelopeCarveDisplacement,
			totalHeightDisplacement = totalHeightDisplacement,
			streamInfluenceOnTerrain = streamInfluenceOnTerrain,
			bedAlpha = num,
			bankAlpha = num2,
			valleyAlpha = num3,
			WidthFactor = streamWidthFactor,
			streamMouthFade = streamMouthFade,
			bankInfluenceModifier = (float)bankInfluenceModifier,
			bedInfluenceModifier = (float)bedInfluenceModifier,
			nearestCurvePointIndex = item,
			seaLevelFade = seaLevelFade,
			maxSteepnessNearby = (streamMapBase?.GetMaxSteepnessNearCurvePoint(item, WatershedsConfigAccess.RAPIDS_STEEPNESS_SEARCH_RADIUS(streamMapBase.StreamType)) ?? 0f),
			flowDirection = flowDirection,
			backfillWaterBoost = backfillWaterBoost
		};
		StreamMapSampleWithStream<TCoordinate> streamMapSampleWithStream2 = new StreamMapSampleWithStream<TCoordinate>(baseSample, streamMapBase);
		sampleCache.Set(streamMapPixelCoordinate, streamMapSampleWithStream2);
		return streamMapSampleWithStream2;
	}

	private static float GetStreamWidthFactor<TCoord>(StreamMapBase<TCoord> sampledStream, int nearestIdx, float minDistanceFromStreamCentre) where TCoord : IChunkCoordinate
	{
		float result = 0f;
		if (sampledStream.CurvePointDistancesToEnd != null && sampledStream.CurvePointDistancesToEnd.Length != 0)
		{
			float num = sampledStream.CurvePointDistancesToEnd[nearestIdx];
			float num2 = num + minDistanceFromStreamCentre;
			float num3 = sampledStream.CurvePointDistancesToEnd[^1];
			if (num3 > 0f)
			{
				float value = 1f - num2 / num3;
				result = Math.Clamp(value, 0f, 1f);
			}
		}
		return result;
	}

	private void GetStreamInfluenceOnTerrain(PixelMapCoordinate streamMapPixelCoordinate, float bedAlpha, float bankAlpha, float valleyAlpha, out float streamInfluenceOnTerrain, out StreamLayerType streamLayer, out double bankInfluenceModifier, out double bedInfluenceModifier, out float streamMouthFade)
	{
		float num = MainStreamOfStreamSystem.SamplePositionBetweenDrainAndSourceRatio(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		float num2 = num;
		float num3 = num;
		StreamType streamType = MainStreamOfStreamSystem.StreamType;
		float num4 = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_AT_SOURCE(streamType);
		float num5 = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_AT_ANCHOR(streamType);
		float num6 = num4;
		bankInfluenceModifier = num4 + num2 * (num5 - num4);
		bedInfluenceModifier = num4 + num3 * (num5 - num4);
		bankInfluenceModifier = Math.Clamp(bankInfluenceModifier, 0.0, 1.0);
		bedInfluenceModifier = Math.Clamp(bedInfluenceModifier, 0.0, 1.0);
		streamMouthFade = BlendedStreamMouthFade.SamplePointBilinear(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		float num7 = 1f - streamMouthFade;
		if (bedAlpha > 0f)
		{
			streamLayer = StreamLayerType.bed;
			float num8 = GameMath.Lerp((float)bankInfluenceModifier, (float)bedInfluenceModifier, bedAlpha);
			streamInfluenceOnTerrain = num8 * num7;
		}
		else if (bankAlpha > 0f)
		{
			streamLayer = StreamLayerType.bank;
			float num9 = GameMath.Lerp(num6, (float)bankInfluenceModifier, bankAlpha);
			streamInfluenceOnTerrain = num9 * num7;
		}
		else if (valleyAlpha > 0f)
		{
			streamLayer = StreamLayerType.valley;
			streamInfluenceOnTerrain = num6 * num7;
		}
		else
		{
			streamLayer = StreamLayerType.unaffected;
			streamInfluenceOnTerrain = 0f;
		}
	}

	private void CalculateHeightDisplacement(PixelMapCoordinate streamMapPixelCoordinate, StreamMapBase<TCoordinate> sampledStream, float bedAlpha, int nearestIdx, StreamLayerType streamLayer, double bankInfluenceModifier, double bedInfluenceModifier, float streamMouthFade, out float regionBasedDisplacement, out float slopeBasedDisplacement, out float envelopeCarveDisplacement, out float totalHeightDisplacement, out float seaLevelFade)
	{
		regionBasedDisplacement = (float)GetHeightDisplacement(streamMapPixelCoordinate, MainStreamOfStreamSystem, streamMouthFade, (float)bedInfluenceModifier, (float)bankInfluenceModifier, MainStreamOfStreamSystem.StreamType);
		slopeBasedDisplacement = 0f;
		if (streamLayer == StreamLayerType.bed && sampledStream?.CurvePointSmoothedSlopeDisplacements != null && nearestIdx >= 0 && nearestIdx < sampledStream.CurvePointSmoothedSlopeDisplacements.Length)
		{
			slopeBasedDisplacement = sampledStream.CurvePointSmoothedSlopeDisplacements[nearestIdx] * bedAlpha * (1f - streamMouthFade);
		}
		envelopeCarveDisplacement = 0f;
		if (streamLayer == StreamLayerType.bed && sampledStream?.CurvePointEnvelopeCarves != null && nearestIdx >= 0 && nearestIdx < sampledStream.CurvePointEnvelopeCarves.Length)
		{
			float upstreamBlocks = WatershedsConfigAccess.ENVELOPE_CARVE_EDGE_DELAY(sampledStream.StreamType) * (1f - bedAlpha);
			float num = sampledStream.SampleEnvelopeCarveShiftedUpstream(nearestIdx, upstreamBlocks);
			envelopeCarveDisplacement = num * bedAlpha * (1f - streamMouthFade);
		}
		float num2 = 0f;
		if (streamLayer == StreamLayerType.bed)
		{
			float num3 = 1f - streamMouthFade;
			float num4 = MainStreamOfStreamSystem.SampleBedAlpha(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
			if (num4 > 0f)
			{
				float val = MainStreamOfStreamSystem.SamplePoolDepthAtPixel(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z, num4);
				num2 = Math.Max(num2, val);
			}
			num2 *= num3;
		}
		seaLevelFade = 1f;
		float[] array = sampledStream?.CurvePointSeaLevelFades;
		if (array != null && nearestIdx >= 0 && nearestIdx < array.Length)
		{
			seaLevelFade = array[nearestIdx];
		}
		if (seaLevelFade < 1f)
		{
			float v = CalculateValleyDisplacement(streamMapPixelCoordinate, streamMouthFade);
			regionBasedDisplacement = GameMath.Lerp(v, regionBasedDisplacement, seaLevelFade);
			slopeBasedDisplacement *= seaLevelFade;
			envelopeCarveDisplacement *= seaLevelFade;
			num2 *= seaLevelFade;
		}
		totalHeightDisplacement = regionBasedDisplacement + slopeBasedDisplacement + envelopeCarveDisplacement + num2;
	}

	private float CalculateValleyDisplacement(PixelMapCoordinate streamMapPixelCoordinate, float streamMouthFade)
	{
		float num = WatershedsConfigAccess.STREAMVALLEY_MAXIMUM_DEPTH(MainStreamOfStreamSystem.StreamType);
		double x = MainStreamOfStreamSystem.SamplePositionBetweenDrainAndSourceRatio(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		double value = Math.Pow(x, 0.65);
		value = Math.Clamp(value, 0.0, 1.0);
		float num2 = 1f - streamMouthFade;
		return (float)((double)num * value * (double)num2);
	}

	private static double GetHeightDisplacement(PixelMapCoordinate streamMapPixelCoordinate, StreamMapBase<TCoordinate> map, float streamMouthFade, float bedInfluenceModifier, float bankInfluenceModifier, StreamType streamType)
	{
		float v = WatershedsConfigAccess.STREAMBED_MAXIMUM_DEPTH(streamType);
		float num = WatershedsConfigAccess.STREAMBANK_MAXIMUM_DEPTH(streamType);
		float num2 = WatershedsConfigAccess.STREAMVALLEY_MAXIMUM_DEPTH(streamType);
		double num3 = map.SamplePositionBetweenDrainAndSourceRatio(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		(float BedAlpha, float BankAlpha, float ValleyAlpha) tuple = map.SampleLayerAlphas(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		float item = tuple.BedAlpha;
		float item2 = tuple.BankAlpha;
		float item3 = tuple.ValleyAlpha;
		float num4 = 0.5f;
		double x = Math.Clamp(num3 + (double)num4, 0.0, 1.0);
		double x2 = Math.Clamp(num3 + (double)num4, 0.0, 1.0);
		double x3 = num3;
		double value = Math.Pow(x, 0.85) * (double)bedInfluenceModifier;
		double value2 = Math.Pow(x2, 0.85) * (double)bankInfluenceModifier;
		double value3 = Math.Pow(x3, 0.65);
		value = Math.Clamp(value, 0.0, 1.0);
		value2 = Math.Clamp(value2, 0.0, 1.0);
		value3 = Math.Clamp(value3, 0.0, 1.0);
		if (item < 0f || item > 1f || item2 < 0f || item2 > 1f || item3 < 0f || item3 > 1f)
		{
			throw new ArgumentException($"Opacity values must be between 0 and 1. Got bed: {item}, bank: {item2}, valley: {item3}");
		}
		double result = 0.0;
		float num5 = 1f - streamMouthFade;
		float num6 = GameMath.Lerp(num, v, item);
		float num7 = GameMath.Lerp(num2, num, item2);
		float num8 = num2 * item3;
		if (item > 0f && item <= 1f)
		{
			result = Math.Max((double)num6 * value * (double)num5, (double)num8 * value3 * (double)num5);
		}
		else if (item == 0f && item2 > 0f)
		{
			result = Math.Max((double)num7 * value2 * (double)num5, (double)num8 * value3 * (double)num5);
		}
		else if (item == 0f && item2 == 0f && item3 > 0f)
		{
			result = (double)num8 * value3 * (double)num5;
		}
		return result;
	}

	public (WorldMapCoordinate?, WorldMapCoordinate?) GetBankPointsForCurveIndex(int curvePointIndex, StreamMapBase<TCoordinate> sampledStream)
	{
		if (sampledStream == null || curvePointIndex < 0 || curvePointIndex >= sampledStream.CurvePoints.Length)
		{
			return (null, null);
		}
		Vector2 vector = sampledStream.CurvePoints[curvePointIndex];
		WorldMapCoordinate? nearestPointOnCurveLineForWaterHeight = coordinateTransformer.PixelToWorldCoordinate(SmallStreamCoordinateTransformer.Vector2ToMapCoordinate(vector));
		return FindNearestBankPoints(nearestPointOnCurveLineForWaterHeight, sampledStream);
	}

	private (WorldMapCoordinate?, WorldMapCoordinate?) FindNearestBankPoints(WorldMapCoordinate? nearestPointOnCurveLineForWaterHeight, StreamMapBase<TCoordinate> sampledStream)
	{
		if (!nearestPointOnCurveLineForWaterHeight.HasValue)
		{
			return (null, null);
		}
		if (bankPointsCache.TryGetValue(nearestPointOnCurveLineForWaterHeight.Value, out var value))
		{
			return value;
		}
		PixelMapCoordinate? pixelMapCoordinate = coordinateTransformer.WorldToPixelCoordinate(nearestPointOnCurveLineForWaterHeight.Value);
		if (!pixelMapCoordinate.HasValue)
		{
			return (null, null);
		}
		int item = sampledStream.FindNearestCurvePoint(pixelMapCoordinate.Value.X, pixelMapCoordinate.Value.Z).Item1;
		Vector2[] curvePoints = sampledStream.CurvePoints;
		Vector2 vector;
		if (item > 0)
		{
			vector = Vector2.Normalize(curvePoints[item - 1] - curvePoints[item]);
		}
		else
		{
			vector = ((item >= curvePoints.Length - 1) ? new Vector2(0f, -1f) : Vector2.Normalize(curvePoints[item] - curvePoints[item + 1]));
		}
		Vector2 value2 = new Vector2(vector.Y, 0f - vector.X);
		Vector2 value3 = new Vector2(0f - vector.Y, vector.X);
		int num = 100;
		WorldMapCoordinate? item2 = null;
		WorldMapCoordinate? item3 = null;
		float num2 = float.MaxValue;
		float num3 = float.MaxValue;
		for (int i = 1; i <= num; i++)
		{
			int num4 = (int)(Math.PI * 2.0 * (double)i);
			int num5 = Math.Max(8, num4 / 2);
			for (int j = 0; j < num5; j++)
			{
				float num6 = (float)(Math.PI * 2.0 * (double)j / (double)num5);
				int num7 = (int)pixelMapCoordinate.Value.X + (int)((double)i * Math.Cos(num6));
				int num8 = (int)pixelMapCoordinate.Value.Z + (int)((double)i * Math.Sin(num6));
				if (num7 < 0 || num7 >= widthPixels || num8 < 0 || num8 >= heightPixels)
				{
					continue;
				}
				float num9 = MainStreamOfStreamSystem.SampleBedAlpha(num7, num8);
				if (!(num9 <= 0.1f))
				{
					continue;
				}
				Vector2 value4 = new Vector2((float)num7 - pixelMapCoordinate.Value.X, (float)num8 - pixelMapCoordinate.Value.Z);
				float num10 = Vector2.Dot(value4, value3);
				float num11 = Vector2.Dot(value4, value2);
				float num12 = value4.Length();
				if (num10 > 0f && (num11 <= 0f || num10 > num11) && num12 < num2)
				{
					WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate(num7, num8));
					if (worldMapCoordinate.HasValue)
					{
						item2 = worldMapCoordinate.Value;
						num2 = num12;
					}
				}
				else if (num11 > 0f && num12 < num3)
				{
					WorldMapCoordinate? worldMapCoordinate2 = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate(num7, num8));
					if (worldMapCoordinate2.HasValue)
					{
						item3 = worldMapCoordinate2.Value;
						num3 = num12;
					}
				}
			}
			if (item2.HasValue && item3.HasValue && i > 10)
			{
				break;
			}
		}
		(WorldMapCoordinate?, WorldMapCoordinate?) tuple = (item2, item3);
		bankPointsCache.Set(nearestPointOnCurveLineForWaterHeight.Value, tuple);
		return tuple;
	}

	private WorldMapCoordinate? CalculateFlowDirection(StreamMapBase<TCoordinate> stream, int currentIndex)
	{
		if (stream == null || currentIndex < 0 || currentIndex >= stream.CurvePoints.Length)
		{
			return null;
		}
		int num = WatershedsConfigAccess.STREAM_WATER_PUSH_DOWNSTREAM_SAMPLE_DISTANCE(stream.StreamType);
		int num2 = WatershedsConfigAccess.STREAM_WATER_PUSH_UPSTREAM_SAMPLE_DISTANCE(stream.StreamType);
		int num3 = Math.Min(currentIndex + num2, stream.CurvePoints.Length - 1);
		Vector2 vector = stream.CurvePoints[num3];
		int num4 = Math.Max(0, currentIndex - num);
		Vector2 vector2 = stream.CurvePoints[num4];
		WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)vector.X, (int)vector.Y));
		WorldMapCoordinate? worldMapCoordinate2 = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)vector2.X, (int)vector2.Y));
		if (!worldMapCoordinate.HasValue || !worldMapCoordinate2.HasValue)
		{
			return null;
		}
		WorldMapCoordinate value = worldMapCoordinate.Value;
		WorldMapCoordinate value2 = worldMapCoordinate2.Value;
		int num5 = value2.X - value.X;
		int num6 = value2.Z - value.Z;
		float num7 = (float)Math.Sqrt(num5 * num5 + num6 * num6);
		if (num7 > 0.001f)
		{
			return new WorldMapCoordinate((int)((float)num5 / num7 * 1000f), (int)((float)num6 / num7 * 1000f));
		}
		return null;
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!_disposed)
		{
			if (disposing)
			{
				sampleCache?.Clear();
				bankPointsCache?.Clear();
				MainStreamOfStreamSystem?.Dispose();
			}
			_disposed = true;
		}
	}

	private static Color BlendColors(Color background, Color foreground, float foregroundAlpha)
	{
		float num = (float)(int)background.A / 255f;
		float num2 = foregroundAlpha + num * (1f - foregroundAlpha);
		if (num2 == 0f)
		{
			return Color.Transparent;
		}
		int red = (int)(((float)(int)foreground.R * foregroundAlpha + (float)(int)background.R * num * (1f - foregroundAlpha)) / num2);
		int green = (int)(((float)(int)foreground.G * foregroundAlpha + (float)(int)background.G * num * (1f - foregroundAlpha)) / num2);
		int blue = (int)(((float)(int)foreground.B * foregroundAlpha + (float)(int)background.B * num * (1f - foregroundAlpha)) / num2);
		int alpha = (int)(num2 * 255f);
		return Color.FromArgb(alpha, red, green, blue);
	}

	public Bitmap RenderToImage()
	{
		Bitmap bitmap = new Bitmap(widthPixels, heightPixels);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.Clear(Color.Transparent);
		PixelMapCoordinate pixelMapCoordinate = new PixelMapCoordinate(0f, 0f);
		PixelMapCoordinate pixelMapCoordinate2 = new PixelMapCoordinate(widthPixels, heightPixels);
		Color[,] array = new Color[widthPixels, heightPixels];
		for (int i = 0; i < heightPixels; i++)
		{
			for (int j = 0; j < widthPixels; j++)
			{
				array[j, i] = Color.Transparent;
			}
		}
		Color foreground = Color.FromArgb(255, 34, 139, 34);
		Color foreground2 = Color.FromArgb(255, 238, 232, 170);
		Color foreground3 = Color.FromArgb(255, 0, 0, 128);
		Color black = Color.Black;
		int num = (int)pixelMapCoordinate.Z;
		int num2 = (int)pixelMapCoordinate2.Z;
		int num3 = (int)pixelMapCoordinate.X;
		int num4 = (int)pixelMapCoordinate2.X;
		for (int k = num; k < num2; k += 256)
		{
			int num5 = Math.Min(k + 256, num2);
			for (int l = k; l < num5; l++)
			{
				for (int m = num3; m < num4; m++)
				{
					var (num6, num7, num8) = MainStreamOfStreamSystem.SampleLayerAlphas(m, l);
					if (num8 > 0f)
					{
						array[m, l] = BlendColors(array[m, l], foreground, num8);
					}
					if (num7 > 0f)
					{
						array[m, l] = BlendColors(array[m, l], foreground2, num7);
					}
					if (num6 > 0f)
					{
						array[m, l] = BlendColors(array[m, l], foreground3, num6);
					}
					float num9 = BlendedStreamMouthFade.SamplePointBilinear(m, l);
					if (num9 > 0f)
					{
						array[m, l] = BlendColors(array[m, l], black, num9);
					}
				}
			}
			MainStreamOfStreamSystem.TrimDecompressedLayerCaches();
		}
		DrawCoastalDrainArea(array);
		for (int n = 0; n < heightPixels; n++)
		{
			for (int num10 = 0; num10 < widthPixels; num10++)
			{
				bitmap.SetPixel(num10, n, array[num10, n]);
			}
		}
		using (Graphics g = Graphics.FromImage(bitmap))
		{
			DrawCoastalDrainWanderRadius(g);
			DrawDrainCoastline(g);
			MainStreamOfStreamSystem.DebugMapDrawChunkPoints(g, Color.Red, Color.Black);
		}
		return bitmap;
	}

	private bool TryGetCoastalDrainArea(out Vector2 mouthPixel, out float radiusPixels)
	{
		mouthPixel = Vector2.Zero;
		radiusPixels = 0f;
		if (!MainStreamOfStreamSystem.AllowsMouthDrainMigration || MainStreamOfStreamSystem.CurvePoints == null || MainStreamOfStreamSystem.CurvePoints.Length == 0)
		{
			return false;
		}
		float num = ((!MainStreamOfStreamSystem.BraidedStreamEnabled) ? WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS : WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS);
		if (num <= 0f)
		{
			return false;
		}
		mouthPixel = MainStreamOfStreamSystem.CurvePoints[0];
		radiusPixels = num / (float)coordinateTransformer.BlockColumnsPerPixel;
		return radiusPixels > 0.5f;
	}

	private void DrawCoastalDrainArea(Color[,] pixelBuffer)
	{
		if (!TryGetCoastalDrainArea(out var mouthPixel, out var radiusPixels))
		{
			return;
		}
		WatershedsGenTerra watershedsGenTerra = WatershedsMod.Instance?.watershedsGenTerra;
		if (watershedsGenTerra == null)
		{
			return;
		}
		int seaLevel = WatershedsMod.SeaLevel;
		float num = radiusPixels * radiusPixels;
		int num2 = Math.Max(0, (int)(mouthPixel.X - radiusPixels));
		int num3 = Math.Min(widthPixels - 1, (int)(mouthPixel.X + radiusPixels));
		int num4 = Math.Max(0, (int)(mouthPixel.Y - radiusPixels));
		int num5 = Math.Min(heightPixels - 1, (int)(mouthPixel.Y + radiusPixels));
		Color foreground = Color.FromArgb(255, 220, 0, 0);
		for (int i = num4; i <= num5; i++)
		{
			for (int j = num2; j <= num3; j++)
			{
				float num6 = (float)j - mouthPixel.X;
				float num7 = (float)i - mouthPixel.Y;
				if (num6 * num6 + num7 * num7 > num)
				{
					continue;
				}
				WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate(j, i));
				if (worldMapCoordinate.HasValue)
				{
					float num8 = seaLevel - watershedsGenTerra.GetPostErosionBlockColumnHeight(worldMapCoordinate.Value);
					if (!(num8 <= 0f))
					{
						float foregroundAlpha = Math.Clamp(num8 / 24f, 0.15f, 0.85f) * 0.25f;
						pixelBuffer[j, i] = BlendColors(pixelBuffer[j, i], foreground, foregroundAlpha);
					}
				}
			}
		}
	}

	private void DrawCoastalDrainWanderRadius(Graphics g)
	{
		if (!TryGetCoastalDrainArea(out var mouthPixel, out var radiusPixels))
		{
			return;
		}
		using Pen pen = new Pen(Color.FromArgb(200, 255, 70, 70), 1f);
		g.DrawEllipse(pen, mouthPixel.X - radiusPixels, mouthPixel.Y - radiusPixels, radiusPixels * 2f, radiusPixels * 2f);
	}

	private void DrawDrainCoastline(Graphics g)
	{
		IReadOnlyList<Vector2> readOnlyList = (MainStreamOfStreamSystem?.GetDebugDrainCoastline())?.Points;
		if (readOnlyList == null || readOnlyList.Count < 2)
		{
			return;
		}
		PointF[] array = new PointF[readOnlyList.Count];
		for (int i = 0; i < readOnlyList.Count; i++)
		{
			array[i] = new PointF(readOnlyList[i].X, readOnlyList[i].Y);
		}
		using Pen pen = new Pen(Color.FromArgb(255, 220, 20, 20), 2f);
		g.DrawLines(pen, array);
	}
}
