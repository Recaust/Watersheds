using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.DebugMaps;

public class MapLayerDebugMassiveChunkProfiledGenTime(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration) : MapLayerBase(seed)
{
	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 128;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 128;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(xCoord, zCoord).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		MassiveChunkMapCoordinate massiveChunkMapCoordinate2 = new MassiveChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		MassiveChunkMapCoordinate initialChunkCoordinate = new MassiveChunkMapCoordinate(massiveChunkMapCoordinate2.X + massiveChunkMapCoordinate.X, massiveChunkMapCoordinate2.Z + massiveChunkMapCoordinate.Z);
		return GenerateMassiveChunkPerformanceMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoordinate);
	}

	private int[] GenerateMassiveChunkPerformanceMap(int mapSizeX, int mapSizeZ, int chunkBorderX, int chunkBorderZ, int pixelPadding, int displayStep, MassiveChunkMapCoordinate initialChunkCoordinate)
	{
		int[] array = new int[mapSizeX * mapSizeZ];
		for (int i = pixelPadding; i <= mapSizeX - pixelPadding; i += displayStep)
		{
			for (int j = pixelPadding; j <= mapSizeZ - pixelPadding; j += displayStep)
			{
				MassiveChunkMapCoordinate massiveChunkMapCoordinate = new MassiveChunkMapCoordinate(i / displayStep, j / displayStep);
				MassiveChunkMapCoordinate massiveChunkMapCoordinate2 = new MassiveChunkMapCoordinate(initialChunkCoordinate.X + massiveChunkMapCoordinate.X, initialChunkCoordinate.Z + massiveChunkMapCoordinate.Z);
				if (massiveChunkMapCoordinate2.X >= 0 && massiveChunkMapCoordinate2.Z >= 0 && massiveChunkMapCoordinate2.X <= chunkBorderX && massiveChunkMapCoordinate2.Z <= chunkBorderZ)
				{
					MassiveWatershedChunk massive = watershedGeneration.chunkStorage.GetMassive((X: massiveChunkMapCoordinate2.X, Z: massiveChunkMapCoordinate2.Z));
					if (massive != null && massive.Type != ChunkType.OUT_OF_BOUNDS)
					{
						double totalTime = massive.Profile.GetTotalTime();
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
