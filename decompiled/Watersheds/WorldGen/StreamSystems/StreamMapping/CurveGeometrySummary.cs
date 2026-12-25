using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class CurveGeometrySummary
{
	public int CurvePointCount { get; set; }

	public int MapWidthPixels { get; set; }

	public int MapHeightPixels { get; set; }

	public float MinPixelX { get; set; }

	public float MinPixelZ { get; set; }

	public float MaxPixelX { get; set; }

	public float MaxPixelZ { get; set; }

	public WorldMapCoordinate MouthWorld { get; set; }

	public WorldMapCoordinate SourceWorld { get; set; }

	public float LargestSegmentLengthPixels { get; set; }

	public int LargestSegmentStartIndex { get; set; }

	public WorldMapCoordinate LargestSegmentFromWorld { get; set; }

	public WorldMapCoordinate LargestSegmentToWorld { get; set; }

	public int OffMapPointCount { get; set; }

	public int NearCornerPointCount { get; set; }

	public int NonFinitePointCount { get; set; }
}
