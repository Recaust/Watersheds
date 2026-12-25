using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Threading.Tasks;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public abstract class StreamMapBase<TCoordinate> : IDisposable where TCoordinate : IChunkCoordinate
{
	internal readonly record struct WidthChangeSection(int StartIndex, int Length, float DistanceFromSourceInChunks);

	internal readonly record struct SectionWidths(float Bed, float Bank, float ValleyInner, float ValleyOuter, float UnionRadius);

	private bool disposed;

	protected readonly ConcurrentHashSet<StreamChunkSection<TCoordinate>> streamMapChunkSections;

	protected readonly int chunksInMapRowOrColumn;

	protected readonly StreamCoordinateTransformerBase<TCoordinate> coordinateTransformer;

	protected readonly float pixelScaleFactor;

	private Dictionary<(int, int), float> heightRangeByChunk;

	protected bool meanderingDeferred;

	protected Vector2[] originalBezierPoints;

	protected int currentMeanderIteration;

	protected Vector2[] firstIterationCurvePoints;

	private CoastlinePolyline drainCoastline;

	private bool drainCoastlineBuilt;

	protected readonly bool meanderingEnabled;

	protected readonly bool braidedStreamEnabled;

	protected readonly bool meanderDirectionFlipped;

	protected readonly int drainX;

	protected readonly int drainZ;

	protected int meanderingChunkPointCount;

	protected float meanderingMouthFadeDistance;

	protected float meanderingSourceFadeDistance;

	private VirtualStreamRasterSource<TCoordinate> virtualRasterSource;

	public int[] UpstreamBankHeightCeiling;

	public readonly object UpstreamBankHeightCeilingLock = new object();

	protected Vector2[] restoredChunkPointDebugPixels;

	protected float StreambedWidthAtAnchor => WatershedsConfigAccess.STREAM_BED_WIDTH_AT_ANCHOR(StreamType) * pixelScaleFactor;

	protected float BankWidthAtAnchor => WatershedsConfigAccess.STREAM_BANK_WIDTH_AT_ANCHOR(StreamType) * pixelScaleFactor;

	protected float ValleyWidthAtAnchor => WatershedsConfigAccess.STREAM_VALLEY_WIDTH_AT_ANCHOR(StreamType) * pixelScaleFactor;

	protected float MinimumBedWidth => WatershedsConfigAccess.STREAM_MINIMUM_BED_WIDTH(StreamType) * pixelScaleFactor;

	protected float MinimumBankWidth => WatershedsConfigAccess.STREAM_MINIMUM_BANK_WIDTH(StreamType) * pixelScaleFactor;

	protected float StreamScalingAnchorLength
	{
		get
		{
			int num = Math.Max(1, coordinateTransformer.ChunkSize / 32);
			float num2 = (float)WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH / (float)num;
			if (!(num2 <= 0f))
			{
				return num2;
			}
			return 1f;
		}
	}

	public bool DistributaryFanApplied { get; protected set; }

	protected virtual bool AllowMouthDrainMigration => false;

	public bool AllowsMouthDrainMigration => AllowMouthDrainMigration;

	protected virtual bool StreamDrainsIntoOcean => false;

	public bool StreamDrainsToOcean => StreamDrainsIntoOcean;

	public StreamCoordinateTransformerBase<TCoordinate> CoordinateTransformer => coordinateTransformer;

	public bool MeanderingEnabled => meanderingEnabled;

	public bool BraidedStreamEnabled => braidedStreamEnabled;

	public StreamType StreamType
	{
		get
		{
			if (!meanderingEnabled)
			{
				return StreamType.Straight;
			}
			if (!braidedStreamEnabled)
			{
				return StreamType.Meandering;
			}
			return StreamType.Braided;
		}
	}

	public bool MeanderDirectionFlipped => meanderDirectionFlipped;

	public int DrainX => drainX;

	public int DrainZ => drainZ;

	public IStreamMapLayer BedHistoricalPathIndex { get; set; }

	public StreamChunkSection<TCoordinate>[] ChunkPoints { get; set; }

	public Vector2[] CurvePoints { get; set; }

	public List<Vector2[]> HistoricalCurvePoints { get; protected set; }

	public float[] CurvePointDistancesToEnd { get; set; }

	public int[] CurvePointRawTerrainHeights { get; set; }

	public float[] CurvePointSmoothedHeightDifferences { get; set; }

	public float[] CurvePointSmoothedSlopeDisplacements { get; set; }

	public float[] CurvePointPoolDepths { get; set; }

	public float[] SectionBedWidthBoosts { get; set; }

	public float[] CurvePointEnvelopeCarves { get; set; }

	public float[] CurvePointBackfillBoosts { get; set; }

	public float[] CurvePointSeaLevelFades { get; set; }

	public float ParentConnectionBedFloor { get; protected set; } = float.NegativeInfinity;

	public int WidthPixels { get; }

	public int HeightPixels { get; }

	public int MaxStreamSizeInChunks { get; }

	public int MapSize { get; }

	public int ChunkSize { get; }

	protected int EffectiveChunkPointCount => ChunkPoints.Length * (coordinateTransformer.ChunkSize / 32);

	private float MeanderResamplePointSpacingMultiplier
	{
		get
		{
			if (ChunkSize < 128)
			{
				return 1f;
			}
			return Math.Max(1f, WatershedsConfigAccess.MASSIVE_CURVE_POINT_SPACING_MULTIPLIER);
		}
	}

	private int DeferredMeanderIterationTarget
	{
		get
		{
			if (!braidedStreamEnabled)
			{
				return WatershedsConfigAccess.MEANDERING_ITERATIONS;
			}
			return WatershedsConfigAccess.BRAIDED_MEANDERING_ITERATIONS;
		}
	}

	public int CurrentMeanderIteration => currentMeanderIteration;

	public bool IsMeanderingComplete => currentMeanderIteration >= (braidedStreamEnabled ? WatershedsConfigAccess.BRAIDED_MEANDERING_ITERATIONS : WatershedsConfigAccess.MEANDERING_ITERATIONS);

	public int TotalPathCount => (HistoricalCurvePoints?.Count ?? 0) + 1;

	protected virtual IStreamMapLayer StreamMouthFadeLayer => null;

	public IStreamMapLayer Proximity { get; protected set; }

	public IStreamMapLayer PositionRatio { get; protected set; }

	public int ChunkPointCount { get; protected set; }

	private int NumberOfWidthChangeSections => ChunkPointCount * 8;

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!disposed)
		{
			if (disposing)
			{
				Proximity?.Dispose();
				PositionRatio?.Dispose();
				BedHistoricalPathIndex?.Dispose();
				virtualRasterSource?.Dispose();
			}
			disposed = true;
		}
	}

	protected StreamMapBase(ConcurrentHashSet<StreamChunkSection<TCoordinate>> streamMapChunkSections, StreamCoordinateTransformerBase<TCoordinate> coordinateTransformer, int maxStreamSizeInChunks, int drainX, int drainZ, (int X, int Z) streamTypeSourceDrain, bool deferMeandering = false)
	{
		meanderingDeferred = deferMeandering;
		this.streamMapChunkSections = streamMapChunkSections;
		this.coordinateTransformer = coordinateTransformer;
		MaxStreamSizeInChunks = maxStreamSizeInChunks;
		this.drainX = drainX;
		this.drainZ = drainZ;
		meanderingEnabled = WatershedsConfigAccess.IsMeanderingEnabled(streamTypeSourceDrain.X, streamTypeSourceDrain.Z);
		braidedStreamEnabled = WatershedsConfigAccess.IsBraidedStreamEnabled(streamTypeSourceDrain.X, streamTypeSourceDrain.Z);
		meanderDirectionFlipped = WatershedsConfigAccess.IsMeanderDirectionFlipped(drainX, drainZ);
		ChunkSize = this.coordinateTransformer.ChunkSize;
		chunksInMapRowOrColumn = MaxStreamSizeInChunks * 2 + 1;
		WidthPixels = (HeightPixels = chunksInMapRowOrColumn * ChunkSize / this.coordinateTransformer.BlockColumnsPerPixel);
		MapSize = (MaxStreamSizeInChunks * 2 + 1) * ChunkSize;
		pixelScaleFactor = 1f / (float)this.coordinateTransformer.BlockColumnsPerPixel;
	}

	protected StreamMapBase(StreamCoordinateTransformerBase<TCoordinate> coordinateTransformer, int maxStreamSizeInChunks, int drainX, int drainZ, (int X, int Z) streamTypeSourceDrain)
	{
		meanderingDeferred = false;
		streamMapChunkSections = null;
		this.coordinateTransformer = coordinateTransformer;
		MaxStreamSizeInChunks = maxStreamSizeInChunks;
		this.drainX = drainX;
		this.drainZ = drainZ;
		meanderingEnabled = WatershedsConfigAccess.IsMeanderingEnabled(streamTypeSourceDrain.X, streamTypeSourceDrain.Z);
		braidedStreamEnabled = WatershedsConfigAccess.IsBraidedStreamEnabled(streamTypeSourceDrain.X, streamTypeSourceDrain.Z);
		meanderDirectionFlipped = WatershedsConfigAccess.IsMeanderDirectionFlipped(drainX, drainZ);
		ChunkSize = this.coordinateTransformer.ChunkSize;
		chunksInMapRowOrColumn = MaxStreamSizeInChunks * 2 + 1;
		WidthPixels = (HeightPixels = chunksInMapRowOrColumn * ChunkSize / this.coordinateTransformer.BlockColumnsPerPixel);
		MapSize = (MaxStreamSizeInChunks * 2 + 1) * ChunkSize;
		pixelScaleFactor = 1f / (float)this.coordinateTransformer.BlockColumnsPerPixel;
	}

	protected virtual Task CreateStreamMouthLayerTask()
	{
		return null;
	}

	protected virtual Action CreateStreamMouthLayerAction()
	{
		return null;
	}

	public void TrimDecompressedLayerCaches()
	{
		Proximity?.TrimDecompressedChunks();
		PositionRatio?.TrimDecompressedChunks();
		BedHistoricalPathIndex?.TrimDecompressedChunks();
	}

	protected void GenerateStreamMap(TCoordinate startCoordinate, WorldMapCoordinate? lowestPointWorldCoordinate = null, StreamProfilingData profilingData = null)
	{
		DateTime now = DateTime.Now;
		ChunkPoints = GenerateChunkPoints(startCoordinate, lowestPointWorldCoordinate);
		ChunkPointCount = ChunkPoints?.Length ?? 0;
		if (profilingData != null)
		{
			profilingData.ChunkPointsTimeMs = (DateTime.Now - now).TotalMilliseconds;
		}
		if (ChunkPoints == null || ChunkPoints.Length < 2)
		{
			throw new InvalidOperationException($"Cannot generate stream map for stream on drain ({drainX}, {drainZ}) because it only has {ChunkPoints?.Length ?? 0} chunk points.");
		}
		if (profilingData != null)
		{
			profilingData.CurveGeneration = new CurveGenerationProfilingData();
		}
		CurvePoints = GenerateCurvePoints(profilingData?.CurveGeneration);
		ApplyDistributaryFanIfApplicible();
		DateTime now2 = DateTime.Now;
		CurvePointDistancesToEnd = CalculateCurvePointDistances();
		if (profilingData != null)
		{
			profilingData.DistanceCalculationTimeMs = (DateTime.Now - now2).TotalMilliseconds;
		}
		CalculateCurvinessDerivedData();
		if (profilingData != null)
		{
			profilingData.LayerComputation = new LayerComputationProfilingData();
		}
		ComputeLayers(profilingData?.LayerComputation);
		DateTime now3 = DateTime.Now;
		CurvePointRawTerrainHeights = GetSampledCurvePointTerrainHeights();
		CurvePointSmoothedHeightDifferences = CalculateSmoothTerrainHeightDifferences();
		CurvePointSmoothedSlopeDisplacements = CalculateSmoothedCurveSlopeDisplacements();
		CurvePointEnvelopeCarves = CalculateCurvePointEnvelopeCarves();
		CurvePointBackfillBoosts = CalculateCurvePointBackfillBoosts();
		CurvePointSeaLevelFades = CalculateCurvePointSeaLevelFades();
		if (profilingData != null)
		{
			profilingData.TerrainSamplingTimeMs = (DateTime.Now - now3).TotalMilliseconds;
		}
	}

	protected virtual StreamChunkSection<TCoordinate>[] GenerateChunkPoints(TCoordinate startCoordinate, WorldMapCoordinate? lowestPointWorldCoordinate = null)
	{
		StreamChunkSection<TCoordinate>[] orderedSections = StreamPathUtility.OrderChunkSections(startCoordinate, streamMapChunkSections);
		return StreamPathUtility.TransformToChunkPoints(orderedSections, lowestPointWorldCoordinate, coordinateTransformer.WorldChunkToStreamMapCoordinate, coordinateTransformer.WorldToPixelCoordinate, coordinateTransformer.BlockColumnsPerPixel);
	}

	protected Vector2[] GenerateCurvePoints(CurveGenerationProfilingData profilingData = null)
	{
		int num = coordinateTransformer.ChunkSize / 32;
		StreamChunkSection<TCoordinate>[] array = ChunkPoints;
		if (num > 1)
		{
			array = InterpolateControlPoints(ChunkPoints, num);
		}
		int numPoints = (array.Length + 2) * 32;
		DateTime now = DateTime.Now;
		Vector2[] baseBezierCurvePoints = BezierCurveUtility.ComputeCurve(array, numPoints);
		if (profilingData != null)
		{
			profilingData.BezierComputationTimeMs = (DateTime.Now - now).TotalMilliseconds;
		}
		return GenerateNaturalPathVariation(baseBezierCurvePoints, profilingData);
	}

	private static StreamChunkSection<TCoordinate>[] InterpolateControlPoints(StreamChunkSection<TCoordinate>[] chunkPoints, int pointMultiplier)
	{
		if (chunkPoints.Length < 2 || pointMultiplier <= 1)
		{
			return chunkPoints;
		}
		int num = chunkPoints.Length * pointMultiplier;
		StreamChunkSection<TCoordinate>[] array = new StreamChunkSection<TCoordinate>[num];
		for (int i = 0; i < num; i++)
		{
			float num2 = (float)i / (float)(num - 1);
			float num3 = num2 * (float)(chunkPoints.Length - 1);
			int num4 = Math.Min((int)num3, chunkPoints.Length - 2);
			float num5 = num3 - (float)num4;
			StreamChunkSection<TCoordinate> streamChunkSection = chunkPoints[num4];
			StreamChunkSection<TCoordinate> streamChunkSection2 = chunkPoints[num4 + 1];
			int num6 = (int)(streamChunkSection.streamMapCoordinate.Value.X + num5 * (streamChunkSection2.streamMapCoordinate.Value.X - streamChunkSection.streamMapCoordinate.Value.X));
			int num7 = (int)(streamChunkSection.streamMapCoordinate.Value.Z + num5 * (streamChunkSection2.streamMapCoordinate.Value.Z - streamChunkSection.streamMapCoordinate.Value.Z));
			PixelMapCoordinate value = new PixelMapCoordinate(num6, num7);
			float heightRange = streamChunkSection.heightRange + num5 * (streamChunkSection2.heightRange - streamChunkSection.heightRange);
			double flow = streamChunkSection.flow + (double)num5 * (streamChunkSection2.flow - streamChunkSection.flow);
			array[i] = new StreamChunkSection<TCoordinate>(streamChunkSection.worldChunkCoordinate, heightRange, flow, value);
		}
		return array;
	}

	protected Vector2[] GenerateNaturalPathVariation(Vector2[] baseBezierCurvePoints, CurveGenerationProfilingData profilingData = null)
	{
		Vector2[] array = baseBezierCurvePoints;
		originalBezierPoints = baseBezierCurvePoints;
		if (meanderingEnabled || WatershedsConfigAccess.STRAIGHT_STREAM_MEANDER_ITERATIONS > 0)
		{
			if (profilingData != null)
			{
				profilingData.Meandering = new MeanderingProfilingData();
			}
			if (meanderingEnabled && meanderingDeferred)
			{
				InitializeMeanderingSettings();
				currentMeanderIteration = 0;
			}
			else
			{
				array = ApplySineGeneratedCurveMeandering(array, baseBezierCurvePoints, profilingData?.Meandering);
			}
		}
		return array;
	}

	private (float mouthFadeDistance, float sourceFadeDistance) CalculateMeanderFadeDistances(int effectiveChunkPointCount, bool isBraided)
	{
		float num = (float)effectiveChunkPointCount / (float)WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH;
		float num2 = (isBraided ? WatershedsConfigAccess.BRAIDED_MOUTH_FADE_DISTANCE_AT_ANCHOR : WatershedsConfigAccess.MEANDERING_MOUTH_FADE_DISTANCE_AT_ANCHOR);
		float num3 = (isBraided ? WatershedsConfigAccess.BRAIDED_SOURCE_FADE_DISTANCE_AT_ANCHOR : WatershedsConfigAccess.MEANDERING_SOURCE_FADE_DISTANCE_AT_ANCHOR);
		return (mouthFadeDistance: num2 * num * pixelScaleFactor, sourceFadeDistance: num3 * num * pixelScaleFactor);
	}

	protected void InitializeMeanderingSettings()
	{
		meanderingChunkPointCount = EffectiveChunkPointCount;
		(float, float) tuple = CalculateMeanderFadeDistances(meanderingChunkPointCount, braidedStreamEnabled);
		meanderingMouthFadeDistance = tuple.Item1;
		meanderingSourceFadeDistance = tuple.Item2;
		HistoricalCurvePoints = new List<Vector2[]>();
		firstIterationCurvePoints = null;
	}

	private bool ShouldCaptureHistoricalIteration(int completedIterations, int totalIterations)
	{
		if (StreamType != StreamType.Braided)
		{
			return false;
		}
		int bRAIDED_STREAM_HISTORICAL_ITERATIONS = WatershedsConfigAccess.BRAIDED_STREAM_HISTORICAL_ITERATIONS;
		if (bRAIDED_STREAM_HISTORICAL_ITERATIONS <= 0)
		{
			return false;
		}
		int num = Math.Max(1, WatershedsConfigAccess.BRAIDED_STREAM_CAPTURE_GAP);
		int num2 = totalIterations - 1 - completedIterations;
		if (num2 >= 0 && num2 % num == 0)
		{
			return num2 / num < bRAIDED_STREAM_HISTORICAL_ITERATIONS;
		}
		return false;
	}

	public bool ApplySingleMeanderIteration(MeanderingAlgorithm.MeanderingProfile methodTiming = null)
	{
		if (!meanderingEnabled || !meanderingDeferred)
		{
			return false;
		}
		int deferredMeanderIterationTarget = DeferredMeanderIterationTarget;
		if (currentMeanderIteration >= deferredMeanderIterationTarget)
		{
			return false;
		}
		if (meanderingChunkPointCount <= 0 || WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH <= 0)
		{
			return false;
		}
		CurvePoints = MeanderingAlgorithm.ApplyMeandering(CurvePoints, 1, meanderingChunkPointCount, StreambedWidthAtAnchor, pixelScaleFactor, meanderingMouthFadeDistance, meanderingSourceFadeDistance, HeightDifferenceCallback, originalBezierPoints, braidedStreamEnabled, methodTiming, meanderDirectionFlipped, AllowMouthDrainMigration, DrainTerrainHeightCallback, WatershedsMod.SeaLevel, ShoreTangentCallback, StreamDrainsIntoOcean, EnsureDrainCoastline(meanderingMouthFadeDistance), firstIterationCurvePoints, MeanderResamplePointSpacingMultiplier);
		currentMeanderIteration++;
		if (currentMeanderIteration == 1)
		{
			firstIterationCurvePoints = CurvePoints;
		}
		if (ShouldCaptureHistoricalIteration(currentMeanderIteration, deferredMeanderIterationTarget))
		{
			HistoricalCurvePoints.Add((Vector2[])CurvePoints.Clone());
		}
		bool flag = currentMeanderIteration < deferredMeanderIterationTarget;
		if (!flag)
		{
			firstIterationCurvePoints = null;
		}
		return flag;
	}

	public void RecomputeCurveDerivedData()
	{
		CurvePointDistancesToEnd = CalculateCurvePointDistances();
		CalculateCurvinessDerivedData();
		ComputeLayers();
		CurvePointRawTerrainHeights = GetSampledCurvePointTerrainHeights();
		CurvePointSmoothedHeightDifferences = CalculateSmoothTerrainHeightDifferences();
		CurvePointSmoothedSlopeDisplacements = CalculateSmoothedCurveSlopeDisplacements();
		RecalculateCarveAndWaterCurveData();
	}

	public void RecalculateCarveAndWaterCurveData()
	{
		CurvePointEnvelopeCarves = CalculateCurvePointEnvelopeCarves();
		CurvePointBackfillBoosts = CalculateCurvePointBackfillBoosts();
		CurvePointSeaLevelFades = CalculateCurvePointSeaLevelFades();
	}

	protected Vector2[] ApplySineGeneratedCurveMeandering(Vector2[] points, Vector2[] originalBezierPoints, MeanderingProfilingData profilingData = null)
	{
		if (points.Length < 3)
		{
			return points;
		}
		bool isBraided = StreamType == StreamType.Braided;
		int num = StreamType switch
		{
			StreamType.Braided => WatershedsConfigAccess.BRAIDED_MEANDERING_ITERATIONS, 
			StreamType.Meandering => WatershedsConfigAccess.MEANDERING_ITERATIONS, 
			StreamType.Straight => WatershedsConfigAccess.STRAIGHT_STREAM_MEANDER_ITERATIONS, 
			_ => throw new NotImplementedException(), 
		};
		int effectiveChunkPointCount = EffectiveChunkPointCount;
		(float mouthFadeDistance, float sourceFadeDistance) tuple = CalculateMeanderFadeDistances(effectiveChunkPointCount, isBraided);
		float item = tuple.mouthFadeDistance;
		float item2 = tuple.sourceFadeDistance;
		meanderingMouthFadeDistance = item;
		Vector2[] array = points;
		MeanderingAlgorithm.MeanderingProfile meanderingProfile = ((profilingData != null) ? new MeanderingAlgorithm.MeanderingProfile() : null);
		HistoricalCurvePoints = new List<Vector2[]>();
		firstIterationCurvePoints = null;
		for (int i = 0; i < num; i++)
		{
			DateTime now = DateTime.Now;
			array = MeanderingAlgorithm.ApplyMeandering(array, 1, effectiveChunkPointCount, StreambedWidthAtAnchor, pixelScaleFactor, item, item2, HeightDifferenceCallback, originalBezierPoints, isBraided, meanderingProfile, meanderDirectionFlipped, AllowMouthDrainMigration, DrainTerrainHeightCallback, WatershedsMod.SeaLevel, ShoreTangentCallback, StreamDrainsIntoOcean, EnsureDrainCoastline(item), firstIterationCurvePoints, MeanderResamplePointSpacingMultiplier);
			if (i == 0)
			{
				firstIterationCurvePoints = array;
			}
			int completedIterations = i + 1;
			if (ShouldCaptureHistoricalIteration(completedIterations, num))
			{
				HistoricalCurvePoints.Add((Vector2[])array.Clone());
			}
			if (profilingData != null)
			{
				double totalMilliseconds = (DateTime.Now - now).TotalMilliseconds;
				profilingData.IterationTimesMs.Add(totalMilliseconds);
			}
		}
		if (profilingData != null && meanderingProfile != null)
		{
			profilingData.SineGenerationTimeMs = meanderingProfile.SineGenerationTimeMs;
			profilingData.BitangentDisplacementTimeMs = meanderingProfile.BitangentDisplacementTimeMs;
			profilingData.OxbowCutoffTimeMs = meanderingProfile.OxbowCutoffTimeMs;
			profilingData.SmoothingTimeMs = meanderingProfile.SmoothingTimeMs;
			profilingData.BlendStepsTimeMs = meanderingProfile.BlendStepsTimeMs;
			profilingData.ResampleTimeMs = meanderingProfile.ResampleTimeMs;
		}
		firstIterationCurvePoints = null;
		return array;
	}

	public CurveGeometrySummary BuildCurveGeometrySummary()
	{
		CurveGeometrySummary curveGeometrySummary = new CurveGeometrySummary
		{
			CurvePointCount = (CurvePoints?.Length ?? 0),
			MapWidthPixels = WidthPixels,
			MapHeightPixels = HeightPixels
		};
		Vector2[] curvePoints = CurvePoints;
		if (curvePoints == null || curvePoints.Length == 0)
		{
			return curveGeometrySummary;
		}
		float num = float.MaxValue;
		float num2 = float.MaxValue;
		float num3 = float.MinValue;
		float num4 = float.MinValue;
		int num5 = 0;
		int num6 = 0;
		int num7 = 0;
		float num8 = -1f;
		int num9 = 0;
		for (int i = 0; i < curvePoints.Length; i++)
		{
			Vector2 vector = curvePoints[i];
			if (!float.IsFinite(vector.X) || !float.IsFinite(vector.Y))
			{
				num7++;
				continue;
			}
			num = MathF.Min(num, vector.X);
			num2 = MathF.Min(num2, vector.Y);
			num3 = MathF.Max(num3, vector.X);
			num4 = MathF.Max(num4, vector.Y);
			if (vector.X < 0f || vector.Y < 0f || vector.X >= (float)WidthPixels || vector.Y >= (float)HeightPixels)
			{
				num5++;
			}
			if (MathF.Abs(vector.X) < 2f && MathF.Abs(vector.Y) < 2f)
			{
				num6++;
			}
			if (i > 0)
			{
				float num10 = Vector2.Distance(curvePoints[i - 1], curvePoints[i]);
				if (float.IsFinite(num10) && num10 > num8)
				{
					num8 = num10;
					num9 = i - 1;
				}
			}
		}
		curveGeometrySummary.MinPixelX = ((num == float.MaxValue) ? 0f : num);
		curveGeometrySummary.MinPixelZ = ((num2 == float.MaxValue) ? 0f : num2);
		curveGeometrySummary.MaxPixelX = ((num3 == float.MinValue) ? 0f : num3);
		curveGeometrySummary.MaxPixelZ = ((num4 == float.MinValue) ? 0f : num4);
		curveGeometrySummary.OffMapPointCount = num5;
		curveGeometrySummary.NearCornerPointCount = num6;
		curveGeometrySummary.NonFinitePointCount = num7;
		curveGeometrySummary.LargestSegmentLengthPixels = ((num8 < 0f) ? 0f : num8);
		curveGeometrySummary.LargestSegmentStartIndex = num9;
		curveGeometrySummary.MouthWorld = PixelToWorldOrDefault(curvePoints[0]);
		curveGeometrySummary.SourceWorld = PixelToWorldOrDefault(curvePoints[^1]);
		curveGeometrySummary.LargestSegmentFromWorld = PixelToWorldOrDefault(curvePoints[num9]);
		curveGeometrySummary.LargestSegmentToWorld = PixelToWorldOrDefault(curvePoints[Math.Min(num9 + 1, curvePoints.Length - 1)]);
		return curveGeometrySummary;
	}

	private WorldMapCoordinate PixelToWorldOrDefault(Vector2 pixel)
	{
		if (float.IsFinite(pixel.X) && float.IsFinite(pixel.Y) && TryPixelToWorldCoordinateClamped(pixel.X, pixel.Y, out var worldCoordinate))
		{
			return worldCoordinate;
		}
		return default;
	}

	protected bool TryPixelToWorldCoordinateClamped(float pixelX, float pixelZ, out WorldMapCoordinate worldCoordinate)
	{
		WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate(pixelX, pixelZ));
		if (!worldMapCoordinate.HasValue)
		{
			float x = Math.Clamp(pixelX, 0f, coordinateTransformer.WidthPixels - 1);
			float z = Math.Clamp(pixelZ, 0f, coordinateTransformer.HeightPixels - 1);
			worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate(x, z));
		}
		worldCoordinate = worldMapCoordinate.GetValueOrDefault();
		return worldMapCoordinate.HasValue;
	}

	private float HeightDifferenceCallback(Vector2 curvePointPixel)
	{
		if (!TryPixelToWorldCoordinateClamped(curvePointPixel.X, curvePointPixel.Y, out var worldCoordinate))
		{
			return 0f;
		}
		TCoordinate centerCoordinate = coordinateTransformer.WorldToMapChunkCoordinate(worldCoordinate);
		(int, int) key = (centerCoordinate.X, centerCoordinate.Z);
		if (heightRangeByChunk == null)
		{
			heightRangeByChunk = new Dictionary<(int, int), float>();
		}
		if (heightRangeByChunk.TryGetValue(key, out var value))
		{
			return value;
		}
		int radius = (braidedStreamEnabled ? WatershedsConfigAccess.BRAIDED_STEEP_TERRAIN_SEARCH_RADIUS : WatershedsConfigAccess.MEANDERING_STEEP_TERRAIN_STRAIGHTENING_SEARCH_RADIUS);
		float maxHeightRangeInManhattanRadius = GetMaxHeightRangeInManhattanRadius(centerCoordinate, radius);
		heightRangeByChunk[key] = maxHeightRangeInManhattanRadius;
		return maxHeightRangeInManhattanRadius;
	}

	private float DrainTerrainHeightCallback(Vector2 curvePointPixel)
	{
		WatershedsGenTerra watershedsGenTerra = WatershedsMod.Instance?.watershedsGenTerra;
		if (watershedsGenTerra == null)
		{
			return float.MinValue;
		}
		if (!TryPixelToWorldCoordinateClamped(curvePointPixel.X, curvePointPixel.Y, out var worldCoordinate))
		{
			return float.MinValue;
		}
		return watershedsGenTerra.GetPostErosionBlockColumnHeight(worldCoordinate);
	}

	private Vector2? ShoreTangentCallback(Vector2 mouthPixel)
	{
		return FindShoreTangentAt(mouthPixel, braidedStreamEnabled ? WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS : WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS);
	}

	private Vector2? FindShoreTangentAt(Vector2 samplePixel, float radiusBlocks)
	{
		if (radiusBlocks <= 0.0001f)
		{
			return null;
		}
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage == null)
		{
			return null;
		}
		PixelMapCoordinate pixelCoord = SmallStreamCoordinateTransformer.Vector2ToMapCoordinate(samplePixel);
		WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(pixelCoord);
		if (!worldMapCoordinate.HasValue)
		{
			return null;
		}
		WorldMapCoordinate value = worldMapCoordinate.Value;
		int seaLevel = WatershedsMod.SeaLevel;
		TCoordinate centerChunk = coordinateTransformer.WorldToMapChunkCoordinate(value);
		int chunkSize = coordinateTransformer.ChunkSize;
		int num = (int)MathF.Ceiling(radiusBlocks / (float)chunkSize) + 1;
		float num2 = radiusBlocks * radiusBlocks;
		Vector2 zero = Vector2.Zero;
		int num3 = 0;
		for (int i = -num; i <= num; i++)
		{
			for (int j = -num; j <= num; j++)
			{
				SlopeSampleData neighborSlopeSampleData = GetNeighborSlopeSampleData(watershedChunkStorage, centerChunk, i, j);
				if (neighborSlopeSampleData?.SampleHeights == null || neighborSlopeSampleData.SampleWorldCoordinates == null)
				{
					continue;
				}
				int num4 = Math.Min(neighborSlopeSampleData.SampleHeights.Length, neighborSlopeSampleData.SampleWorldCoordinates.Length);
				for (int k = 0; k < num4; k++)
				{
					float num5 = Math.Max(neighborSlopeSampleData.SampleHeights[k], seaLevel) - seaLevel;
					if (!(num5 <= 0f))
					{
						MapCoordinate mapCoordinate = neighborSlopeSampleData.SampleWorldCoordinates[k];
						float num6 = mapCoordinate.X - value.X;
						float num7 = mapCoordinate.Z - value.Z;
						float num8 = num6 * num6 + num7 * num7;
						if (!(num8 > num2) && !(num8 < 1E-06f))
						{
							float num9 = (0f - num5) / MathF.Sqrt(num8);
							zero.X += num6 * num9;
							zero.Y += num7 * num9;
							num3++;
						}
					}
				}
			}
		}
		if (num3 == 0 || zero.LengthSquared() < 1E-06f)
		{
			return null;
		}
		Vector2 value2 = new Vector2(0f - zero.Y, zero.X);
		return Vector2.Normalize(value2);
	}

	private Vector2? FindShoreTangentFromTerrain(Vector2 centerPixel, float radiusBlocks, int samplesPerAxis)
	{
		if (radiusBlocks <= 0.0001f || samplesPerAxis < 2)
		{
			return null;
		}
		float num = radiusBlocks * pixelScaleFactor;
		if (num < 1f)
		{
			return null;
		}
		float num2 = num * 2f / (float)(samplesPerAxis - 1);
		float num3 = num * num;
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		double num7 = 0.0;
		double num8 = 0.0;
		double num9 = 0.0;
		double num10 = 0.0;
		double num11 = 0.0;
		int num12 = 0;
		for (int i = 0; i < samplesPerAxis; i++)
		{
			for (int j = 0; j < samplesPerAxis; j++)
			{
				Vector2 vector = new Vector2((float)j * num2 - num, (float)i * num2 - num);
				if (!(vector.LengthSquared() > num3))
				{
					float num13 = DrainTerrainHeightCallback(centerPixel + vector);
					if (!(num13 <= -1E+09f))
					{
						double num14 = vector.X;
						double num15 = vector.Y;
						double num16 = num13;
						num4 += num14;
						num5 += num15;
						num6 += num16;
						num7 += num14 * num14;
						num8 += num14 * num15;
						num9 += num15 * num15;
						num10 += num14 * num16;
						num11 += num15 * num16;
						num12++;
					}
				}
			}
		}
		if (num12 < 3)
		{
			return null;
		}
		double num17 = num7 - num4 * num4 / (double)num12;
		double num18 = num8 - num4 * num5 / (double)num12;
		double num19 = num9 - num5 * num5 / (double)num12;
		double num20 = num10 - num4 * num6 / (double)num12;
		double num21 = num11 - num5 * num6 / (double)num12;
		double num22 = num17 * num19 - num18 * num18;
		if (Math.Abs(num22) < 1E-06)
		{
			return null;
		}
		double num23 = (num19 * num20 - num18 * num21) / num22;
		double num24 = (num17 * num21 - num18 * num20) / num22;
		Vector2 vector2 = new Vector2((float)num23, (float)num24);
		if (vector2.LengthSquared() < 1E-10f)
		{
			return null;
		}
		return Vector2.Normalize(new Vector2(0f - vector2.Y, vector2.X));
	}

	private static SlopeSampleData GetNeighborSlopeSampleData(WatershedChunkStorage chunkStorage, TCoordinate centerChunk, int dx, int dz)
	{
		if (centerChunk is SmallChunkMapCoordinate smallChunkMapCoordinate)
		{
			return chunkStorage.GetSmall((X: smallChunkMapCoordinate.X + dx, Z: smallChunkMapCoordinate.Z + dz))?.SlopeSampleData;
		}
		if (centerChunk is LargeChunkMapCoordinate largeChunkMapCoordinate)
		{
			return chunkStorage.GetLarge((X: largeChunkMapCoordinate.X + dx, Z: largeChunkMapCoordinate.Z + dz))?.SlopeSampleData;
		}
		if (centerChunk is MassiveChunkMapCoordinate massiveChunkMapCoordinate)
		{
			return chunkStorage.GetMassive((X: massiveChunkMapCoordinate.X + dx, Z: massiveChunkMapCoordinate.Z + dz))?.SlopeSampleData;
		}
		return null;
	}

	public void ApplyDistributaryFanIfApplicible()
	{
		if (DistributaryFanApplied || !braidedStreamEnabled || !AllowMouthDrainMigration || !StreamDrainsIntoOcean || (meanderingDeferred && !IsMeanderingComplete) || CurvePoints == null || CurvePoints.Length < 2)
		{
			return;
		}
		float num = (float)ChunkPoints.Length / StreamScalingAnchorLength;
		float num2 = WatershedsConfigAccess.BRAIDED_DISTRIBUTARY_SPREAD_AT_ANCHOR * num;
		float num3 = num2 * pixelScaleFactor;
		if (num3 <= 0.0001f)
		{
			return;
		}
		float num4 = meanderingMouthFadeDistance;
		if (num4 <= 0.0001f)
		{
			return;
		}
		int num5 = HistoricalCurvePoints?.Count ?? 0;
		int num6 = num5 + 1;
		if (num6 < 2)
		{
			return;
		}
		Vector2 vector = ((originalBezierPoints == null || originalBezierPoints.Length == 0) ? CurvePoints[0] : originalBezierPoints[0]);
		float x = ((!braidedStreamEnabled) ? WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS : WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS);
		float radiusBlocks = MathF.Max(x, num2 * 1.5f);
		Vector2? vector2 = FindShoreTangentFromTerrain(vector, radiusBlocks, 9);
		Vector2 tangent;
		Vector2 tangent2;
		if (vector2.HasValue)
		{
			tangent = vector2.Value;
			if (tangent.LengthSquared() > 1E-06f)
			{
				tangent2 = Vector2.Normalize(vector2.Value);
				goto IL_0145;
			}
		}
		if (!TryHeadingTangent(out tangent2))
		{
			return;
		}
		goto IL_0145;
		IL_0145:
		float stepPixels = MathF.Max(2f, 12f * pixelScaleFactor);
		CoastlinePolyline coastlinePolyline = BuildCoastlinePolyline(vector, tangent2, num3, stepPixels, 48f);
		if (coastlinePolyline == null)
		{
			return;
		}
		drainCoastline = coastlinePolyline;
		drainCoastlineBuilt = true;
		for (int i = 0; i < num6; i++)
		{
			Vector2[] array = ((i < num5) ? HistoricalCurvePoints[i] : CurvePoints);
			if (array != null && array.Length >= 2)
			{
				float num7 = (float)i / (float)(num6 - 1);
				float signedArc = (num7 * 2f - 1f) * num3;
				Vector2 target = coastlinePolyline.PositionAt(signedArc, out tangent);
				ReanchorChannelMouth(array, target, num4);
			}
		}
		DistributaryFanApplied = true;
	}

	private void TraceCoastDirection(Vector2 start, Vector2 seedTangent, float sign, float maxDistancePixels, float stepPixels, float gatherRadiusBlocks, List<Vector2> outPoints)
	{
		float num = maxDistancePixels;
		if (num < 0.0001f || stepPixels < 0.0001f)
		{
			return;
		}
		Vector2 vector = start;
		Vector2 vector2 = seedTangent * sign;
		int num2 = (int)MathF.Ceiling(num / stepPixels) + 2;
		for (int i = 0; i < num2; i++)
		{
			if (!(num > 0.0001f))
			{
				break;
			}
			Vector2? vector3 = FindShoreTangentFromTerrain(vector, gatherRadiusBlocks, 5);
			if (vector3.HasValue && vector3.Value.LengthSquared() > 1E-06f)
			{
				Vector2 vector4 = Vector2.Normalize(vector3.Value);
				if (Vector2.Dot(vector4, vector2) < 0f)
				{
					vector4 = -vector4;
				}
				vector2 = vector4;
			}
			float num3 = MathF.Min(stepPixels, num);
			vector += vector2 * num3;
			num -= num3;
			outPoints.Add(vector);
		}
	}

	private CoastlinePolyline EnsureDrainCoastline(float fadeDistancePixels)
	{
		if (drainCoastlineBuilt)
		{
			return drainCoastline;
		}
		drainCoastlineBuilt = true;
		if (!AllowMouthDrainMigration)
		{
			return null;
		}
		if (braidedStreamEnabled)
		{
			return null;
		}
		if (originalBezierPoints == null || originalBezierPoints.Length < 2)
		{
			return null;
		}
		float x = WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS * pixelScaleFactor;
		float num = MathF.Min(x, fadeDistancePixels * 0.8f);
		if (num <= 0.0001f)
		{
			return null;
		}
		float seedRadiusBlocks = MathF.Max(WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS, 48f);
		drainCoastline = TraceDrainCoastline(originalBezierPoints[0], num, seedRadiusBlocks);
		return drainCoastline;
	}

	private CoastlinePolyline TraceDrainCoastline(Vector2 anchor, float maxArc, float seedRadiusBlocks)
	{
		Vector2? vector = FindShoreTangentFromTerrain(anchor, seedRadiusBlocks, 9);
		Vector2 tangent;
		if (vector.HasValue && vector.Value.LengthSquared() > 1E-06f)
		{
			tangent = Vector2.Normalize(vector.Value);
		}
		else if (!TryHeadingTangent(out tangent))
		{
			return null;
		}
		float stepPixels = MathF.Max(2f, 12f * pixelScaleFactor);
		return BuildCoastlinePolyline(anchor, tangent, maxArc, stepPixels, 48f);
	}

	private CoastlinePolyline BuildCoastlinePolyline(Vector2 anchor, Vector2 seedTangent, float halfSpan, float stepPixels, float gatherRadiusBlocks)
	{
		List<Vector2> list = new List<Vector2>();
		List<Vector2> list2 = new List<Vector2>();
		TraceCoastDirection(anchor, seedTangent, 1f, halfSpan, stepPixels, gatherRadiusBlocks, list);
		TraceCoastDirection(anchor, seedTangent, -1f, halfSpan, stepPixels, gatherRadiusBlocks, list2);
		return CoastlinePolyline.Build(anchor, list2, list);
	}

	private bool TryHeadingTangent(out Vector2 tangent)
	{
		int num = Math.Min(8, CurvePoints.Length - 1);
		Vector2 value = CurvePoints[num] - CurvePoints[0];
		if (value.LengthSquared() < 1E-06f)
		{
			tangent = Vector2.Zero;
			return false;
		}
		value = Vector2.Normalize(value);
		tangent = new Vector2(0f - value.Y, value.X);
		return true;
	}

	private static void ReanchorChannelMouth(Vector2[] channel, Vector2 target, float fadeDistance)
	{
		Vector2 vector = target - channel[0];
		Vector2 value = channel[0];
		channel[0] = target;
		float num = 0f;
		for (int i = 1; i < channel.Length; i++)
		{
			num += Vector2.Distance(value, channel[i]);
			value = channel[i];
			if (!(num >= fadeDistance))
			{
				float num2 = num / fadeDistance;
				float num3 = 1f - num2 * num2 * (3f - 2f * num2);
				channel[i] += vector * num3;
				continue;
			}
			break;
		}
	}

	private static float GetMaxHeightRangeInManhattanRadius(TCoordinate centerCoordinate, int radius)
	{
		float num = 0f;
		WatershedChunkStorage chunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage ?? throw new Exception("Chunk storage not intialized when needed.");
		for (int i = -radius; i <= radius; i++)
		{
			for (int j = -radius; j <= radius; j++)
			{
				int num2 = Math.Abs(i) + Math.Abs(j);
				if (num2 <= radius)
				{
					SlopeSampleData neighborSlopeSampleData = GetNeighborSlopeSampleData(chunkStorage, centerCoordinate, i, j);
					if (neighborSlopeSampleData != null)
					{
						num = Math.Max(num, neighborSlopeSampleData.HeightRange);
					}
				}
			}
		}
		return num;
	}

	public (int, float) FindNearestCurvePointForWaterHeight(float x, float z, float? distanceFromValleyStart)
	{
		if (distanceFromValleyStart.HasValue)
		{
			float max = 15f;
			distanceFromValleyStart = Math.Clamp(distanceFromValleyStart.Value, 0f, max);
			var (num, item) = FindNearestCurvePoint(x, z);
			if (num < CurvePoints.Length - 2)
			{
				Vector2 vector = Vector2.Normalize(CurvePoints[num + 2] - CurvePoints[num]);
				float num2 = distanceFromValleyStart.Value * pixelScaleFactor;
				Vector2 vector2 = new Vector2(x, z) - vector * num2 * 0.3f;
				var (item2, item3) = FindNearestCurvePoint(vector2.X, vector2.Y);
				return (item2, item3);
			}
			return (num, item);
		}
		var (item4, item5) = FindNearestCurvePoint(x, z);
		return (item4, item5);
	}

	public (int, float) FindNearestCurvePoint(float x, float z)
	{
		int item = 0;
		float num = float.MaxValue;
		for (int i = 0; i < CurvePoints.Length; i++)
		{
			float num2 = CurvePoints[i].X - x;
			float num3 = CurvePoints[i].Y - z;
			float num4 = num2 * num2 + num3 * num3;
			if (num4 < num)
			{
				num = num4;
				item = i;
			}
		}
		return (item, MathF.Sqrt(num));
	}

	public static (int nearestIdx, float minDistance) FindNearestCurvePointOnPath(Vector2[] curvePoints, float x, float z)
	{
		if (curvePoints == null || curvePoints.Length == 0)
		{
			return (nearestIdx: -1, minDistance: float.MaxValue);
		}
		int item = 0;
		float num = float.MaxValue;
		for (int i = 0; i < curvePoints.Length; i++)
		{
			float num2 = curvePoints[i].X - x;
			float num3 = curvePoints[i].Y - z;
			float num4 = num2 * num2 + num3 * num3;
			if (num4 < num)
			{
				num = num4;
				item = i;
			}
		}
		return (nearestIdx: item, minDistance: MathF.Sqrt(num));
	}

	public float GetMaxSteepnessNearCurvePoint(int curvePointIndex, int searchRadius)
	{
		if (CurvePointSmoothedHeightDifferences == null || CurvePointSmoothedHeightDifferences.Length == 0)
		{
			return 0f;
		}
		int num = Math.Max(0, curvePointIndex - searchRadius);
		int num2 = Math.Min(CurvePointSmoothedHeightDifferences.Length - 1, curvePointIndex + searchRadius);
		float num3 = 0f;
		for (int i = num; i <= num2; i++)
		{
			float num4 = MathF.Abs(CurvePointSmoothedHeightDifferences[i]);
			if (num4 > num3)
			{
				num3 = num4;
			}
		}
		return num3;
	}

	public float SamplePoolDepthAtPixel(float pixelX, float pixelZ, float bedAlpha)
	{
		if (CurvePointPoolDepths == null || CurvePointPoolDepths.Length == 0)
		{
			return 0f;
		}
		int item = FindNearestCurvePoint(pixelX, pixelZ).Item1;
		if (item < 0 || item >= CurvePointPoolDepths.Length)
		{
			return 0f;
		}
		float num = CurvePointPoolDepths[item];
		return num * bedAlpha;
	}

	public Vector2[] GetCurvePointsForHistoricalPathIndex(int pathIndex)
	{
		int num = HistoricalCurvePoints?.Count ?? 0;
		if (pathIndex >= 0 && pathIndex < num)
		{
			return HistoricalCurvePoints[pathIndex];
		}
		return CurvePoints;
	}

	protected float[] CalculateCurvePointDistances()
	{
		float[] array = new float[CurvePoints.Length];
		array[0] = 0f;
		float num = 0f;
		for (int i = 1; i < CurvePoints.Length; i++)
		{
			float num2 = CurvePoints[i].X - CurvePoints[i - 1].X;
			float num3 = CurvePoints[i].Y - CurvePoints[i - 1].Y;
			float num4 = MathF.Sqrt(num2 * num2 + num3 * num3);
			num = (array[i] = num + num4);
		}
		return array;
	}

	internal WidthChangeSection GetWidthChangeSection(int pathLength, int sectionIndex, int numberOfWidthChangeSections)
	{
		float num = (float)pathLength / (float)numberOfWidthChangeSections;
		int num2 = (int)((float)sectionIndex * num);
		int num3 = (int)((float)(sectionIndex + 1) * num);
		int length = ((sectionIndex == numberOfWidthChangeSections - 1) ? (pathLength - num2) : (num3 - num2));
		float num4 = (float)sectionIndex / (float)numberOfWidthChangeSections;
		float distanceFromSourceInChunks = (1f - num4) * (float)ChunkPointCount;
		return new WidthChangeSection(num2, length, distanceFromSourceInChunks);
	}

	protected static float WidthAtDistanceFromSource(float minimumWidth, float widthAtAnchor, float distanceFromSourceScalar)
	{
		return Math.Max(minimumWidth, minimumWidth + (widthAtAnchor - minimumWidth) * distanceFromSourceScalar);
	}

	internal List<(Vector2[] path, float opacity, ushort pathIndex)> BuildPathsToRender()
	{
		int num = HistoricalCurvePoints?.Count ?? 0;
		List<(Vector2[], float, ushort)> list = new List<(Vector2[], float, ushort)>();
		float bRAIDED_STREAM_MIN_OPACITY = WatershedsConfigAccess.BRAIDED_STREAM_MIN_OPACITY;
		float bRAIDED_STREAM_MAX_OPACITY = WatershedsConfigAccess.BRAIDED_STREAM_MAX_OPACITY;
		for (int i = 0; i < num; i++)
		{
			float num2 = (float)i / (float)num;
			float item = bRAIDED_STREAM_MIN_OPACITY + (bRAIDED_STREAM_MAX_OPACITY - bRAIDED_STREAM_MIN_OPACITY) * num2;
			list.Add((HistoricalCurvePoints[i], item, (ushort)i));
		}
		list.Add((CurvePoints, bRAIDED_STREAM_MAX_OPACITY, (ushort)num));
		return list;
	}

	protected virtual void ComputeLayers(LayerComputationProfilingData profilingData = null)
	{
		BuildVirtualLayers(profilingData);
	}

	private void BuildVirtualLayers(LayerComputationProfilingData profilingData)
	{
		DateTime now = DateTime.Now;
		BuildVirtualPlaneFacades();
		if (profilingData != null)
		{
			profilingData.StampingTimeMs = (DateTime.Now - now).TotalMilliseconds;
		}
		DateTime now2 = DateTime.Now;
		CreateVirtualStreamMouthLayer();
		if (profilingData != null)
		{
			profilingData.StreamMouthLayerTimeMs = (DateTime.Now - now2).TotalMilliseconds;
		}
	}

	private void BuildVirtualPlaneFacades()
	{
		virtualRasterSource?.Dispose();
		VirtualStreamRasterSource<TCoordinate> virtualStreamRasterSource = (virtualRasterSource = new VirtualStreamRasterSource<TCoordinate>(this));
		Proximity = virtualStreamRasterSource.CreateFacade(VirtualStreamRasterSource<TCoordinate>.Plane.Proximity);
		PositionRatio = virtualStreamRasterSource.CreateFacade(VirtualStreamRasterSource<TCoordinate>.Plane.PositionRatio);
		bool flag = (HistoricalCurvePoints?.Count ?? 0) > 0;
		BedHistoricalPathIndex = (flag ? virtualStreamRasterSource.CreateFacade(VirtualStreamRasterSource<TCoordinate>.Plane.PathIndex) : null);
	}

	protected void InitializeVirtualLayersFromPersistedCurves()
	{
		BuildVirtualPlaneFacades();
		if (StreamMouthFadeLayer == null)
		{
			CreateVirtualStreamMouthLayer();
		}
	}

	protected virtual void CreateVirtualStreamMouthLayer()
	{
	}

	internal static StreamLayerCalc.ConsolidatedBrush BuildConsolidatedBrush(SectionWidths widths, bool isSourceEndSection)
	{
		int num = (int)Math.Ceiling(widths.Bed);
		int num2 = (int)Math.Ceiling(widths.Bank);
		int num3 = (int)Math.Ceiling(widths.UnionRadius);
		List<StreamLayerCalc.ConsolidatedBrush.Tier> list = new List<StreamLayerCalc.ConsolidatedBrush.Tier>(3) { BuildBrushTier(num, MathF.Max(0.25f, widths.Bed * 0.1f), widths, isSourceEndSection) };
		if (num2 > num)
		{
			list.Add(BuildBrushTier(num2, MathF.Max(0.25f, widths.Bank * 0.1f), widths, isSourceEndSection));
		}
		if (num3 > num2)
		{
			list.Add(BuildBrushTier(num3, MathF.Max(0.25f, widths.ValleyOuter * 0.1f), widths, isSourceEndSection));
		}
		return new StreamLayerCalc.ConsolidatedBrush
		{
			Tiers = list.ToArray()
		};
	}

	private static StreamLayerCalc.ConsolidatedBrush.Tier BuildBrushTier(int radius, float spacing, SectionWidths widths, bool isSourceEndSection)
	{
		int num = radius * 2 + 1;
		ushort[] array = new ushort[num * num];
		float[] array2 = new float[num * num];
		float[] array3 = new float[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = j - radius;
				float num3 = i - radius;
				float num4 = MathF.Sqrt(num2 * num2 + num3 * num3);
				if (num4 >= widths.UnionRadius)
				{
					continue;
				}
				float num5 = BrushShape(num4, 0f, widths.Bed);
				float num6 = BrushShape(num4, widths.Bed, widths.Bank);
				float num7 = (isSourceEndSection ? 0f : BrushShape(num4, widths.ValleyInner, widths.ValleyOuter));
				float num8;
				float num9;
				if (num5 > 0f)
				{
					num8 = 2f;
					num9 = num5;
				}
				else if (num6 > 0f)
				{
					num8 = 1f;
					num9 = num6;
				}
				else
				{
					if (!(num7 > 0f))
					{
						continue;
					}
					num8 = 0f;
					num9 = num7;
				}
				int num10 = i * num + j;
				array[num10] = (ushort)(Math.Clamp(1f - num4 / widths.UnionRadius, 0f, 1f) * 65535f);
				array2[num10] = num8 / 3f;
				array3[num10] = num9 / 3f;
			}
		}
		return new StreamLayerCalc.ConsolidatedBrush.Tier
		{
			Radius = radius,
			Size = num,
			Spacing = spacing,
			ProximityPattern = array,
			KeyBase01 = array2,
			KeyShape01 = array3
		};
	}

	public int[] GetSampledCurvePointTerrainHeights()
	{
		WatershedsGenTerra watershedsGenTerra = WatershedsMod.Instance.watershedsGenTerra;
		int[] array = new int[CurvePoints.Length];
		float influenceAtSource = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_AT_SOURCE(StreamType);
		float influenceAtAnchor = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_AT_ANCHOR(StreamType);
		float[] curvePointDistancesToEnd = CurvePointDistancesToEnd;
		float totalPathLength = ((curvePointDistancesToEnd != null && curvePointDistancesToEnd.Length > 0) ? CurvePointDistancesToEnd[^1] : 0f);
		IStreamMapLayer streamMouthFadeLayer = StreamMouthFadeLayer;
		for (int i = 0; i < CurvePoints.Length; i++)
		{
			PixelMapCoordinate pixelCoordinate = SmallStreamCoordinateTransformer.Vector2ToMapCoordinate(CurvePoints[i]);
			if (!TryPixelToWorldCoordinateClamped(pixelCoordinate.X, pixelCoordinate.Z, out var worldCoordinate))
			{
				array[i] = ((i > 0) ? array[i - 1] : 100);
				continue;
			}
			float streamInfluence = CalculateCenterlineStreamInfluence(i, totalPathLength, influenceAtSource, influenceAtAnchor, streamMouthFadeLayer, pixelCoordinate);
			array[i] = watershedsGenTerra.GetPostErosionBlockColumnHeight(worldCoordinate, streamInfluence);
		}
		return array;
	}

	private float CalculateCenterlineStreamInfluence(int curvePointIndex, float totalPathLength, float influenceAtSource, float influenceAtAnchor, IStreamMapLayer mouthFadeLayer, PixelMapCoordinate pixelCoordinate)
	{
		if (totalPathLength <= 0f || ChunkPoints == null)
		{
			return 0f;
		}
		float num = CurvePointDistancesToEnd[curvePointIndex] / totalPathLength;
		float num2 = (1f - num) * (float)ChunkPointCount;
		float num3 = Math.Clamp(num2 / StreamScalingAnchorLength, 0f, 1f);
		float value = influenceAtSource + num3 * (influenceAtAnchor - influenceAtSource);
		value = Math.Clamp(value, 0f, 1f);
		float num4 = 0f;
		if (mouthFadeLayer != null)
		{
			num4 = mouthFadeLayer.SamplePointBilinear(pixelCoordinate.X, pixelCoordinate.Z);
		}
		return value * (1f - num4);
	}

	private float[] CalculateSmoothTerrainHeightDifferences()
	{
		if (!WatershedsConfigAccess.ENABLE_STREAMBED_HEIGHT_SMOOTHING)
		{
			return new float[CurvePointRawTerrainHeights.Length];
		}
		int[] array = new int[CurvePointRawTerrainHeights.Length];
		for (int i = 0; i < CurvePointRawTerrainHeights.Length; i++)
		{
			if (i > 0)
			{
				array[i] = CurvePointRawTerrainHeights[i] - CurvePointRawTerrainHeights[i - 1];
			}
			else
			{
				array[i] = 0;
			}
		}
		int sTREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE = WatershedsConfigAccess.STREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE;
		float[] array2 = new float[CurvePointRawTerrainHeights.Length];
		for (int j = 0; j < array.Length; j++)
		{
			float num = 0f;
			int num2 = 0;
			for (int k = 0; k <= sTREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE; k++)
			{
				int num3 = j + k;
				num = ((num3 < array.Length) ? (num + (float)array[num3]) : (num + (float)array[^1]));
				num2++;
			}
			array2[j] = num / (float)num2;
		}
		return array2;
	}

	private float[] CalculateSmoothedCurveSlopeDisplacements()
	{
		if (CurvePointSmoothedHeightDifferences == null || CurvePointSmoothedHeightDifferences.Length == 0)
		{
			return Array.Empty<float>();
		}
		float[] array = new float[CurvePointSmoothedHeightDifferences.Length];
		float sTREAMBED_DEPTH_MULTIPLIER = WatershedsConfigAccess.STREAMBED_DEPTH_MULTIPLIER;
		for (int i = 0; i < CurvePointSmoothedHeightDifferences.Length; i++)
		{
			float num = CurvePointSmoothedHeightDifferences[i];
			if (num > 0f)
			{
				float val = num * sTREAMBED_DEPTH_MULTIPLIER;
				array[i] = Math.Max(val, 0f);
			}
			else
			{
				array[i] = 0f;
			}
		}
		int sTREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE = WatershedsConfigAccess.STREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE;
		float[] array2 = new float[array.Length];
		for (int j = 0; j < array.Length; j++)
		{
			float num2 = 0f;
			int num3 = 0;
			for (int k = 0; k <= sTREAMBED_SMOOTHING_LOOKAHEAD_DISTANCE; k++)
			{
				int num4 = j - k;
				num2 = ((num4 >= 0) ? (num2 + array[num4]) : (num2 + array[0]));
				num3++;
			}
			array2[j] = num2 / (float)num3;
		}
		return array2;
	}

	private float[] CalculateSmoothedCurviness()
	{
		if (CurvePoints == null || CurvePoints.Length < 3)
		{
			return null;
		}
		int num = CurvePoints.Length;
		float[] curvePointDistancesToEnd = CurvePointDistancesToEnd;
		if (curvePointDistancesToEnd == null || curvePointDistancesToEnd.Length != num || curvePointDistancesToEnd[^1] <= 0f)
		{
			return null;
		}
		float num2 = WatershedsConfigAccess.BEND_POOL_WINDOW_WIDTHS(StreamType);
		float smoothingWidths = WatershedsConfigAccess.BEND_POOL_SMOOTHING_WIDTHS(StreamType);
		float radiusInWidths = WatershedsConfigAccess.BEND_POOL_RADIUS_IN_WIDTHS_ONSET(StreamType);
		float radiusInWidths2 = WatershedsConfigAccess.BEND_POOL_RADIUS_IN_WIDTHS_FULL(StreamType);
		float edge = TightnessFromRadiusInWidths(radiusInWidths);
		float edge2 = TightnessFromRadiusInWidths(radiusInWidths2);
		float[] array = CalculateCurvePointBedWidths(curvePointDistancesToEnd);
		float[] array2 = new float[num];
		MeanderingMath.BuildTurnAnglePrefix(CurvePoints, num, array2);
		float[] array3 = new float[num];
		int num3 = 0;
		int num4 = 0;
		for (int i = 0; i < num; i++)
		{
			float halfWindow = num2 * array[i];
			(int Low, int High) tuple = SeekArcWindow(curvePointDistancesToEnd, i, halfWindow, num3, num4);
			num3 = tuple.Low;
			num4 = tuple.High;
			float num5 = curvePointDistancesToEnd[num4] - curvePointDistancesToEnd[num3];
			if (!(num5 <= 0f))
			{
				float num6 = Math.Abs(array2[num4] - array2[num3]) / num5;
				float x = num6 * array[i];
				array3[i] = Smoothstep(edge, edge2, x);
			}
		}
		return SmoothCurvinessOverArcLength(array3, curvePointDistancesToEnd, array, smoothingWidths);
	}

	private static float TightnessFromRadiusInWidths(float radiusInWidths)
	{
		if (!(radiusInWidths > 0.0001f))
		{
			return float.MaxValue;
		}
		return 1f / radiusInWidths;
	}

	private float[] CalculateCurvePointBedWidths(float[] arcLengths)
	{
		float num = arcLengths[^1];
		float[] array = new float[arcLengths.Length];
		for (int i = 0; i < arcLengths.Length; i++)
		{
			float u = Math.Clamp(1f - arcLengths[i] / num, 0f, 1f);
			array[i] = ComputeSectionWidths(u).Bed;
		}
		return array;
	}

	private float[] SmoothCurvinessOverArcLength(float[] curviness, float[] arcLengths, float[] bedWidths, float smoothingWidths)
	{
		int num = curviness.Length;
		float[] array = new float[num];
		for (int i = 1; i < num; i++)
		{
			float num2 = arcLengths[i] - arcLengths[i - 1];
			array[i] = array[i - 1] + (curviness[i] + curviness[i - 1]) * 0.5f * num2;
		}
		float[] array2 = new float[num];
		int num3 = 0;
		int num4 = 0;
		for (int j = 0; j < num; j++)
		{
			float halfWindow = smoothingWidths * bedWidths[j];
			(int Low, int High) tuple = SeekArcWindow(arcLengths, j, halfWindow, num3, num4);
			num3 = tuple.Low;
			num4 = tuple.High;
			float num5 = arcLengths[num4] - arcLengths[num3];
			array2[j] = ((num5 > 0f) ? ((array[num4] - array[num3]) / num5) : curviness[j]);
		}
		return array2;
	}

	private static (int Low, int High) SeekArcWindow(float[] arcLengths, int centreIndex, float halfWindow, int lowCursor, int highCursor)
	{
		int num = arcLengths.Length - 1;
		float num2 = arcLengths[centreIndex];
		lowCursor = Math.Clamp(lowCursor, 0, num);
		float num3 = num2 - halfWindow;
		while (lowCursor > 0 && arcLengths[lowCursor - 1] >= num3)
		{
			lowCursor--;
		}
		while (lowCursor < num && arcLengths[lowCursor] < num3)
		{
			lowCursor++;
		}
		highCursor = Math.Clamp(highCursor, 0, num);
		float num4 = num2 + halfWindow;
		while (highCursor < num && arcLengths[highCursor + 1] <= num4)
		{
			highCursor++;
		}
		while (highCursor > 0 && arcLengths[highCursor] > num4)
		{
			highCursor--;
		}
		int item = Math.Min(lowCursor, Math.Max(0, centreIndex - 1));
		int item2 = Math.Max(highCursor, Math.Min(num, centreIndex + 1));
		return (Low: item, High: item2);
	}

	private static float Smoothstep(float edge0, float edge1, float x)
	{
		if (edge1 - edge0 < 0.0001f)
		{
			if (!(x >= edge1))
			{
				return 0f;
			}
			return 1f;
		}
		float num = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
		return num * num * (3f - 2f * num);
	}

	private float[] CalculateCurvePointPoolDepths(float[] smoothedCurviness)
	{
		if (smoothedCurviness == null)
		{
			return Array.Empty<float>();
		}
		float num = WatershedsConfigAccess.BEND_POOL_MAX_DEPTH_BOOST(StreamType);
		float[] array = new float[CurvePoints.Length];
		float num2 = CurvePointDistancesToEnd[^1];
		for (int i = 0; i < CurvePoints.Length; i++)
		{
			float num3 = CurvePointDistancesToEnd[i] / num2;
			float num4 = (1f - num3) * (float)ChunkPoints.Length;
			float val = num4 / StreamScalingAnchorLength;
			float num5 = Math.Min(val, 1f);
			array[i] = smoothedCurviness[i] * num * num5;
		}
		return array;
	}

	private float[] CalculateSectionBedWidthBoosts(float[] smoothedCurviness)
	{
		if (smoothedCurviness == null || ChunkPointCount <= 0)
		{
			return null;
		}
		float num = WatershedsConfigAccess.BEND_WIDENING_MAX_BED_WIDTH_BOOST_RATIO(StreamType);
		int numberOfWidthChangeSections = NumberOfWidthChangeSections;
		int max = CurvePoints.Length - 1;
		float[] array = new float[numberOfWidthChangeSections];
		for (int i = 0; i < numberOfWidthChangeSections; i++)
		{
			WidthChangeSection widthChangeSection = GetWidthChangeSection(CurvePoints.Length, i, numberOfWidthChangeSections);
			float value = widthChangeSection.DistanceFromSourceInChunks / (float)ChunkPointCount;
			ushort num2 = (ushort)(Math.Clamp(value, 0f, 1f) * 65535f);
			float bed = ComputeSectionWidths((float)(int)num2 / 65535f).Bed;
			float num5;
			if (widthChangeSection.Length > 0)
			{
				float num3 = 0f;
				int num4 = 0;
				for (int j = widthChangeSection.StartIndex; j < widthChangeSection.StartIndex + widthChangeSection.Length; j++)
				{
					num3 += smoothedCurviness[Math.Clamp(j, 0, max)];
					num4++;
				}
				num5 = num3 / (float)num4;
			}
			else
			{
				num5 = smoothedCurviness[Math.Clamp(widthChangeSection.StartIndex, 0, max)];
			}
			array[i] = num5 * num * bed;
		}
		return array;
	}

	private void CalculateCurvinessDerivedData()
	{
		SectionBedWidthBoosts = null;
		bool flag = WatershedsConfigAccess.BEND_POOL_ENABLED(StreamType);
		bool flag2 = WatershedsConfigAccess.BEND_WIDENING_ENABLED(StreamType);
		if (flag || flag2)
		{
			float[] smoothedCurviness = CalculateSmoothedCurviness();
			if (flag)
			{
				CurvePointPoolDepths = CalculateCurvePointPoolDepths(smoothedCurviness);
			}
			if (flag2)
			{
				SectionBedWidthBoosts = CalculateSectionBedWidthBoosts(smoothedCurviness);
			}
		}
	}

	private float[] CalculateCurvePointEnvelopeCarves()
	{
		int[] terrainHeights = CurvePointRawTerrainHeights;
		if (terrainHeights == null || terrainHeights.Length == 0)
		{
			return Array.Empty<float>();
		}
		float[] slopeDisplacements = CurvePointSmoothedSlopeDisplacements;
		bool hasSlopeDisplacements = slopeDisplacements != null && slopeDisplacements.Length == terrainHeights.Length;
		float parentConnectionBedFloor = ParentConnectionBedFloor;
		int num = terrainHeights.Length - 1;
		float num2 = WatershedsConfigAccess.ENVELOPE_CARVE_UPSTREAM_OFFSET(StreamType);
		float[] curvePointDistancesToEnd = CurvePointDistancesToEnd;
		if (!(num2 > 0f) || curvePointDistancesToEnd == null || curvePointDistancesToEnd.Length != terrainHeights.Length)
		{
			float[] array = new float[terrainHeights.Length];
			float num3 = Math.Max(BedAt(num), parentConnectionBedFloor);
			for (int num4 = num - 1; num4 >= 0; num4--)
			{
				float num5 = BedAt(num4);
				if (num5 > num3)
				{
					array[num4] = num5 - num3;
				}
				else
				{
					num3 = Math.Max(num5, parentConnectionBedFloor);
				}
			}
			return array;
		}
		float maxTrenchDepth = WatershedsConfigAccess.ENVELOPE_CARVE_MAX_TRENCH_DEPTH(StreamType);
		return CalculateOffsetEnvelopeCarves(terrainHeights.Length, num, parentConnectionBedFloor, num2, maxTrenchDepth, curvePointDistancesToEnd, BedAt);
		float BedAt(int index)
		{
			if (!hasSlopeDisplacements)
			{
				return terrainHeights[index];
			}
			return (float)terrainHeights[index] - slopeDisplacements[index];
		}
	}

	private float[] CalculateOffsetEnvelopeCarves(int pointCount, int sourceIndex, float bedFloor, float upstreamOffset, float maxTrenchDepth, float[] distancesToEnd, Func<int, float> bedAt)
	{
		float[] array = new float[pointCount];
		array[sourceIndex] = Math.Max(bedAt(sourceIndex), bedFloor);
		for (int num = sourceIndex - 1; num >= 0; num--)
		{
			array[num] = Math.Max(Math.Min(bedAt(num), array[num + 1]), bedFloor);
		}
		float[] array2 = new float[pointCount];
		bool flag = maxTrenchDepth >= 0f;
		int i = 0;
		for (int j = 0; j <= sourceIndex; j++)
		{
			float num2;
			for (num2 = distancesToEnd[j] - upstreamOffset; i < j && distancesToEnd[i + 1] <= num2; i++)
			{
			}
			float num3 = array[i];
			if (i < j)
			{
				float num4 = distancesToEnd[i];
				float num5 = distancesToEnd[i + 1];
				if (num5 > num4)
				{
					float num6 = Math.Clamp((num2 - num4) / (num5 - num4), 0f, 1f);
					num3 += (array[i + 1] - num3) * num6;
				}
			}
			float num7 = bedAt(j);
			float num8 = array[j];
			float num9 = ((num7 > num8) ? (num7 - num8) : 0f);
			float num10 = Math.Max(num8 - num3, 0f);
			if (flag && num10 > maxTrenchDepth)
			{
				num10 = maxTrenchDepth;
			}
			array2[j] = num9 + num10;
		}
		return array2;
	}

	public float SampleEnvelopeCarveShiftedUpstream(int nearestIdx, float upstreamBlocks)
	{
		float[] curvePointEnvelopeCarves = CurvePointEnvelopeCarves;
		if (curvePointEnvelopeCarves == null || curvePointEnvelopeCarves.Length == 0)
		{
			return 0f;
		}
		nearestIdx = Math.Clamp(nearestIdx, 0, curvePointEnvelopeCarves.Length - 1);
		if (upstreamBlocks <= 0f || curvePointEnvelopeCarves.Length < 2)
		{
			return curvePointEnvelopeCarves[nearestIdx];
		}
		float[] curvePointDistancesToEnd = CurvePointDistancesToEnd;
		float num = ((curvePointDistancesToEnd != null && curvePointDistancesToEnd.Length == curvePointEnvelopeCarves.Length) ? curvePointDistancesToEnd[^1] : 0f);
		float num2 = ((num > 0f) ? ((float)(curvePointEnvelopeCarves.Length - 1) / num) : 1f);
		float num3 = (float)nearestIdx + upstreamBlocks * num2;
		if (num3 >= (float)(curvePointEnvelopeCarves.Length - 1))
		{
			return curvePointEnvelopeCarves[^1];
		}
		int num4 = (int)num3;
		float num5 = num3 - (float)num4;
		return curvePointEnvelopeCarves[num4] + (curvePointEnvelopeCarves[num4 + 1] - curvePointEnvelopeCarves[num4]) * num5;
	}

	private float[] CalculateCurvePointBackfillBoosts()
	{
		int[] rawTerrainHeights = CurvePointRawTerrainHeights;
		if (rawTerrainHeights == null || rawTerrainHeights.Length == 0)
		{
			return Array.Empty<float>();
		}
		float[] slopeDisplacements = CurvePointSmoothedSlopeDisplacements;
		bool hasSlopeDisplacements = slopeDisplacements != null && slopeDisplacements.Length == rawTerrainHeights.Length;
		float[] envelopeCarves = CurvePointEnvelopeCarves;
		bool hasEnvelopeCarves = envelopeCarves != null && envelopeCarves.Length == rawTerrainHeights.Length;
		float[] array = new float[rawTerrainHeights.Length];
		float num = CarvedBedAt(0);
		for (int i = 1; i < rawTerrainHeights.Length; i++)
		{
			float num2 = CarvedBedAt(i);
			float num3 = num2 - num;
			float num4 = array[i - 1] - num3;
			if (num4 < 0f)
			{
				num4 = 0f;
			}
			else if (num4 > 2f)
			{
				num4 = 2f;
			}
			array[i] = num4;
			num = num2;
		}
		return array;
		float CarvedBedAt(int index)
		{
			float num5 = rawTerrainHeights[index];
			if (hasSlopeDisplacements)
			{
				num5 -= slopeDisplacements[index];
			}
			if (hasEnvelopeCarves)
			{
				num5 -= envelopeCarves[index];
			}
			return num5;
		}
	}

	private float[] CalculateCurvePointSeaLevelFades()
	{
		int[] curvePointRawTerrainHeights = CurvePointRawTerrainHeights;
		if (curvePointRawTerrainHeights == null || curvePointRawTerrainHeights.Length == 0)
		{
			return Array.Empty<float>();
		}
		Vector2[] curvePoints = CurvePoints;
		float[] array = new float[curvePointRawTerrainHeights.Length];
		if (curvePoints == null || curvePoints.Length != curvePointRawTerrainHeights.Length || Proximity == null || PositionRatio == null)
		{
			Array.Fill(array, 1f);
			return array;
		}
		float[] curvePointSmoothedSlopeDisplacements = CurvePointSmoothedSlopeDisplacements;
		bool flag = curvePointSmoothedSlopeDisplacements != null && curvePointSmoothedSlopeDisplacements.Length == curvePointRawTerrainHeights.Length;
		float[] curvePointEnvelopeCarves = CurvePointEnvelopeCarves;
		bool flag2 = curvePointEnvelopeCarves != null && curvePointEnvelopeCarves.Length == curvePointRawTerrainHeights.Length;
		float[] curvePointPoolDepths = CurvePointPoolDepths;
		bool flag3 = curvePointPoolDepths != null && curvePointPoolDepths.Length == curvePointRawTerrainHeights.Length;
		float num = WatershedsConfigAccess.STREAMBED_MAXIMUM_DEPTH(StreamType);
		float num2 = WatershedsConfigAccess.STREAMVALLEY_MAXIMUM_DEPTH(StreamType);
		float num3 = (float)WatershedsMod.SeaLevel - WatershedsConfigAccess.TARGET_BED_DEPTH_BELOW_SEA_LEVEL;
		float[] array2 = new float[curvePointRawTerrainHeights.Length];
		for (int i = 0; i < curvePointRawTerrainHeights.Length; i++)
		{
			double num4 = SamplePositionBetweenDrainAndSourceRatio(curvePoints[i].X, curvePoints[i].Y);
			double num5 = Math.Clamp(Math.Pow(Math.Clamp(num4 + 0.5, 0.0, 1.0), 0.85), 0.0, 1.0);
			double num6 = Math.Clamp(Math.Pow(num4, 0.65), 0.0, 1.0);
			float num7 = (float)((double)num2 * num6);
			float num8 = Math.Max((float)((double)num * num5), num7);
			float num9 = num8 - num7;
			if (flag)
			{
				num9 += curvePointSmoothedSlopeDisplacements[i];
			}
			if (flag2)
			{
				num9 += curvePointEnvelopeCarves[i];
			}
			if (flag3)
			{
				num9 += curvePointPoolDepths[i];
			}
			float num10 = (float)curvePointRawTerrainHeights[i] - num7 - num3;
			if (num9 <= 0.001f)
			{
				array2[i] = 1f;
			}
			else
			{
				array2[i] = Math.Clamp(num10 / num9, 0f, 1f);
			}
		}
		for (int j = 0; j < array2.Length; j++)
		{
			float num11 = 0f;
			int num12 = 0;
			for (int k = -16; k <= 16; k++)
			{
				int num13 = j + k;
				if (num13 >= 0 && num13 < array2.Length)
				{
					num11 += array2[num13];
					num12++;
				}
			}
			array[j] = ((num12 > 0) ? (num11 / (float)num12) : 1f);
		}
		return array;
	}

	public float CalculateDistanceFromValleyStart(PixelMapCoordinate streamMapPixelCoordinate)
	{
		int item = FindNearestCurvePoint(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z).Item1;
		Vector2 vector = CurvePoints[item];
		Vector2 vector2 = new Vector2(streamMapPixelCoordinate.X, streamMapPixelCoordinate.Z);
		Vector2 vector3 = Vector2.Normalize(vector2 - vector);
		float num = 1f / (float)coordinateTransformer.BlockColumnsPerPixel;
		Vector2 value = vector2;
		while (value.X >= 0f && value.X < (float)WidthPixels && value.Y >= 0f && value.Y < (float)HeightPixels)
		{
			int x = (int)value.X;
			int y = (int)value.Y;
			if (SampleValleyAlphaPoint(x, y) != 1f)
			{
				float num2 = Vector2.Distance(vector2, value);
				return num2 * (float)coordinateTransformer.BlockColumnsPerPixel;
			}
			value += vector3 * num;
		}
		return 0f;
	}

	public CoastlinePolyline GetDebugDrainCoastline()
	{
		CoastlinePolyline coastlinePolyline = EnsureDrainCoastline(meanderingMouthFadeDistance);
		if (coastlinePolyline != null)
		{
			return coastlinePolyline;
		}
		if (!AllowMouthDrainMigration)
		{
			return null;
		}
		Vector2 anchor;
		if (originalBezierPoints != null && originalBezierPoints.Length != 0)
		{
			anchor = originalBezierPoints[0];
		}
		else
		{
			if (CurvePoints == null || CurvePoints.Length == 0)
			{
				return null;
			}
			anchor = CurvePoints[0];
		}
		float num;
		if (braidedStreamEnabled)
		{
			float x = MaxMouthOffsetFromAnchor(anchor) * 1.25f;
			float y = WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS * pixelScaleFactor;
			num = MathF.Max(x, y);
		}
		else
		{
			num = WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS * pixelScaleFactor;
		}
		if (num <= 0.0001f)
		{
			return null;
		}
		float seedRadiusBlocks = MathF.Max(num / pixelScaleFactor * 1.5f, 48f);
		return TraceDrainCoastline(anchor, num, seedRadiusBlocks);
	}

	private float MaxMouthOffsetFromAnchor(Vector2 anchor)
	{
		float num = 0f;
		int num2 = HistoricalCurvePoints?.Count ?? 0;
		for (int i = 0; i < num2; i++)
		{
			Vector2[] array = HistoricalCurvePoints[i];
			if (array != null && array.Length != 0)
			{
				num = MathF.Max(num, Vector2.Distance(anchor, array[0]));
			}
		}
		if (CurvePoints != null && CurvePoints.Length != 0)
		{
			num = MathF.Max(num, Vector2.Distance(anchor, CurvePoints[0]));
		}
		return num;
	}

	public Vector2[] GetChunkPointDebugPixels()
	{
		if (ChunkPoints == null)
		{
			return restoredChunkPointDebugPixels;
		}
		Vector2[] array = new Vector2[ChunkPoints.Length];
		for (int i = 0; i < ChunkPoints.Length; i++)
		{
			PixelMapCoordinate value = ChunkPoints[i].streamMapCoordinate.Value;
			array[i] = new Vector2(value.X, value.Z);
		}
		return array;
	}

	public virtual void DrawChunkPointsOnDebugMap(Graphics g, Color regularColor, Color? specialPointColor = null, int specialPointIndex = -1)
	{
		Vector2[] chunkPointDebugPixels = GetChunkPointDebugPixels();
		if (chunkPointDebugPixels == null)
		{
			return;
		}
		int num = 6;
		using SolidBrush solidBrush = new SolidBrush(regularColor);
		using SolidBrush solidBrush2 = (specialPointColor.HasValue ? new SolidBrush(specialPointColor.Value) : null);
		for (int i = 0; i < chunkPointDebugPixels.Length; i++)
		{
			float x = chunkPointDebugPixels[i].X - (float)(num / 2);
			float y = chunkPointDebugPixels[i].Y - (float)(num / 2);
			SolidBrush brush = ((specialPointIndex >= 0 && i == specialPointIndex && solidBrush2 != null) ? solidBrush2 : solidBrush);
			g.FillEllipse(brush, x, y, num, num);
		}
	}

	internal SectionWidths ComputeSectionWidths(float u)
	{
		float num = u * (float)ChunkPointCount;
		float num2 = num / StreamScalingAnchorLength;
		float num3 = WidthAtDistanceFromSource(MinimumBedWidth, StreambedWidthAtAnchor, num2);
		float num4 = WidthAtDistanceFromSource(MinimumBankWidth, BankWidthAtAnchor, num2);
		float num5 = Math.Clamp((float)Math.Pow(u, 0.44999998807907104) * 1.125f, 0.01f, 1f);
		float num6 = WidthAtDistanceFromSource(MinimumBankWidth, BankWidthAtAnchor, num2 * num5);
		float num7 = ValleyWidthAtAnchor * num2;
		float num8 = SectionBedWidthBoostAt(u);
		num3 += num8;
		num4 += num8;
		num6 += num8;
		num7 += num8;
		return new SectionWidths(num3, num4, num6, num7, MathF.Max(num3, MathF.Max(num4, num7)));
	}

	private float SectionBedWidthBoostAt(float u)
	{
		float[] sectionBedWidthBoosts = SectionBedWidthBoosts;
		if (sectionBedWidthBoosts == null || sectionBedWidthBoosts.Length == 0)
		{
			return 0f;
		}
		float num = Math.Clamp((1f - u) * (float)sectionBedWidthBoosts.Length, 0f, sectionBedWidthBoosts.Length - 1);
		int num2 = (int)num;
		if (num2 >= sectionBedWidthBoosts.Length - 1)
		{
			return sectionBedWidthBoosts[^1];
		}
		return sectionBedWidthBoosts[num2] + (sectionBedWidthBoosts[num2 + 1] - sectionBedWidthBoosts[num2]) * (num - (float)num2);
	}

	internal static float BrushShape(float d, float inner, float outer)
	{
		if (outer <= 0f || d >= outer)
		{
			return 0f;
		}
		if (d <= inner)
		{
			return 1f;
		}
		float num = (d - inner) / (outer - inner);
		return Math.Clamp(1f - num * num, 0f, 1f);
	}

	private bool IsSourceEndSection(float u)
	{
		return u < 1.5f / (float)NumberOfWidthChangeSections;
	}

	private float GetOpacityAt(int x, int y)
	{
		int num = HistoricalCurvePoints?.Count ?? 0;
		if (num == 0 || BedHistoricalPathIndex == null)
		{
			return WatershedsConfigAccess.BRAIDED_STREAM_MAX_OPACITY;
		}
		int x2 = Math.Clamp(x, 0, WidthPixels - 1);
		int y2 = Math.Clamp(y, 0, HeightPixels - 1);
		int num2 = (int)(BedHistoricalPathIndex.SamplePoint(x2, y2) * 65535f);
		if (num2 >= num)
		{
			return WatershedsConfigAccess.BRAIDED_STREAM_MAX_OPACITY;
		}
		float bRAIDED_STREAM_MIN_OPACITY = WatershedsConfigAccess.BRAIDED_STREAM_MIN_OPACITY;
		float bRAIDED_STREAM_MAX_OPACITY = WatershedsConfigAccess.BRAIDED_STREAM_MAX_OPACITY;
		return bRAIDED_STREAM_MIN_OPACITY + (bRAIDED_STREAM_MAX_OPACITY - bRAIDED_STREAM_MIN_OPACITY) * ((float)num2 / (float)num);
	}

	private (float BedAlpha, float BankAlpha, float ValleyAlpha) DeriveAlphas(float p, float u, float op)
	{
		if (p <= 0f)
		{
			return (BedAlpha: 0f, BankAlpha: 0f, ValleyAlpha: 0f);
		}
		SectionWidths sectionWidths = ComputeSectionWidths(u);
		float d = (1f - p) * sectionWidths.UnionRadius;
		float item = Math.Clamp(BrushShape(d, 0f, sectionWidths.Bed) * op, 0f, 1f);
		float item2 = Math.Clamp(BrushShape(d, sectionWidths.Bed, sectionWidths.Bank) * op, 0f, 1f);
		float item3 = (IsSourceEndSection(u) ? 0f : Math.Clamp(BrushShape(d, sectionWidths.ValleyInner, sectionWidths.ValleyOuter) * op, 0f, 1f));
		return (BedAlpha: item, BankAlpha: item2, ValleyAlpha: item3);
	}

	public (float BedAlpha, float BankAlpha, float ValleyAlpha) SampleLayerAlphas(float x, float z)
	{
		float num = Proximity.SamplePointBilinear(x, z);
		if (num <= 0f)
		{
			return (BedAlpha: 0f, BankAlpha: 0f, ValleyAlpha: 0f);
		}
		float u = PositionRatio.SamplePointBilinear(x, z);
		float opacityAt = GetOpacityAt((int)x, (int)z);
		return DeriveAlphas(num, u, opacityAt);
	}

	public float SampleBedAlpha(float x, float z)
	{
		return SampleLayerAlphas(x, z).BedAlpha;
	}

	public float SampleBankAlpha(float x, float z)
	{
		return SampleLayerAlphas(x, z).BankAlpha;
	}

	public float SampleValleyAlpha(float x, float z)
	{
		return SampleLayerAlphas(x, z).ValleyAlpha;
	}

	public float SampleValleyAlphaPoint(int x, int y)
	{
		float num = Proximity.SamplePoint(x, y);
		if (num <= 0f)
		{
			return 0f;
		}
		float u = PositionRatio.SamplePoint(x, y);
		if (IsSourceEndSection(u))
		{
			return 0f;
		}
		float opacityAt = GetOpacityAt(x, y);
		SectionWidths sectionWidths = ComputeSectionWidths(u);
		float d = (1f - num) * sectionWidths.UnionRadius;
		return Math.Clamp(BrushShape(d, sectionWidths.ValleyInner, sectionWidths.ValleyOuter) * opacityAt, 0f, 1f);
	}

	public float SamplePositionBetweenDrainAndSourceRatio(float x, float z)
	{
		float num = PositionRatio.SamplePointBilinear(x, z);
		return Math.Clamp(num * (float)ChunkPointCount / StreamScalingAnchorLength, 0f, 1f);
	}
}
