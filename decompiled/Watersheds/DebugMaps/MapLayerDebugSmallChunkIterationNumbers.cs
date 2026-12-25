using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.DebugMaps;

public class MapLayerDebugSmallChunkIterationNumbers(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration) : MapLayerBase(seed)
{
	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 32;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 32;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE * 5 - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(xCoord, zCoord);
		SmallChunkMapCoordinate smallChunkMapCoordinate2 = Mapping.WorldToMapChunkCoordinate(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		SmallChunkMapCoordinate smallChunkMapCoordinate3 = new SmallChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		SmallChunkMapCoordinate initialChunkCoord = smallChunkMapCoordinate3 + smallChunkMapCoordinate2;
		return GenerateChunkNumberMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoord);
	}

	private int[] GenerateChunkNumberMap(int mapSizeX, int mapSizeZ, int chunkBorderX, int chunkBorderZ, int pixelPadding, int displayStep, SmallChunkMapCoordinate initialChunkCoord)
	{
		int[] array = new int[mapSizeX * mapSizeZ];
		int color = ColorUtil.ToRgba(255, 255, 255, 255);
		int num = ColorUtil.ToRgba(50, 50, 50, 255);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = num;
		}
		for (int j = pixelPadding; j <= mapSizeX - pixelPadding; j += displayStep)
		{
			for (int k = pixelPadding; k <= mapSizeZ - pixelPadding; k += displayStep)
			{
				SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(j / displayStep, k / displayStep);
				SmallChunkMapCoordinate chunkMapCoordinate = initialChunkCoord + smallChunkMapCoordinate;
				if (chunkMapCoordinate.X >= 0 && chunkMapCoordinate.Z >= 0 && chunkMapCoordinate.X <= chunkBorderX && chunkMapCoordinate.Z <= chunkBorderZ)
				{
					TryFindChunkResult tryFindChunkResult = watershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk);
					if ((uint)(tryFindChunkResult - 1) > 1u)
					{
						string numberText = ((int)watershedChunk.LastCompletedStageGroup).ToString("D2");
						DrawNumber(array, mapSizeX, j, k, numberText, color);
					}
				}
			}
		}
		return array;
	}

	private static void DrawNumber(int[] map, int mapSizeX, int centerX, int centerZ, string numberText, int color)
	{
		bool[,][] array = new bool[10, 1][]
		{
			{ new bool[15]
			{
				true, true, true, true, false, true, true, false, true, true,
				false, true, true, true, true
			} },
			{ new bool[15]
			{
				false, true, false, true, true, false, false, true, false, false,
				true, false, true, true, true
			} },
			{ new bool[15]
			{
				true, true, true, false, false, true, true, true, true, true,
				false, false, true, true, true
			} },
			{ new bool[15]
			{
				true, true, true, false, false, true, true, true, true, false,
				false, true, true, true, true
			} },
			{ new bool[15]
			{
				true, false, true, true, false, true, true, true, true, false,
				false, true, false, false, true
			} },
			{ new bool[15]
			{
				true, true, true, true, false, false, true, true, true, false,
				false, true, true, true, true
			} },
			{ new bool[15]
			{
				true, true, true, true, false, false, true, true, true, true,
				false, true, true, true, true
			} },
			{ new bool[15]
			{
				true, true, true, false, false, true, false, false, true, false,
				false, true, false, false, true
			} },
			{ new bool[15]
			{
				true, true, true, true, false, true, true, true, true, true,
				false, true, true, true, true
			} },
			{ new bool[15]
			{
				true, true, true, true, false, true, true, true, true, false,
				false, true, true, true, true
			} }
		};
		int num = int.Parse(numberText[0].ToString());
		int num2 = int.Parse(numberText[1].ToString());
		int num3 = centerX - 4;
		int startZ = centerZ - 2;
		DrawDigit(map, mapSizeX, num3, startZ, array[num, 0], color);
		DrawDigit(map, mapSizeX, num3 + 4, startZ, array[num2, 0], color);
	}

	private static void DrawDigit(int[] map, int mapSizeX, int startX, int startZ, bool[] digitBitmap, int color)
	{
		int num = 3;
		for (int i = 0; i < 5; i++)
		{
			for (int j = 0; j < num; j++)
			{
				if (digitBitmap[i * num + j])
				{
					int num2 = startX + j;
					int num3 = startZ + i;
					if (num2 >= 0 && num2 < mapSizeX && num3 >= 0 && num3 < mapSizeX)
					{
						map[num3 * mapSizeX + num2] = color;
					}
				}
			}
		}
	}
}
