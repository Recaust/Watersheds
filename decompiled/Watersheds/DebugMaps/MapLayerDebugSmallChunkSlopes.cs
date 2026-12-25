using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

namespace Watersheds.DebugMaps;

public class MapLayerDebugSmallChunkSlopes(long seed, ICoreServerAPI api, GenTerraSampler terrainSampler) : MapLayerBase(seed)
{
	private readonly ICoreServerAPI api = api;

	private readonly GenTerraSampler terrainSampler = terrainSampler;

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
		return GenerateSlopeVectorMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoord);
	}

	private int[] GenerateSlopeVectorMap(int mapSizeX, int mapSizeZ, int chunkBorderX, int chunkBorderZ, int pixelPadding, int displayStep, SmallChunkMapCoordinate initialChunkCoord)
	{
		int[] array = new int[mapSizeX * mapSizeZ];
		for (int i = pixelPadding; i <= mapSizeX - pixelPadding; i += displayStep)
		{
			for (int j = pixelPadding; j <= mapSizeZ - pixelPadding; j += displayStep)
			{
				SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(i / displayStep, j / displayStep);
				SmallChunkMapCoordinate chunkCoordinate = initialChunkCoord + smallChunkMapCoordinate;
				if (chunkCoordinate.X < 0 || chunkCoordinate.Z < 0 || chunkCoordinate.X > chunkBorderX || chunkCoordinate.Z > chunkBorderZ)
				{
					continue;
				}
				RawSlopeGenerationResult? rawSlopeGenerationResult = SmallSlopeSampleStage.TryGenerateRawChunkSlope(chunkCoordinate, terrainSampler);
				if (!rawSlopeGenerationResult.HasValue)
				{
					continue;
				}
				Slope chunkSlope = rawSlopeGenerationResult.Value.ChunkSlope;
				double num = 0.0;
				double num2 = 85.0;
				double num3 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
				double num4 = WatershedsMod.SeaLevel;
				int num5 = chunkSlope.Height;
				int h;
				if (num5 <= WatershedsMod.SeaLevel)
				{
					h = 170;
				}
				else
				{
					if ((double)num5 > num3)
					{
						num5 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
					}
					if ((double)num5 < num4)
					{
						num5 = WatershedsMod.SeaLevel;
					}
					double num6 = num3 - num4;
					double num7 = num - num2;
					double num8 = num7 * ((double)num5 - num4) / num6 + num2;
					h = (int)num8;
				}
				int num9 = ColorUtil.HsvToRgb(h, 255, 255);
				if (i < mapSizeX && j < mapSizeZ)
				{
					array[j * mapSizeX + i] = num9;
				}
				double num10 = Math.PI * chunkSlope.DegreesAngle / 180.0;
				int num11 = -(int)(chunkSlope.Magnitude * Math.Cos(num10) * 10.0);
				int num12 = -(int)(chunkSlope.Magnitude * Math.Sin(num10) * 10.0);
				PlotLine(array, mapSizeX, i, j, i + num11, j + num12, num9);
			}
		}
		return array;
	}

	private static void PlotLine(int[] map, int sizeX, int x0, int y0, int x1, int y1, int slopeColorRBG)
	{
		int num = Math.Abs(x1 - x0);
		int num2 = ((x0 < x1) ? 1 : (-1));
		int num3 = -Math.Abs(y1 - y0);
		int num4 = ((y0 < y1) ? 1 : (-1));
		int num5 = num + num3;
		while (true)
		{
			if (x0 >= 0 && x0 < sizeX && y0 >= 0 && y0 < sizeX)
			{
				map[y0 * sizeX + x0] = slopeColorRBG;
			}
			if (x0 != x1 || y0 != y1)
			{
				int num6 = 2 * num5;
				if (num6 >= num3)
				{
					num5 += num3;
					x0 += num2;
				}
				if (num6 <= num)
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
