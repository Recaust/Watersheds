using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class StreamMapDiskRecord
{
	[ProtoMember(1)]
	public int SchemaVersion { get; set; }

	[ProtoMember(2)]
	public int DrainX { get; set; }

	[ProtoMember(3)]
	public int DrainZ { get; set; }

	[ProtoMember(4)]
	public bool IsLargeScale { get; set; }

	[ProtoMember(5)]
	public int WidthPixels { get; set; }

	[ProtoMember(6)]
	public int HeightPixels { get; set; }

	[ProtoMember(7)]
	public int MaxStreamSizeInChunks { get; set; }

	[ProtoMember(8)]
	public int BlockColumnsPerPixel { get; set; }

	[ProtoMember(9)]
	public bool IsRiverDrainStream { get; set; }

	[ProtoMember(10)]
	public bool BraidedStreamEnabled { get; set; }

	[ProtoMember(11)]
	public bool MeanderingEnabled { get; set; }

	[ProtoMember(12)]
	public bool MeanderDirectionFlipped { get; set; }

	[ProtoMember(19)]
	public CompressedLayerRecord MainStreamMouthFadeAlpha { get; set; }

	[ProtoMember(20)]
	public CompressedLayerRecord BedHistoricalPathIndex { get; set; }

	[ProtoMember(21)]
	public float[] CurvePointsXY { get; set; }

	[ProtoMember(22)]
	public float[] CurvePointDistancesToEnd { get; set; }

	[ProtoMember(23)]
	public float[] CurvePointSmoothedSlopeDisplacements { get; set; }

	[ProtoMember(24)]
	public float[] CurvePointSmoothedHeightDifferences { get; set; }

	[ProtoMember(25)]
	public int[] CurvePointRawTerrainHeights { get; set; }

	[ProtoMember(26)]
	public float[] CurvePointPoolDepths { get; set; }

	[ProtoMember(27)]
	public List<HistoricalCurveRecord> HistoricalCurvePointsXY { get; set; }

	[ProtoMember(29)]
	public int ScaleId { get; set; }

	[ProtoMember(30)]
	public float ParentConnectionBedFloor { get; set; }

	[ProtoMember(31)]
	public string ParentConnectionResolutionReport { get; set; }

	[ProtoMember(32)]
	public CompressedLayerRecord Proximity { get; set; }

	[ProtoMember(33)]
	public CompressedLayerRecord PositionRatio { get; set; }

	[ProtoMember(34)]
	public int ChunkPointCount { get; set; }

	[ProtoMember(35)]
	public float[] ChunkPointPixelsXY { get; set; }

	[ProtoMember(36)]
	public bool DistributaryFanApplied { get; set; }

	[ProtoMember(37)]
	public bool WasParentConnectedStream { get; set; }

	[ProtoMember(38)]
	public float[] SectionBedWidthBoosts { get; set; }
}
