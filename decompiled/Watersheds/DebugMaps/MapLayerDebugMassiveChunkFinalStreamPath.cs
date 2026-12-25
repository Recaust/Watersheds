using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.DebugMaps;

public class MapLayerDebugMassiveChunkFinalStreamPath(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration) : MapLayerBase(seed)
{
	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int num = api.WorldManager.MapSizeX / 128;
		int num2 = api.WorldManager.MapSizeZ / 128;
		int num3 = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num4 = mapSizeX / num3 / 2;
		int num5 = (mapSizeX - num4 * 2) / num3;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(xCoord, zCoord);
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		MassiveChunkMapCoordinate massiveChunkMapCoordinate2 = new MassiveChunkMapCoordinate(-(int)Math.Round((double)num3 / 2.0), -(int)Math.Round((double)num3 / 2.0));
		MassiveChunkMapCoordinate massiveChunkMapCoordinate3 = new MassiveChunkMapCoordinate(massiveChunkMapCoordinate2.X + massiveChunkMapCoordinate.X, massiveChunkMapCoordinate2.Z + massiveChunkMapCoordinate.Z);
		int[] array = new int[mapSizeX * mapSizeZ];
		int num6 = ColorUtil.ColorFromRgba(121, 0, 2, 255);
		int num7 = ColorUtil.ColorFromRgba(80, 80, 80, 255);
		int halfSize = num5 / 2;
		int halfSize2 = Math.Max(1, num5 / 5);
		for (int i = num4; i <= mapSizeX - num4; i += num5)
		{
			for (int j = num4; j <= mapSizeZ - num4; j += num5)
			{
				MassiveChunkMapCoordinate massiveChunkMapCoordinate4 = new MassiveChunkMapCoordinate(i / num5, j / num5);
				MassiveChunkMapCoordinate coordinate = new MassiveChunkMapCoordinate(massiveChunkMapCoordinate3.X + massiveChunkMapCoordinate4.X, massiveChunkMapCoordinate3.Z + massiveChunkMapCoordinate4.Z);
				if (coordinate.X < 0 || coordinate.Z < 0 || coordinate.X > num || coordinate.Z > num2)
				{
					continue;
				}
				MassiveWatershedChunk massiveWatershedChunk = watershedGeneration.EnsureMassiveChunkAtStage(coordinate.X, coordinate.Z, GenerationStage.MassiveFinalPreparation);
				if (massiveWatershedChunk == null || massiveWatershedChunk.Type == ChunkType.OUT_OF_BOUNDS)
				{
					continue;
				}
				if (massiveWatershedChunk.Type.IsDrainType())
				{
					int color = (massiveWatershedChunk.IsOceanDrain ? num6 : num7);
					PlotSquare(array, mapSizeX, mapSizeZ, i, j, halfSize, color);
					continue;
				}
				bool flag = false;
				if (massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value != null)
				{
					foreach (MassiveChunkMapCoordinate item in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
					{
						StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = watershedGeneration.chunkStorage.GetMassiveStreamSystem(item);
						if (massiveStreamSystem != null && massiveStreamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate))
						{
							int color2 = GenerateColor(item.X, item.Z);
							PlotSquare(array, mapSizeX, mapSizeZ, i, j, halfSize, color2);
							flag = true;
							break;
						}
					}
				}
				if (!flag)
				{
					int color3 = MedianHeightToColor(massiveWatershedChunk);
					PlotSquare(array, mapSizeX, mapSizeZ, i, j, halfSize2, color3);
				}
			}
		}
		return array;
	}

	private int MedianHeightToColor(MassiveWatershedChunk watershedChunk)
	{
		int num = watershedChunk.TerrainSampleStage?.Slope.Height ?? WatershedsMod.SeaLevel;
		int h;
		if (num <= WatershedsMod.SeaLevel)
		{
			h = 170;
		}
		else
		{
			double scaleMax = 0.0;
			double scaleMin = 85.0;
			double num2 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
			double num3 = WatershedsMod.SeaLevel;
			if ((double)num > num2)
			{
				num = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
			}
			if ((double)num < num3)
			{
				num = WatershedsMod.SeaLevel;
			}
			h = (int)Normalize(num, scaleMax, scaleMin, num2, num3);
		}
		return ColorUtil.HsvToRgb(h, 255, 255);
	}

	private static double Normalize(double value, double scaleMax, double scaleMin, double valueMax, double valueMin)
	{
		double num = valueMax - valueMin;
		double num2 = scaleMax - scaleMin;
		return num2 * (value - valueMin) / num + scaleMin;
	}

	private static int GenerateColor(int seed1, int seed2)
	{
		uint num = (uint)(seed1 * 1103515245 + 12345);
		uint num2 = (uint)(seed2 * 1103515245 + 12345);
		num = num ^ (num << 13) ^ (num >> 17) ^ (num << 5);
		num2 = num2 ^ (num2 << 13) ^ (num2 >> 17) ^ (num2 << 5);
		int b = (int)(num % 256);
		int g = (int)(num2 % 256);
		int r = (int)((num ^ num2) % 256);
		return ColorUtil.ColorFromRgba(r, g, b, 255);
	}

	private static void PlotSquare(int[] map, int sizeX, int sizeZ, int centerX, int centerZ, int halfSize, int color)
	{
		for (int i = -halfSize; i <= halfSize; i++)
		{
			int num = centerX + i;
			if (num < 0 || num >= sizeX)
			{
				continue;
			}
			for (int j = -halfSize; j <= halfSize; j++)
			{
				int num2 = centerZ + j;
				if (num2 >= 0 && num2 < sizeZ)
				{
					map[num2 * sizeX + num] = color;
				}
			}
		}
	}
}
