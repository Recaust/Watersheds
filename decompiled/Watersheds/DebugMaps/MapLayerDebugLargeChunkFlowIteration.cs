using System;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.DebugMaps;

public class MapLayerDebugLargeChunkFlowIteration(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration, int flowIterationStage) : MapLayerBase(seed)
{
	public readonly int flowIterationStage = flowIterationStage;

	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 32 / 2;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 32 / 2;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(xCoord, zCoord);
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z).ToLargeChunkCoordinate();
		LargeChunkMapCoordinate largeChunkMapCoordinate2 = new LargeChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		LargeChunkMapCoordinate initialChunkCoord = largeChunkMapCoordinate2 + largeChunkMapCoordinate;
		return GenerateFlowIterationVectorMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoord);
		int[] GenerateFlowIterationVectorMap(int num3, int num4, int num7, int num8, int pixelPadding, int num6, LargeChunkMapCoordinate largeChunkMapCoordinate4)
		{
			int[] array = new int[num3 * num4];
			int num5 = 170;
			int slopeColorRBG = ColorUtil.ColorFromRgba(121, 0, 2, 255);
			int slopeColorRBG2 = ColorUtil.ColorFromRgba(200, 100, 50, 255);
			for (int i = pixelPadding; i <= num3 - pixelPadding; i += num6)
			{
				for (int j = pixelPadding; j <= num4 - pixelPadding; j += num6)
				{
					LargeChunkMapCoordinate largeChunkMapCoordinate3 = new LargeChunkMapCoordinate(i / num6, j / num6);
					LargeChunkMapCoordinate chunkMapCoordinate = largeChunkMapCoordinate4 + largeChunkMapCoordinate3;
					if (chunkMapCoordinate.X >= 0 && chunkMapCoordinate.Z >= 0 && chunkMapCoordinate.X <= num7 && chunkMapCoordinate.Z <= num8)
					{
						TryFindChunkResult tryFindChunkResult = watershedGeneration.TryFindLargeChunkWithCoordinates(chunkMapCoordinate, out var largeChunk);
						if ((uint)(tryFindChunkResult - 1) > 1u)
						{
							switch (largeChunk.Type)
							{
							case ChunkType.DRAIN:
								PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG, num6 / 2, drawOverExistingPixel: false);
								break;
							case ChunkType.RIVER_DRAIN:
								PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG2, num6 / 2, drawOverExistingPixel: false);
								break;
							default:
								if (largeChunk.WaterFlowData != null && largeChunk.WaterFlowData.FlowStageCount != 0)
								{
									largeChunk.WaterFlowData.TryGetFlowStage(flowIterationStage, out var stage);
									Slope slope = stage?.Slope;
									if (!(stage == null))
									{
										double magnitude = stage.Magnitude;
										double value = FlowMagnitudeDamping(magnitude);
										int num9 = slope.Height;
										int h;
										if (num9 <= WatershedsMod.SeaLevel)
										{
											h = num5;
										}
										else
										{
											double scaleMax = 0.0;
											double scaleMin = 85.0;
											double num10 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
											double num11 = WatershedsMod.SeaLevel;
											if ((double)num9 > num10)
											{
												num9 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
											}
											if ((double)num9 < num11)
											{
												num9 = WatershedsMod.SeaLevel;
											}
											h = (int)Normalize(num9, scaleMax, scaleMin, num10, num11);
										}
										int num12 = ColorUtil.HsvToRgb(h, 255, 255);
										if (i < num3 && j < num4)
										{
											array[j * num3 + i] = num12;
										}
										double num13 = Math.PI * slope.DegreesAngle / 180.0;
										int num14 = -(int)(slope.Magnitude * Math.Cos(num13) * 10.0);
										int num15 = -(int)(slope.Magnitude * Math.Sin(num13) * 10.0);
										double scaleMax2 = 10.0;
										double scaleMin2 = 0.0;
										double valueMax = 1000.0;
										double valueMin = 0.0;
										int strokeSize = (int)Normalize(value, scaleMax2, scaleMin2, valueMax, valueMin);
										PlotLine(array, num3, i, j, i + num14, j + num15, num12, strokeSize, drawOverExistingPixel: true);
										PlotLine(array, num3, i, j, i + num14, j + num15, 0, 1, drawOverExistingPixel: true);
										PlotLine(array, num3, i, j, i + num14, j + num15, num12, 0, drawOverExistingPixel: true);
									}
								}
								break;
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

	private static double FlowMagnitudeDamping(double flowToDampen)
	{
		double y = 0.4;
		double x = 1000.0;
		double num = 1000.0;
		return Math.Pow(flowToDampen, y) / Math.Pow(x, y) * num;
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
