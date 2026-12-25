using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.DebugMaps;

public class MapLayerDebugSmallChunkProfiledGenTime(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration) : MapLayerBase(seed)
{
	public readonly int flowIterationStage;

	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 32;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 32;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(xCoord, zCoord);
		SmallChunkMapCoordinate smallChunkMapCoordinate2 = Mapping.WorldToMapChunkCoordinate(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		SmallChunkMapCoordinate smallChunkMapCoordinate3 = new SmallChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		SmallChunkMapCoordinate initialChunkCoord = smallChunkMapCoordinate3 + smallChunkMapCoordinate2;
		return GenerateFlowIterationVectorMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoord);
		int[] GenerateFlowIterationVectorMap(int num3, int num4, int num6, int num7, int pixelPadding, int num5, SmallChunkMapCoordinate smallChunkMapCoordinate5)
		{
			int[] array = new int[num3 * num4];
			for (int i = pixelPadding; i <= num3 - pixelPadding; i += num5)
			{
				for (int j = pixelPadding; j <= num4 - pixelPadding; j += num5)
				{
					SmallChunkMapCoordinate smallChunkMapCoordinate4 = new SmallChunkMapCoordinate(i / num5, j / num5);
					SmallChunkMapCoordinate chunkMapCoordinate = smallChunkMapCoordinate5 + smallChunkMapCoordinate4;
					if (chunkMapCoordinate.X >= 0 && chunkMapCoordinate.Z >= 0 && chunkMapCoordinate.X <= num6 && chunkMapCoordinate.Z <= num7)
					{
						TryFindChunkResult tryFindChunkResult = watershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk);
						if ((uint)(tryFindChunkResult - 1) > 1u)
						{
							switch (watershedChunk.Type)
							{
							default:
							{
								double totalTime = watershedChunk.Profile.GetTotalTime();
								double value = Math.Min(totalTime, 800.0);
								int h = (int)Normalize(value, 90.0, 0.0, 0.0, 100.0);
								int slopeColorRBG = ColorUtil.HsvToRgb(h, 255, 255);
								PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG, num5 / 2, drawOverExistingPixel: false);
								break;
							}
							case ChunkType.OUT_OF_BOUNDS:
								break;
							}
						}
					}
				}
			}
			return array;
		}
	}

	private static double Normalize(double value, double scaleMax, double scaleMin, double valueMax, double valueMin)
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
