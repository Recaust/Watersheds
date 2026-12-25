using System.Collections.Generic;
using System.Numerics;
using Vintagestory.API.Util;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems.StreamMapping;

namespace Watersheds.WorldGen.Storage;

internal static class StreamMapDiskConverter
{
	public static byte[] SerializeSmall(SmallStreamMap streamMap)
	{
		StreamMapDiskRecord data = BuildRecord(streamMap, ChunkScale.Small, streamMap.MainStream.MainStreamDrainChunkCoordinate.X, streamMap.MainStream.MainStreamDrainChunkCoordinate.Z, WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		return SerializerUtil.Serialize(data);
	}

	public static byte[] SerializeLarge(LargeStreamMap streamMap)
	{
		StreamMapDiskRecord data = BuildRecord(streamMap, ChunkScale.Large, streamMap.MainStream.MainStreamDrainChunkCoordinate.X, streamMap.MainStream.MainStreamDrainChunkCoordinate.Z, WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		return SerializerUtil.Serialize(data);
	}

	public static byte[] SerializeMassive(MassiveStreamMap streamMap)
	{
		StreamMapDiskRecord data = BuildRecord(streamMap, ChunkScale.Massive, streamMap.MainStream.MainStreamDrainChunkCoordinate.X, streamMap.MainStream.MainStreamDrainChunkCoordinate.Z, WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL);
		return SerializerUtil.Serialize(data);
	}

	public static SmallStreamMap DeserializeSmall(byte[] bytes)
	{
		StreamMapDiskRecord streamMapDiskRecord = SerializerUtil.Deserialize<StreamMapDiskRecord>(bytes);
		if (streamMapDiskRecord == null)
		{
			return null;
		}
		if (streamMapDiskRecord.SchemaVersion != 11 || streamMapDiskRecord.ScaleId != ChunkScale.Small.StableId())
		{
			return null;
		}
		if (!RecordMatchesCurrentConfig(streamMapDiskRecord, ChunkScale.Small))
		{
			return null;
		}
		SmallChunkMapCoordinate drainCoordinate = new SmallChunkMapCoordinate(streamMapDiskRecord.DrainX, streamMapDiskRecord.DrainZ);
		MainStreamMap<SmallChunkMapCoordinate> mainStreamMap = BuildMainStream(streamMapDiskRecord, drainCoordinate);
		if (mainStreamMap == null)
		{
			return null;
		}
		return new SmallStreamMap(mainStreamMap);
	}

	public static LargeStreamMap DeserializeLarge(byte[] bytes)
	{
		StreamMapDiskRecord streamMapDiskRecord = SerializerUtil.Deserialize<StreamMapDiskRecord>(bytes);
		if (streamMapDiskRecord == null)
		{
			return null;
		}
		if (streamMapDiskRecord.SchemaVersion != 11 || streamMapDiskRecord.ScaleId != ChunkScale.Large.StableId())
		{
			return null;
		}
		if (!RecordMatchesCurrentConfig(streamMapDiskRecord, ChunkScale.Large))
		{
			return null;
		}
		LargeChunkMapCoordinate drainCoordinate = new LargeChunkMapCoordinate(streamMapDiskRecord.DrainX, streamMapDiskRecord.DrainZ);
		MainStreamMap<LargeChunkMapCoordinate> mainStreamMap = BuildMainStream(streamMapDiskRecord, drainCoordinate);
		if (mainStreamMap == null)
		{
			return null;
		}
		return new LargeStreamMap(mainStreamMap);
	}

	public static MassiveStreamMap DeserializeMassive(byte[] bytes)
	{
		StreamMapDiskRecord streamMapDiskRecord = SerializerUtil.Deserialize<StreamMapDiskRecord>(bytes);
		if (streamMapDiskRecord == null)
		{
			return null;
		}
		if (streamMapDiskRecord.SchemaVersion != 11 || streamMapDiskRecord.ScaleId != ChunkScale.Massive.StableId())
		{
			return null;
		}
		if (!RecordMatchesCurrentConfig(streamMapDiskRecord, ChunkScale.Massive))
		{
			return null;
		}
		MassiveChunkMapCoordinate drainCoordinate = new MassiveChunkMapCoordinate(streamMapDiskRecord.DrainX, streamMapDiskRecord.DrainZ);
		MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = BuildMainStream(streamMapDiskRecord, drainCoordinate);
		if (mainStreamMap == null)
		{
			return null;
		}
		return new MassiveStreamMap(mainStreamMap);
	}

	private static StreamMapDiskRecord BuildRecord<TCoordinate>(StreamMap<TCoordinate> streamMap, ChunkScale scale, int drainX, int drainZ, int blockColumnsPerPixel) where TCoordinate : IChunkCoordinate
	{
		MainStreamMap<TCoordinate> mainStream = streamMap.MainStream;
		return new StreamMapDiskRecord
		{
			SchemaVersion = 11,
			DrainX = drainX,
			DrainZ = drainZ,
			IsLargeScale = (scale == ChunkScale.Large),
			ScaleId = scale.StableId(),
			WidthPixels = mainStream.WidthPixels,
			HeightPixels = mainStream.HeightPixels,
			MaxStreamSizeInChunks = mainStream.MaxStreamSizeInChunks,
			BlockColumnsPerPixel = blockColumnsPerPixel,
			IsRiverDrainStream = mainStream.IsRiverDrainStream,
			BraidedStreamEnabled = mainStream.BraidedStreamEnabled,
			MeanderingEnabled = mainStream.MeanderingEnabled,
			MeanderDirectionFlipped = mainStream.MeanderDirectionFlipped,
			Proximity = ToLayerRecord(mainStream.Proximity),
			PositionRatio = ToLayerRecord(mainStream.PositionRatio),
			ChunkPointCount = mainStream.ChunkPointCount,
			ChunkPointPixelsXY = FlattenVector2Array(mainStream.GetChunkPointDebugPixels()),
			MainStreamMouthFadeAlpha = ToLayerRecord(mainStream.StreamMouthFade),
			BedHistoricalPathIndex = ToLayerRecord(mainStream.BedHistoricalPathIndex),
			CurvePointsXY = FlattenVector2Array(mainStream.CurvePoints),
			CurvePointDistancesToEnd = mainStream.CurvePointDistancesToEnd,
			CurvePointSmoothedSlopeDisplacements = mainStream.CurvePointSmoothedSlopeDisplacements,
			CurvePointSmoothedHeightDifferences = mainStream.CurvePointSmoothedHeightDifferences,
			CurvePointRawTerrainHeights = mainStream.CurvePointRawTerrainHeights,
			CurvePointPoolDepths = mainStream.CurvePointPoolDepths,
			SectionBedWidthBoosts = mainStream.SectionBedWidthBoosts,
			HistoricalCurvePointsXY = FlattenHistoricalCurves(mainStream.HistoricalCurvePoints),
			ParentConnectionBedFloor = (float.IsNegativeInfinity(mainStream.ParentConnectionBedFloor) ? 0f : mainStream.ParentConnectionBedFloor),
			ParentConnectionResolutionReport = mainStream.ParentConnectionResolutionReport,
			DistributaryFanApplied = mainStream.DistributaryFanApplied,
			WasParentConnectedStream = mainStream.IsParentConnectedStream
		};
	}

	private static bool RecordMatchesCurrentConfig(StreamMapDiskRecord record, ChunkScale scale)
	{
		int num = WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER;
		int sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL = WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		int num2 = (num * 2 + 1) * scale.BlockSize() / sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL;
		if (record.MaxStreamSizeInChunks == num && record.BlockColumnsPerPixel == sTREAM_MAP_BLOCK_COLUMNS_PER_PIXEL && record.WidthPixels == num2)
		{
			return record.HeightPixels == num2;
		}
		return false;
	}

	private static MainStreamMap<TCoordinate> BuildMainStream<TCoordinate>(StreamMapDiskRecord record, TCoordinate drainCoordinate) where TCoordinate : IChunkCoordinate
	{
		Vector2[] array = UnflattenVector2Array(record.CurvePointsXY);
		List<Vector2[]> historicalCurvePoints = UnflattenHistoricalCurves(record.HistoricalCurvePointsXY);
		Vector2[] chunkPointDebugPixels = UnflattenVector2Array(record.ChunkPointPixelsXY);
		if (array == null || record.ChunkPointCount <= 0)
		{
			return null;
		}
		IStreamMapLayer proximity = null;
		IStreamMapLayer positionRatio = null;
		IStreamMapLayer bedHistoricalPathIndex = null;
		IStreamMapLayer streamMouthFadeAlpha = BuildLayer(record.MainStreamMouthFadeAlpha);
		return new MainStreamMap<TCoordinate>(drainCoordinate, record.BlockColumnsPerPixel, record.IsRiverDrainStream, proximity, positionRatio, streamMouthFadeAlpha, bedHistoricalPathIndex, array, record.CurvePointDistancesToEnd, record.CurvePointSmoothedSlopeDisplacements, record.CurvePointSmoothedHeightDifferences, record.CurvePointRawTerrainHeights, record.CurvePointPoolDepths, record.SectionBedWidthBoosts, historicalCurvePoints, record.ChunkPointCount, chunkPointDebugPixels, (record.ParentConnectionBedFloor == 0f) ? float.NegativeInfinity : record.ParentConnectionBedFloor, record.DistributaryFanApplied, record.WasParentConnectedStream)
		{
			ParentConnectionResolutionReport = record.ParentConnectionResolutionReport
		};
	}

	private static CompressedLayerRecord ToLayerRecord(IStreamMapLayer layerLayer)
	{
		if (!(layerLayer is StreamMapLayerCompressed streamMapLayerCompressed))
		{
			return null;
		}
		byte[][] compressedChunks = streamMapLayerCompressed.GetCompressedChunks();
		bool[] isChunkEmpty = streamMapLayerCompressed.GetIsChunkEmpty();
		int num = compressedChunks.Length;
		List<CompressedSubChunkRecord> list = new List<CompressedSubChunkRecord>(num);
		for (int i = 0; i < num; i++)
		{
			list.Add(new CompressedSubChunkRecord
			{
				IsEmpty = isChunkEmpty[i],
				Bytes = (isChunkEmpty[i] ? null : compressedChunks[i])
			});
		}
		return new CompressedLayerRecord
		{
			Width = streamMapLayerCompressed.Width,
			Height = streamMapLayerCompressed.Height,
			NumChunksX = streamMapLayerCompressed.NumChunksX,
			NumChunksY = streamMapLayerCompressed.NumChunksY,
			SubChunks = list
		};
	}

	private static StreamMapLayerCompressed BuildLayer(CompressedLayerRecord record)
	{
		if (record == null || record.SubChunks == null)
		{
			return null;
		}
		int count = record.SubChunks.Count;
		byte[][] array = new byte[count][];
		bool[] array2 = new bool[count];
		for (int i = 0; i < count; i++)
		{
			CompressedSubChunkRecord compressedSubChunkRecord = record.SubChunks[i];
			array2[i] = compressedSubChunkRecord.IsEmpty;
			array[i] = (compressedSubChunkRecord.IsEmpty ? null : compressedSubChunkRecord.Bytes);
		}
		return new StreamMapLayerCompressed(record.Width, record.Height, array, array2);
	}

	private static float[] FlattenVector2Array(Vector2[] points)
	{
		if (points == null)
		{
			return null;
		}
		float[] array = new float[points.Length * 2];
		for (int i = 0; i < points.Length; i++)
		{
			array[i * 2] = points[i].X;
			array[i * 2 + 1] = points[i].Y;
		}
		return array;
	}

	private static Vector2[] UnflattenVector2Array(float[] flat)
	{
		if (flat == null)
		{
			return null;
		}
		int num = flat.Length / 2;
		Vector2[] array = new Vector2[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = new Vector2(flat[i * 2], flat[i * 2 + 1]);
		}
		return array;
	}

	private static List<HistoricalCurveRecord> FlattenHistoricalCurves(List<Vector2[]> historical)
	{
		if (historical == null || historical.Count == 0)
		{
			return null;
		}
		List<HistoricalCurveRecord> list = new List<HistoricalCurveRecord>(historical.Count);
		foreach (Vector2[] item in historical)
		{
			list.Add(new HistoricalCurveRecord
			{
				PointsXY = FlattenVector2Array(item)
			});
		}
		return list;
	}

	private static List<Vector2[]> UnflattenHistoricalCurves(List<HistoricalCurveRecord> records)
	{
		if (records == null || records.Count == 0)
		{
			return null;
		}
		List<Vector2[]> list = new List<Vector2[]>(records.Count);
		foreach (HistoricalCurveRecord record in records)
		{
			list.Add(UnflattenVector2Array(record.PointsXY));
		}
		return list;
	}
}
