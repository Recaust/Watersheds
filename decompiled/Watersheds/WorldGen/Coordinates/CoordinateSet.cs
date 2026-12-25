using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.Coordinates;

public static class CoordinateSet
{
	public static HashSet<SmallChunkMapCoordinate> GetSmallChunksInTaxicabDistance(SmallChunkMapCoordinate center, int radius)
	{
		HashSet<SmallChunkMapCoordinate> hashSet = new HashSet<SmallChunkMapCoordinate>();
		for (int i = -radius; i <= radius; i++)
		{
			for (int j = -radius; j <= radius; j++)
			{
				if (Math.Abs(i) + Math.Abs(j) <= radius)
				{
					hashSet.Add(new SmallChunkMapCoordinate(center.X + i, center.Z + j));
				}
			}
		}
		return hashSet;
	}

	public static HashSet<LargeChunkMapCoordinate> GetLargeChunksInTaxicabDistance(LargeChunkMapCoordinate center, int radius)
	{
		HashSet<LargeChunkMapCoordinate> hashSet = new HashSet<LargeChunkMapCoordinate>();
		for (int i = -radius; i <= radius; i++)
		{
			for (int j = -radius; j <= radius; j++)
			{
				if (Math.Abs(i) + Math.Abs(j) <= radius)
				{
					hashSet.Add(new LargeChunkMapCoordinate(center.X + i, center.Z + j));
				}
			}
		}
		return hashSet;
	}
}
