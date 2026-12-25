using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Threading.Tasks;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class MainStreamMap<TCoordinate> : StreamMapBase<TCoordinate> where TCoordinate : IChunkCoordinate
{
	private VirtualMouthFadeSource mouthFadeSource;

	private bool wasParentConnectedStream;

	private readonly bool drainsIntoOcean;

	private const float MouthDirectionSampleDistanceBlocks = 24f;

	private Vector2?[] parentCenterlineChildPx;

	private float[] parentCarvedBedHeights;

	private bool parentConnectionFinalized;

	private readonly ConcurrentDictionary<ChunkScale, IReadOnlyDictionary<(int X, int Z), int>> finalCourseChildCellsByScale = new ConcurrentDictionary<ChunkScale, IReadOnlyDictionary<(int, int), int>>();

	public IStreamMapLayer StreamMouthFade { get; internal set; }

	public TCoordinate MainStreamDrainChunkCoordinate { get; }

	public bool IsRiverDrainStream { get; private set; }

	private bool EffectiveParentConnectedStream
	{
		get
		{
			if (!IsParentConnectedStream)
			{
				return wasParentConnectedStream;
			}
			return true;
		}
	}

	public StreamProfilingData MainStreamProfilingData { get; }

	protected override bool AllowMouthDrainMigration
	{
		get
		{
			if (!IsRiverDrainStream)
			{
				return !IsParentConnectedStream;
			}
			return false;
		}
	}

	protected override bool StreamDrainsIntoOcean => drainsIntoOcean;

	protected override IStreamMapLayer StreamMouthFadeLayer => StreamMouthFade;

	public bool IsParentConnectedStream => parentCenterlineChildPx != null;

	public string ParentConnectionResolutionReport { get; internal set; }

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			StreamMouthFade?.Dispose();
			mouthFadeSource?.Dispose();
		}
		base.Dispose(disposing);
	}

	public MainStreamMap(TCoordinate mainStreamDrainChunkCoordinate, ConcurrentHashSet<StreamChunkSection<TCoordinate>> streamChunkCoordinates, StreamProfilingData profilingData = null, int blockColumnsPerPixel = 1, bool deferMeandering = false)
		: base(streamChunkCoordinates, CreateCoordinateTransformer(mainStreamDrainChunkCoordinate, blockColumnsPerPixel), WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER, mainStreamDrainChunkCoordinate.X, mainStreamDrainChunkCoordinate.Z, ResolveTypeSourceDrain(mainStreamDrainChunkCoordinate), deferMeandering)
	{
		MainStreamDrainChunkCoordinate = mainStreamDrainChunkCoordinate;
		MainStreamProfilingData = profilingData;
		WorldMapCoordinate? riverCenterlineForRiverDrain = GetRiverCenterlineForRiverDrain(mainStreamDrainChunkCoordinate);
		WorldMapCoordinate? worldMapCoordinate = (riverCenterlineForRiverDrain.HasValue ? ((WorldMapCoordinate?)null) : ResolveParentConnectionMouth(mainStreamDrainChunkCoordinate));
		WorldMapCoordinate? worldMapCoordinate2 = riverCenterlineForRiverDrain ?? worldMapCoordinate ?? GetLowestPointForLargeScaleStream(mainStreamDrainChunkCoordinate);
		IsRiverDrainStream = riverCenterlineForRiverDrain.HasValue;
		drainsIntoOcean = !IsParentConnectedStream && CheckIfDrainsIntoTheOcean(IsRiverDrainStream, worldMapCoordinate2, mainStreamDrainChunkCoordinate);
		GenerateStreamMap(mainStreamDrainChunkCoordinate, worldMapCoordinate2, profilingData);
		FinalizeParentConnection();
	}

	public MainStreamMap(TCoordinate mainStreamDrainChunkCoordinate, int blockColumnsPerPixel, bool isRiverDrainStream, IStreamMapLayer proximity, IStreamMapLayer positionRatio, IStreamMapLayer streamMouthFadeAlpha, IStreamMapLayer bedHistoricalPathIndex, Vector2[] curvePoints, float[] curvePointDistancesToEnd, float[] curvePointSmoothedSlopeDisplacements, float[] curvePointSmoothedHeightDifferences, int[] curvePointRawTerrainHeights, float[] curvePointPoolDepths, float[] sectionBedWidthBoosts, List<Vector2[]> historicalCurvePoints, int chunkPointCount, Vector2[] chunkPointDebugPixels, float parentConnectionBedFloor, bool distributaryFanApplied, bool wasParentConnectedStream)
		: base(CreateCoordinateTransformer(mainStreamDrainChunkCoordinate, blockColumnsPerPixel), WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER, mainStreamDrainChunkCoordinate.X, mainStreamDrainChunkCoordinate.Z, ResolveTypeSourceDrain(mainStreamDrainChunkCoordinate))
	{
		MainStreamDrainChunkCoordinate = mainStreamDrainChunkCoordinate;
		IsRiverDrainStream = isRiverDrainStream;
		drainsIntoOcean = CheckIfDrainsIntoTheOcean(isRiverDrainStream, null, mainStreamDrainChunkCoordinate);
		StreamMouthFade = streamMouthFadeAlpha;
		BedHistoricalPathIndex = bedHistoricalPathIndex;
		CurvePoints = curvePoints;
		CurvePointDistancesToEnd = curvePointDistancesToEnd;
		CurvePointSmoothedSlopeDisplacements = curvePointSmoothedSlopeDisplacements;
		CurvePointSmoothedHeightDifferences = curvePointSmoothedHeightDifferences;
		CurvePointRawTerrainHeights = curvePointRawTerrainHeights;
		CurvePointPoolDepths = curvePointPoolDepths;
		SectionBedWidthBoosts = sectionBedWidthBoosts;
		HistoricalCurvePoints = historicalCurvePoints;
		restoredChunkPointDebugPixels = chunkPointDebugPixels;
		ChunkPointCount = chunkPointCount;
		ParentConnectionBedFloor = parentConnectionBedFloor;
		DistributaryFanApplied = distributaryFanApplied;
		this.wasParentConnectedStream = wasParentConnectedStream;
		InitializeVirtualLayersFromPersistedCurves();
		RecalculateCarveAndWaterCurveData();
	}

	private static WorldMapCoordinate? GetRiverCenterlineForRiverDrain(TCoordinate drainChunkCoordinate)
	{
		if (!WatershedsMod.IsRiversLoaded)
		{
			return null;
		}
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage == null)
		{
			return null;
		}
		if (drainChunkCoordinate.Scale switch
		{
			ChunkScale.Small => watershedChunkStorage.GetSmall((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z))?.Type, 
			ChunkScale.Large => watershedChunkStorage.GetLarge((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z))?.Type, 
			_ => null, 
		} != ChunkType.RIVER_DRAIN)
		{
			return null;
		}
		int chunkX;
		int chunkZ;
		if (drainChunkCoordinate.Scale == ChunkScale.Large)
		{
			int num = drainChunkCoordinate.X * 2;
			int num2 = drainChunkCoordinate.Z * 2;
			chunkX = num;
			chunkZ = num2;
			bool flag = false;
			for (int i = 0; i <= 1; i++)
			{
				if (flag)
				{
					break;
				}
				for (int j = 0; j <= 1; j++)
				{
					if (flag)
					{
						break;
					}
					if (RiversCompatibility.IsKnownRiverChunk(num + i, num2 + j))
					{
						chunkX = num + i;
						chunkZ = num2 + j;
						flag = true;
					}
				}
			}
		}
		else
		{
			chunkX = drainChunkCoordinate.X;
			chunkZ = drainChunkCoordinate.Z;
		}
		float rIVER_CONNECTION_DOWNSTREAM_OFFSET = WatershedsConfigAccess.RIVER_CONNECTION_DOWNSTREAM_OFFSET;
		(int, int)? nearestRiverCenterlineWorldCoordinate = RiversCompatibility.GetNearestRiverCenterlineWorldCoordinate(chunkX, chunkZ, rIVER_CONNECTION_DOWNSTREAM_OFFSET);
		if (!nearestRiverCenterlineWorldCoordinate.HasValue)
		{
			return null;
		}
		return new WorldMapCoordinate(nearestRiverCenterlineWorldCoordinate.Value.Item1, nearestRiverCenterlineWorldCoordinate.Value.Item2);
	}

	private static WorldMapCoordinate? GetLowestPointForLargeScaleStream(TCoordinate drainChunkCoordinate)
	{
		if (drainChunkCoordinate.Scale != ChunkScale.Large)
		{
			return null;
		}
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage == null)
		{
			return null;
		}
		LargeWatershedChunk large = watershedChunkStorage.GetLarge((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z));
		if (large?.SlopeSampleData == null)
		{
			return null;
		}
		MapCoordinate lowestSampledPointOnChunk = large.SlopeSampleData.LowestSampledPointOnChunk;
		return new WorldMapCoordinate(lowestSampledPointOnChunk.X, lowestSampledPointOnChunk.Z);
	}

	private static bool CheckIfDrainsIntoTheOcean(bool isRiverDrainStream, WorldMapCoordinate? drainMouthWorldCoordinate, TCoordinate drainChunkCoordinate)
	{
		if (isRiverDrainStream)
		{
			return false;
		}
		MapLayerBase mapLayerBase = WatershedsMod.Instance?.OceanDepthGenerator;
		if (mapLayerBase == null)
		{
			return true;
		}
		int num;
		int num2;
		if (drainMouthWorldCoordinate.HasValue)
		{
			num = drainMouthWorldCoordinate.Value.X;
			num2 = drainMouthWorldCoordinate.Value.Z;
		}
		else
		{
			int num3 = drainChunkCoordinate.Scale switch
			{
				ChunkScale.Small => 32, 
				ChunkScale.Large => 64, 
				ChunkScale.Massive => 128, 
				_ => 64, 
			};
			num = drainChunkCoordinate.X * num3 + num3 / 2;
			num2 = drainChunkCoordinate.Z * num3 + num3 / 2;
		}
		int oceanMapScale = TerraGenConfig.oceanMapScale;
		int num4 = Math.Max(1, WatershedsConfigAccess.DRAIN_DETECTION_OCEAN_RADIUS_BLOCKS / oceanMapScale);
		int num5 = num / oceanMapScale;
		int num6 = num2 / oceanMapScale;
		lock (mapLayerBase)
		{
			for (int i = -num4; i <= num4; i++)
			{
				int num7 = num6 + i;
				if (num7 < 0)
				{
					continue;
				}
				for (int j = -num4; j <= num4; j++)
				{
					int num8 = num5 + j;
					if (num8 >= 0 && mapLayerBase.GenLayer(num8, num7, 1, 1)[0] > 0)
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	private static StreamCoordinateTransformerBase<TCoordinate> CreateCoordinateTransformer(TCoordinate drainCoordinate, int blockColumnsPerPixel)
	{
		int num = drainCoordinate.Scale switch
		{
			ChunkScale.Small => 32, 
			ChunkScale.Large => 64, 
			ChunkScale.Massive => 128, 
			_ => throw new ArgumentException($"Unsupported scale: {drainCoordinate.Scale}"), 
		};
		int num2 = WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER;
		int num3 = (num2 * 2 + 1) * num / blockColumnsPerPixel;
		if (drainCoordinate is SmallChunkMapCoordinate drainChunkCoordinate)
		{
			return (StreamCoordinateTransformerBase<TCoordinate>)(object)new SmallStreamCoordinateTransformer(drainChunkCoordinate, num3, num3, num2, blockColumnsPerPixel);
		}
		if (drainCoordinate is LargeChunkMapCoordinate drainChunkCoordinate2)
		{
			return (StreamCoordinateTransformerBase<TCoordinate>)(object)new LargeStreamCoordinateTransformer(drainChunkCoordinate2, num3, num3, num2, blockColumnsPerPixel);
		}
		if (drainCoordinate is MassiveChunkMapCoordinate drainChunkCoordinate3)
		{
			return (StreamCoordinateTransformerBase<TCoordinate>)(object)new MassiveStreamCoordinateTransformer(drainChunkCoordinate3, num3, num3, num2, blockColumnsPerPixel);
		}
		throw new ArgumentException("Unsupported coordinate type: " + typeof(TCoordinate).Name);
	}

	protected override Task CreateStreamMouthLayerTask()
	{
		Action action = CreateStreamMouthLayerAction();
		if (action == null)
		{
			return null;
		}
		return Task.Run(action);
	}

	protected override Action CreateStreamMouthLayerAction()
	{
		int num = WidthPixels * HeightPixels;
		ushort[] streamMouthFadePixels = ArrayPool<ushort>.Shared.Rent(num);
		Array.Clear(streamMouthFadePixels, 0, num);
		return () =>
		{
			try
			{
				if (ChunkPoints.Length >= 2)
				{
					(float fadeOffset, float fadeRadius) tuple = SelectStreamMouthFadeShape();
					float item = tuple.fadeOffset;
					float item2 = tuple.fadeRadius;
					float num2 = item / (float)coordinateTransformer.BlockColumnsPerPixel;
					float num3 = item2 / (float)coordinateTransformer.BlockColumnsPerPixel;
					int radiusPixels = (int)Math.Ceiling(num3);
					float[,] circlePattern = BuildStreamMouthFadeBrush(radiusPixels, num3);
					foreach (var item5 in GatherStreamMouthFadeCenters())
					{
						Vector2 item3 = item5.mouth;
						Vector2 item4 = item5.outwardDirection;
						Vector2 circleCenterPoint = item3 + item4 * num2;
						StampStreamMouthFadeCircle(streamMouthFadePixels, circlePattern, radiusPixels, circleCenterPoint);
					}
					StreamMouthFade = new StreamMapLayerCompressed(streamMouthFadePixels, WidthPixels, HeightPixels);
				}
			}
			finally
			{
				ArrayPool<ushort>.Shared.Return(streamMouthFadePixels);
			}
		};
	}

	protected override void CreateVirtualStreamMouthLayer()
	{
		mouthFadeSource?.Dispose();
		mouthFadeSource = null;
		StreamMouthFade = null;
		if (ChunkPointCount < 2 || CurvePoints == null || CurvePoints.Length < 2)
		{
			return;
		}
		(float fadeOffset, float fadeRadius) tuple = SelectStreamMouthFadeShape();
		float item = tuple.fadeOffset;
		float item2 = tuple.fadeRadius;
		float num = item / (float)coordinateTransformer.BlockColumnsPerPixel;
		float num2 = item2 / (float)coordinateTransformer.BlockColumnsPerPixel;
		int radiusPixels = (int)Math.Ceiling(num2);
		float[,] circlePattern = BuildStreamMouthFadeBrush(radiusPixels, num2);
		List<Vector2> list = new List<Vector2>();
		foreach (var (vector, vector2) in GatherStreamMouthFadeCenters())
		{
			list.Add(vector + vector2 * num);
		}
		StreamMouthFade = (mouthFadeSource = new VirtualMouthFadeSource(WidthPixels, HeightPixels, radiusPixels, circlePattern, list)).CreateFacade();
	}

	private (float fadeOffset, float fadeRadius) SelectStreamMouthFadeShape()
	{
		if (IsRiverDrainStream)
		{
			return (fadeOffset: WatershedsConfigAccess.RIVER_DRAIN_FADE_OFFSET, fadeRadius: WatershedsConfigAccess.RIVER_DRAIN_FADE_RADIUS);
		}
		if (EffectiveParentConnectedStream)
		{
			return (fadeOffset: WatershedsConfigAccess.TRIBUTARY_MOUTH_FADE_OFFSET, fadeRadius: WatershedsConfigAccess.TRIBUTARY_MOUTH_FADE_RADIUS);
		}
		return (fadeOffset: WatershedsConfigAccess.STREAM_DRAIN_FADE_OFFSET, fadeRadius: WatershedsConfigAccess.STREAM_DRAIN_FADE_RADIUS);
	}

	private IEnumerable<(Vector2 mouth, Vector2 outwardDirection)> GatherStreamMouthFadeCenters()
	{
		int channelCount = (HistoricalCurvePoints?.Count ?? 0) + 1;
		if (!DistributaryFanApplied || channelCount < 2)
		{
			Vector2[] curvePoints = CurvePoints;
			if (curvePoints != null && curvePoints.Length > 0)
			{
				yield return (mouth: CurvePoints[0], outwardDirection: MouthOutwardDirection(CurvePoints));
			}
			yield break;
		}
		int historicalCount = HistoricalCurvePoints.Count;
		for (int c = 0; c < channelCount; c++)
		{
			Vector2[] array = ((c < historicalCount) ? HistoricalCurvePoints[c] : CurvePoints);
			if (array != null && array.Length != 0)
			{
				yield return (mouth: array[0], outwardDirection: MouthOutwardDirection(array));
			}
		}
	}

	private Vector2 MouthOutwardDirection(Vector2[] channel)
	{
		if (channel == null || channel.Length < 2)
		{
			return Vector2.Zero;
		}
		Vector2 vector = channel[0];
		float num = 24f * pixelScaleFactor;
		float num2 = 0f;
		int i;
		for (i = 1; i < channel.Length; i++)
		{
			num2 += Vector2.Distance(channel[i - 1], channel[i]);
			if (num2 >= num)
			{
				break;
			}
		}
		i = Math.Min(i, channel.Length - 1);
		return NormalizeOrZero(vector - channel[i]);
	}

	private static Vector2 NormalizeOrZero(Vector2 v)
	{
		if (!(v.LengthSquared() < 1E-06f))
		{
			return Vector2.Normalize(v);
		}
		return Vector2.Zero;
	}

	private static float[,] BuildStreamMouthFadeBrush(int radiusPixels, float circleRadius)
	{
		int num = radiusPixels * 2 + 1;
		float[,] array = new float[num, num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = j - radiusPixels;
				float num3 = i - radiusPixels;
				float num4 = MathF.Sqrt(num2 * num2 + num3 * num3);
				float num5 = num4 / circleRadius;
				if (num5 < 1f)
				{
					float num6 = 1f - num5;
					num6 = num6 * num6 * (3f - 2f * num6);
					array[i, j] = num6;
				}
			}
		}
		return array;
	}

	private void StampStreamMouthFadeCircle(ushort[] streamMouthFadePixels, float[,] circlePattern, int radiusPixels, Vector2 circleCenterPoint)
	{
		int num = Math.Max(0, (int)(circleCenterPoint.X - (float)radiusPixels));
		int num2 = Math.Max(0, (int)(circleCenterPoint.Y - (float)radiusPixels));
		int num3 = Math.Min(WidthPixels, (int)(circleCenterPoint.X + (float)radiusPixels + 1f));
		int num4 = Math.Min(HeightPixels, (int)(circleCenterPoint.Y + (float)radiusPixels + 1f));
		for (int i = num2; i < num4; i++)
		{
			for (int j = num; j < num3; j++)
			{
				float num5 = (float)j - circleCenterPoint.X;
				float num6 = (float)i - circleCenterPoint.Y;
				int num7 = (int)(num5 + (float)radiusPixels);
				int num8 = (int)(num6 + (float)radiusPixels);
				if (num7 < 0 || num7 >= circlePattern.GetLength(1) || num8 < 0 || num8 >= circlePattern.GetLength(0))
				{
					continue;
				}
				float num9 = circlePattern[num8, num7];
				if (num9 > 0f)
				{
					int num10 = i * WidthPixels + j;
					ushort num11 = (ushort)(num9 * 65535f);
					if (num11 > streamMouthFadePixels[num10])
					{
						streamMouthFadePixels[num10] = num11;
					}
				}
			}
		}
	}

	public void DebugMapDrawChunkPoints(Graphics g, Color regularColor, Color drainColor)
	{
		base.DrawChunkPointsOnDebugMap(g, regularColor, drainColor, 0);
	}

	public IReadOnlyDictionary<(int X, int Z), int> GetFinalCourseChildDrainCells(ChunkScale childScale)
	{
		return finalCourseChildCellsByScale.GetOrAdd(childScale, BuildFinalCourseChildDrainCells);
	}

	private IReadOnlyDictionary<(int X, int Z), int> BuildFinalCourseChildDrainCells(ChunkScale childScale)
	{
		Dictionary<(int, int), int> dictionary = new Dictionary<(int, int), int>();
		Vector2[] curvePoints = CurvePoints;
		if (curvePoints == null || curvePoints.Length == 0)
		{
			return dictionary;
		}
		int num = childScale.BlockSize();
		Dictionary<(int, int), float> dictionary2 = new Dictionary<(int, int), float>();
		for (int i = 0; i < curvePoints.Length; i++)
		{
			WorldMapCoordinate? worldMapCoordinate = coordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)curvePoints[i].X, (int)curvePoints[i].Y));
			if (worldMapCoordinate.HasValue)
			{
				int num2 = FloorDiv(worldMapCoordinate.Value.X, num);
				int num3 = FloorDiv(worldMapCoordinate.Value.Z, num);
				float num4 = (float)(num2 * num) + (float)num / 2f;
				float num5 = (float)(num3 * num) + (float)num / 2f;
				float num6 = ((float)worldMapCoordinate.Value.X - num4) * ((float)worldMapCoordinate.Value.X - num4) + ((float)worldMapCoordinate.Value.Z - num5) * ((float)worldMapCoordinate.Value.Z - num5);
				(int, int) key = (num2, num3);
				if (!dictionary2.TryGetValue(key, out var value) || num6 < value)
				{
					dictionary2[key] = num6;
					dictionary[key] = i;
				}
			}
		}
		return dictionary;
	}

	private static int FloorDiv(int value, int divisor)
	{
		return (int)Math.Floor((double)value / (double)divisor);
	}

	private WorldMapCoordinate? ResolveParentConnectionMouth(TCoordinate drainChunkCoordinate)
	{
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage == null)
		{
			return null;
		}
		ParentStreamConnection ownParentConnection = GetOwnParentConnection(drainChunkCoordinate, watershedChunkStorage);
		if (ownParentConnection == null)
		{
			return null;
		}
		WorldMapCoordinate? result = TryResolveMouthOnParent(drainChunkCoordinate, ownParentConnection, watershedChunkStorage, out var droppedAsStale);
		if (result.HasValue || !droppedAsStale)
		{
			return result;
		}
		StreamDrainInfo? streamDrainInfo = CrossScaleStreamDrains.GetStreamDrainInfo(drainChunkCoordinate.X, drainChunkCoordinate.Z, drainChunkCoordinate.Scale, watershedChunkStorage);
		if (streamDrainInfo.HasValue)
		{
			if (streamDrainInfo.Value.ParentScale == ownParentConnection.ParentScale)
			{
				(int, int) parentDrain = streamDrainInfo.Value.ParentDrain;
				int parentDrainX = ownParentConnection.ParentDrainX;
				int parentDrainZ = ownParentConnection.ParentDrainZ;
				if (parentDrain.Item1 == parentDrainX && parentDrain.Item2 == parentDrainZ)
				{
					goto IL_00e4;
				}
			}
			string parentConnectionResolutionReport = ParentConnectionResolutionReport;
			ParentStreamConnection parentConnection = new ParentStreamConnection(streamDrainInfo.Value.ParentScale, streamDrainInfo.Value.ParentDrain);
			result = TryResolveMouthOnParent(drainChunkCoordinate, parentConnection, watershedChunkStorage, out var _);
			ParentConnectionResolutionReport = parentConnectionResolutionReport + "; RETRIED with re-derived parent → " + ParentConnectionResolutionReport;
			return result;
		}
		goto IL_00e4;
		IL_00e4:
		return null;
	}

	private WorldMapCoordinate? TryResolveMouthOnParent(TCoordinate drainChunkCoordinate, ParentStreamConnection parentConnection, WatershedChunkStorage chunkStorage, out bool droppedAsStale)
	{
		droppedAsStale = false;
		string text = $"{parentConnection.ParentScale} parent ({parentConnection.ParentDrainX}, {parentConnection.ParentDrainZ})";
		Vector2[] array = null;
		int[] array2 = null;
		float[] array3 = null;
		float[] array4 = null;
		StreamCoordinateTransformerBase<LargeChunkMapCoordinate> largeTransformer = null;
		StreamCoordinateTransformerBase<MassiveChunkMapCoordinate> massiveTransformer = null;
		(int, int) streamMapDrainChunkCoordinate = (parentConnection.ParentDrainX, parentConnection.ParentDrainZ);
		if (parentConnection.ParentScale == ChunkScale.Massive)
		{
			MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = chunkStorage.GetCachedMassiveStreamMapAsync(streamMapDrainChunkCoordinate).Result?.MainStreamOfStreamSystem;
			array = mainStreamMap?.CurvePoints;
			array2 = mainStreamMap?.CurvePointRawTerrainHeights;
			array3 = mainStreamMap?.CurvePointSmoothedSlopeDisplacements;
			array4 = mainStreamMap?.CurvePointEnvelopeCarves;
			massiveTransformer = mainStreamMap?.CoordinateTransformer;
		}
		else
		{
			MainStreamMap<LargeChunkMapCoordinate> mainStreamMap2 = chunkStorage.GetCachedLargeStreamMapAsync(streamMapDrainChunkCoordinate).Result?.MainStreamOfStreamSystem;
			array = mainStreamMap2?.CurvePoints;
			array2 = mainStreamMap2?.CurvePointRawTerrainHeights;
			array3 = mainStreamMap2?.CurvePointSmoothedSlopeDisplacements;
			array4 = mainStreamMap2?.CurvePointEnvelopeCarves;
			largeTransformer = mainStreamMap2?.CoordinateTransformer;
		}
		if (array == null || array.Length < 2)
		{
			ParentConnectionResolutionReport = "UNRESOLVED: " + text + " stream map/curve unavailable; built unconnected";
			return null;
		}
		Func<Vector2, WorldMapCoordinate?> func = ((massiveTransformer != null) ? ((Func<Vector2, WorldMapCoordinate?>)((Vector2 px) => massiveTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)px.X, (int)px.Y)))) : ((Func<Vector2, WorldMapCoordinate?>)((Vector2 px) => largeTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)px.X, (int)px.Y)))));
		Func<WorldMapCoordinate, PixelMapCoordinate?> func2 = ((massiveTransformer != null) ? ((Func<WorldMapCoordinate, PixelMapCoordinate?>)((WorldMapCoordinate world) => massiveTransformer.WorldToPixelCoordinate(world))) : ((Func<WorldMapCoordinate, PixelMapCoordinate?>)((WorldMapCoordinate world) => largeTransformer.WorldToPixelCoordinate(world))));
		int num = drainChunkCoordinate.Scale.BlockSize();
		WorldMapCoordinate arg = new WorldMapCoordinate(drainChunkCoordinate.X * num + num / 2, drainChunkCoordinate.Z * num + num / 2);
		PixelMapCoordinate? pixelMapCoordinate = func2(arg);
		if (!pixelMapCoordinate.HasValue)
		{
			ParentConnectionResolutionReport = "DROPPED: drain chunk centre lies outside the " + text + " map bounds; built unconnected";
			return null;
		}
		int item = StreamMapBase<TCoordinate>.FindNearestCurvePointOnPath(array, pixelMapCoordinate.Value.X, pixelMapCoordinate.Value.Z).nearestIdx;
		WorldMapCoordinate? worldMapCoordinate = func(array[item]);
		int val = (int)(((float)WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS + 0.5f) * (float)num);
		int num2 = Math.Min(parentConnection.ParentScale.BlockSize() * 2, val);
		if (!worldMapCoordinate.HasValue)
		{
			ParentConnectionResolutionReport = "DROPPED: nearest " + text + " centerline point maps outside the parent map; built unconnected";
			return null;
		}
		int num3 = Math.Max(Math.Abs(worldMapCoordinate.Value.X - arg.X), Math.Abs(worldMapCoordinate.Value.Z - arg.Z));
		if (num3 > num2)
		{
			droppedAsStale = true;
			ParentConnectionResolutionReport = $"DROPPED stale: {text} final centerline is {num3} blocks from the drain chunk centre (cap {num2}) — parent course moved by meandering/truncation/oxbow cuts; built unconnected";
			return null;
		}
		int num4 = Math.Max(0, item - MergeDownstreamOffsetCurvePoints());
		WorldMapCoordinate? result = null;
		for (int num5 = num4; num5 <= item; num5++)
		{
			WorldMapCoordinate? worldMapCoordinate2 = func(array[num5]);
			if (worldMapCoordinate2.HasValue && coordinateTransformer.WorldToPixelCoordinate(worldMapCoordinate2.Value).HasValue)
			{
				result = worldMapCoordinate2;
				num4 = num5;
				break;
			}
		}
		if (!result.HasValue)
		{
			ParentConnectionResolutionReport = $"DROPPED: no connection point on {text} centerline lands inside this map (projection {num3} blocks away); built unconnected";
			return null;
		}
		int value = Math.Max(Math.Abs(result.Value.X - arg.X), Math.Abs(result.Value.Z - arg.Z));
		ParentConnectionResolutionReport = $"CONNECTED to {text} at world ({result.Value.X}, {result.Value.Z}), {value} blocks from drain chunk centre (projection {num3}, cap {num2})";
		Vector2?[] array5 = new Vector2?[array.Length];
		for (int num6 = 0; num6 < array.Length; num6++)
		{
			WorldMapCoordinate? worldMapCoordinate3 = func(array[num6]);
			PixelMapCoordinate? pixelMapCoordinate2 = (worldMapCoordinate3.HasValue ? coordinateTransformer.WorldToPixelCoordinate(worldMapCoordinate3.Value) : ((PixelMapCoordinate?)null));
			array5[num6] = (pixelMapCoordinate2.HasValue ? new Vector2?(new Vector2(pixelMapCoordinate2.Value.X, pixelMapCoordinate2.Value.Z)) : ((Vector2?)null));
		}
		parentCenterlineChildPx = array5;
		parentCarvedBedHeights = BuildParentCarvedBedHeights(array.Length, array2, array3, array4);
		if (parentCarvedBedHeights != null)
		{
			ParentConnectionBedFloor = parentCarvedBedHeights[num4];
		}
		return result;
	}

	private static float[] BuildParentCarvedBedHeights(int curveLength, int[] rawTerrainHeights, float[] slopeDisplacements, float[] envelopeCarves)
	{
		if (rawTerrainHeights == null || rawTerrainHeights.Length != curveLength)
		{
			return null;
		}
		bool flag = slopeDisplacements != null && slopeDisplacements.Length == curveLength;
		bool flag2 = envelopeCarves != null && envelopeCarves.Length == curveLength;
		float[] array = new float[curveLength];
		for (int i = 0; i < curveLength; i++)
		{
			float num = rawTerrainHeights[i];
			if (flag)
			{
				num -= slopeDisplacements[i];
			}
			if (flag2)
			{
				num -= envelopeCarves[i];
			}
			array[i] = num;
		}
		return array;
	}

	private static (int X, int Z) ResolveTypeSourceDrain(TCoordinate drainChunkCoordinate)
	{
		return (WatershedsMod.Instance?.watershedGeneration?.chunkStorage)?.ResolveStreamTypeSourceDrain(drainChunkCoordinate.X, drainChunkCoordinate.Z, drainChunkCoordinate.Scale) ?? (drainChunkCoordinate.X, drainChunkCoordinate.Z);
	}

	private static ParentStreamConnection GetOwnParentConnection(TCoordinate drainChunkCoordinate, WatershedChunkStorage chunkStorage)
	{
		return drainChunkCoordinate.Scale switch
		{
			ChunkScale.Small => chunkStorage.GetDrainChunksStream((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z))?.ParentConnection, 
			ChunkScale.Large => chunkStorage.GetLargeStreamSystem((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z))?.ParentConnection, 
			_ => null, 
		};
	}

	private static int MergeDownstreamOffsetCurvePoints()
	{
		float num = Math.Max(0.0001f, WatershedsConfigAccess.CURVE_POINT_SPACING);
		return Math.Max(0, (int)Math.Round(WatershedsConfigAccess.Tributary_MERGE_DOWNSTREAM_OFFSET_BLOCKS / num));
	}

	public void FinalizeParentConnection()
	{
		if (parentCenterlineChildPx == null || parentConnectionFinalized || (meanderingDeferred && !IsMeanderingComplete))
		{
			return;
		}
		parentConnectionFinalized = true;
		if (CurvePoints != null && CurvePoints.Length >= 2)
		{
			bool flag = false;
			Vector2[] array = TruncateCurveAgainstParent(CurvePoints);
			if (array != null)
			{
				CurvePoints = array;
				flag = true;
			}
			if (flag | TruncateHistoricalCurvesAgainstParent())
			{
				UpdateParentConnectionBedFloorFromMouth();
				RecomputeCurveDerivedData();
			}
		}
	}

	private void UpdateParentConnectionBedFloorFromMouth()
	{
		if (parentCarvedBedHeights != null && CurvePoints != null && CurvePoints.Length != 0)
		{
			int num = FindNearestParentCenterlineIndex(CurvePoints[0]);
			if (num >= 0 && num < parentCarvedBedHeights.Length)
			{
				ParentConnectionBedFloor = parentCarvedBedHeights[num];
			}
		}
	}

	private Vector2[] TruncateCurveAgainstParent(Vector2[] curvePoints)
	{
		if (curvePoints == null || curvePoints.Length < 2)
		{
			return null;
		}
		int searchStartIndex = curvePoints.Length - 1;
		int searchEndIndex = Math.Min(32, curvePoints.Length - 2);
		var (vector, num) = FindEarlyParentOverlap(curvePoints, searchStartIndex, searchEndIndex, WatershedsConfigAccess.TRIBUTARY_PARENT_PROXIMITY_THRESHOLD);
		if (!vector.HasValue || num <= 0)
		{
			return null;
		}
		return TruncateAndBridgeMouth(curvePoints, vector.Value, num);
	}

	private (Vector2? cutoffPoint, int cutoffIndex) FindEarlyParentOverlap(Vector2[] curvePoints, int searchStartIndex, int searchEndIndex, float proximityThreshold)
	{
		Vector2?[] array = parentCenterlineChildPx;
		Vector2? item = null;
		int num = -1;
		for (int num2 = searchStartIndex; num2 > searchEndIndex; num2--)
		{
			Vector2 vector = curvePoints[num2];
			Vector2 vector2 = curvePoints[num2 - 1];
			float num3 = (float)num2 / (float)(curvePoints.Length - 1);
			float num4 = (1f - num3) * (float)ChunkPointCount;
			float distanceFromSourceScalar = num4 / StreamScalingAnchorLength;
			float num5 = StreamMapBase<TCoordinate>.WidthAtDistanceFromSource(MinimumBedWidth, StreambedWidthAtAnchor, distanceFromSourceScalar);
			float num6 = proximityThreshold * num5;
			for (int i = 1; i < array.Length; i++)
			{
				if (array[i].HasValue && array[i - 1].HasValue)
				{
					Vector2 value = array[i].Value;
					Vector2 value2 = array[i - 1].Value;
					if (MeanderingAlgorithm.LineSegmentsIntersect(vector, vector2, value, value2, out var intersection) && (!item.HasValue || num2 > num))
					{
						item = intersection;
						num = num2;
					}
					float num7 = MeanderingAlgorithm.SegmentToSegmentDistance(vector, vector2, value, value2);
					if (num7 > 0f && num7 < num6 && (!item.HasValue || num2 > num))
					{
						item = (vector + vector2) * 0.5f;
						num = num2;
					}
				}
			}
		}
		return (cutoffPoint: item, cutoffIndex: num);
	}

	private Vector2[] TruncateAndBridgeMouth(Vector2[] curvePoints, Vector2 cutoffPoint, int cutoffIndex)
	{
		Vector2 vector = FindDownstreamParentConnectionPoint(cutoffPoint);
		int num = curvePoints.Length - cutoffIndex;
		Vector2 vector2 = curvePoints[cutoffIndex];
		float num2 = Vector2.Distance(vector2, vector);
		float num3 = Math.Max(0.0001f, WatershedsConfigAccess.CURVE_POINT_SPACING * pixelScaleFactor);
		int num4 = Math.Max(1, (int)(num2 / num3));
		int num5 = num4 + num;
		int minimumLength = num5 * 3;
		Vector2[] array = ArrayPool<Vector2>.Shared.Rent(minimumLength);
		Vector2[] array2 = ArrayPool<Vector2>.Shared.Rent(minimumLength);
		try
		{
			for (int i = 0; i < num4; i++)
			{
				float amount = (float)i / (float)num4;
				array[i] = Vector2.Lerp(vector, vector2, amount);
			}
			Array.Copy(curvePoints, cutoffIndex, array, num4, num);
			int windowRadius = (braidedStreamEnabled ? WatershedsConfigAccess.BRAIDED_SMOOTHING_WINDOW_RADIUS : WatershedsConfigAccess.MEANDERING_SMOOTHING_WINDOW_RADIUS);
			float strength = (braidedStreamEnabled ? WatershedsConfigAccess.BRAIDED_SMOOTHING_STRENGTH : WatershedsConfigAccess.MEANDERING_SMOOTHING_STRENGTH);
			MeanderingAlgorithm.SmoothPathInto(array, num5, array2, windowRadius, strength);
			int num6 = MeanderingMath.ResamplePointsIntoBuffer(array2, num5, array, num3);
			Vector2[] array3 = new Vector2[num6];
			Array.Copy(array, array3, num6);
			return array3;
		}
		finally
		{
			ArrayPool<Vector2>.Shared.Return(array);
			ArrayPool<Vector2>.Shared.Return(array2);
		}
	}

	private Vector2 FindDownstreamParentConnectionPoint(Vector2 cutoffPoint)
	{
		Vector2?[] array = parentCenterlineChildPx;
		int num = FindNearestParentCenterlineIndex(cutoffPoint);
		if (num < 0)
		{
			return cutoffPoint;
		}
		int i;
		for (i = Math.Max(0, num - MergeDownstreamOffsetCurvePoints()); i < num && !array[i].HasValue; i++)
		{
		}
		return array[i] ?? array[num].Value;
	}

	private int FindNearestParentCenterlineIndex(Vector2 point)
	{
		Vector2?[] array = parentCenterlineChildPx;
		int result = -1;
		float num = float.MaxValue;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].HasValue)
			{
				float num2 = Vector2.DistanceSquared(array[i].Value, point);
				if (num2 < num)
				{
					num = num2;
					result = i;
				}
			}
		}
		return result;
	}

	private bool TruncateHistoricalCurvesAgainstParent()
	{
		if (HistoricalCurvePoints == null || HistoricalCurvePoints.Count == 0)
		{
			return false;
		}
		bool result = false;
		for (int i = 0; i < HistoricalCurvePoints.Count; i++)
		{
			Vector2[] array = TruncateCurveAgainstParent(HistoricalCurvePoints[i]);
			if (array != null)
			{
				HistoricalCurvePoints[i] = array;
				result = true;
			}
		}
		return result;
	}
}
