using System;

namespace Watersheds.WorldGen.Coordinates;

public static class CoordinateDistance
{
	public static int GetManhattanDistance(SmallChunkMapCoordinate a, SmallChunkMapCoordinate b)
	{
		return Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);
	}

	public static int GetManhattanDistance(LargeChunkMapCoordinate a, LargeChunkMapCoordinate b)
	{
		return Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);
	}

	public static int GetManhattanDistance(WorldMapCoordinate a, WorldMapCoordinate b)
	{
		return Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);
	}

	public static float GetManhattanDistance(PixelMapCoordinate a, PixelMapCoordinate b)
	{
		return Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);
	}
}
