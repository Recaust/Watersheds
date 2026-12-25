using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.DebugMaps;

public class MapLayerDebugLargeChunkProfiledGenTime(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration) : MapLayerBase(seed)
{
	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 64;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 64;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(xCoord, zCoord).ToLargeChunkCoordinate();
		LargeChunkMapCoordinate largeChunkMapCoordinate2 = new LargeChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		LargeChunkMapCoordinate initialChunkCoordinate = new LargeChunkMapCoordinate(largeChunkMapCoordinate2.X + largeChunkMapCoordinate.X, largeChunkMapCoordinate2.Z + largeChunkMapCoordinate.Z);
		return GenerateLargeChunkPerformanceMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoordinate);
	}

	private int[] GenerateLargeChunkPerformanceMap(int mapSizeX, int mapSizeZ, int chunkBorderX, int chunkBorderZ, int pixelPadding, int displayStep, LargeChunkMapCoordinate initialChunkCoordinate)
	{
		int[] array = new int[mapSizeX * mapSizeZ];
		for (int i = pixelPadding; i <= mapSizeX - pixelPadding; i += displayStep)
		{
			for (int j = pixelPadding; j <= mapSizeZ - pixelPadding; j += displayStep)
			{
				LargeChunkMapCoordinate largeChunkMapCoordinate = new LargeChunkMapCoordinate(i / displayStep, j / displayStep);
				LargeChunkMapCoordinate largeChunkMapCoordinate2 = new LargeChunkMapCoordinate(initialChunkCoordinate.X + largeChunkMapCoordinate.X, initialChunkCoordinate.Z + largeChunkMapCoordinate.Z);
				if (largeChunkMapCoordinate2.X >= 0 && largeChunkMapCoordinate2.Z >= 0 && largeChunkMapCoordinate2.X <= chunkBorderX && largeChunkMapCoordinate2.Z <= chunkBorderZ)
				{
					LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate2.X, Z: largeChunkMapCoordinate2.Z));
					if (large != null && large.Type != ChunkType.OUT_OF_BOUNDS)
					{
						double totalTime = large.Profile.GetTotalTime();
						double value = Math.Min(totalTime, 2000.0);
						int h = (int)Normalize(value, 90.0, 0.0, 0.0, 100.0);
						int slopeColorRBG = ColorUtil.HsvToRgb(h, 255, 255);
						PlotLine(array, mapSizeX, i, j, i + 1, j + 1, slopeColorRBG, displayStep / 2, drawOverExistingPixel: false);
					}
				}
			}
		}
		return array;
	}

	private static double Normalize(double value, double scaleMax, double scaleMin, double valueMin, double valueMax)
	{
		double num = valueMax - valueMin;
		double num2 = scaleMax - scaleMin;
		return num2 * (value - valueMin) / num + scaleMin;
	}

	private static void PlotLine(int[] map, int sizeX, int x0, int y0, int x1, int y1, int slopeColorRBG, int strokeSize, bool drawOverExistingPixel)
	{
		int num = Math.Abs(x1 - x0);
		int num2 = ((x0 < x1) ? 1 : (-1));
		int num3 = -Math.Abs(y1 - y0);
		int num4 = ((y0 < y1) ? 1 : (-1));
		int num5 = num + num3;
		int upperBound = map.GetUpperBound(0);
		int lowerBound = map.GetLowerBound(0);
		while (true)
		{
			if (x0 >= 0 && x0 < sizeX && y0 >= 0 && y0 < sizeX)
			{
				for (int i = -strokeSize; i <= strokeSize; i++)
				{
					for (int j = -strokeSize; j <= strokeSize; j++)
					{
						int num6 = (y0 + j) * sizeX + x0 + i;
						if (num6 < upperBound && num6 > lowerBound && (drawOverExistingPixel || map[num6] == 0))
						{
							map[num6] = slopeColorRBG;
						}
					}
				}
			}
			if (x0 != x1 || y0 != y1)
			{
				int num7 = 2 * num5;
				if (num7 >= num3)
				{
					num5 += num3;
					x0 += num2;
				}
				if (num7 <= num)
				{
					num5 += num;
					y0 += num4;
				}
				continue;
			}
			break;
		}
	}
}
