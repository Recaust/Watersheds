using System;
using System.Collections.Generic;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.DebugMaps;

public class MapLayerDebugLargeChunkStreamPathingIteration(long seed, ICoreServerAPI api, WatershedGeneration watershedGeneration, int streamPathingIterationStage, bool drawFinalStreamPathInstead) : MapLayerBase(seed)
{
	public class PlotLineParams
	{
		public required int[] Map { get; set; }

		public required int SizeX { get; set; }

		public required int X0 { get; set; }

		public required int Y0 { get; set; }

		public required int X1 { get; set; }

		public required int Y1 { get; set; }

		public required int SlopeColorRGB { get; set; }

		public required int StrokeSize { get; set; }

		public required bool DrawOverExistingPixel { get; set; }
	}

	public readonly int streamPathingIterationStage = streamPathingIterationStage;

	public override int[] GenLayer(int xCoord, int zCoord, int mapSizeX, int mapSizeZ)
	{
		int chunkBorderX = api.WorldManager.MapSizeX / 64;
		int chunkBorderZ = api.WorldManager.MapSizeZ / 64;
		int num = WatershedsConfigAccess.DEBUG_MAP_VECTOR_GRID_SIZE - 1;
		int num2 = mapSizeX / num / 2;
		int displayStep = (mapSizeX - num2 * 2) / num;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(xCoord, zCoord);
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z).ToLargeChunkCoordinate();
		LargeChunkMapCoordinate largeChunkMapCoordinate2 = new LargeChunkMapCoordinate(-(int)Math.Round((double)num / 2.0), -(int)Math.Round((double)num / 2.0));
		LargeChunkMapCoordinate initialChunkCoord = new LargeChunkMapCoordinate(largeChunkMapCoordinate2.X + largeChunkMapCoordinate.X, largeChunkMapCoordinate2.Z + largeChunkMapCoordinate.Z);
		return GenerateStreamPathingIterationVectorMap(mapSizeX, mapSizeZ, chunkBorderX, chunkBorderZ, num2, displayStep, initialChunkCoord);
		int[] GenerateStreamPathingIterationVectorMap(int num3, int num4, int num9, int num10, int pixelPadding, int num8, LargeChunkMapCoordinate largeChunkMapCoordinate4)
		{
			int[] array = new int[num3 * num4];
			int num5 = 170;
			int slopeColorRBG = ColorUtil.ColorFromRgba(121, 0, 2, 255);
			int slopeColorRBG2 = ColorUtil.ColorFromRgba(200, 100, 50, 255);
			int num6 = ColorUtil.ColorFromRgba(255, 180, 0, 255);
			int num7 = ColorUtil.ColorFromRgba(180, 0, 100, 255);
			int slopeColorRBG3 = ColorUtil.ColorFromRgba(235, 206, 160, 255);
			Queue<PlotLineParams> queue = new Queue<PlotLineParams>();
			for (int i = pixelPadding; i <= num3 - pixelPadding; i += num8)
			{
				for (int j = pixelPadding; j <= num4 - pixelPadding; j += num8)
				{
					LargeChunkMapCoordinate largeChunkMapCoordinate3 = new LargeChunkMapCoordinate(i / num8, j / num8);
					LargeChunkMapCoordinate coordinate = new LargeChunkMapCoordinate(largeChunkMapCoordinate4.X + largeChunkMapCoordinate3.X, largeChunkMapCoordinate4.Z + largeChunkMapCoordinate3.Z);
					if (coordinate.X >= 0 && coordinate.Z >= 0 && coordinate.X <= num9 && coordinate.Z <= num10)
					{
						LargeWatershedChunk largeWatershedChunk = watershedGeneration.EnsureLargeChunkAtStage(coordinate.X, coordinate.Z, GenerationStage.LargeWaterFlow);
						if (largeWatershedChunk != null)
						{
							switch (largeWatershedChunk.Type)
							{
							case ChunkType.DRAIN:
								PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG, num8 / 2, drawOverExistingPixel: false);
								break;
							case ChunkType.RIVER_DRAIN:
								PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG2, num8 / 2, drawOverExistingPixel: false);
								break;
							default:
							{
								MassiveChunkMapCoordinate coordinate2 = coordinate.ToMassiveChunkCoordinate();
								MassiveWatershedChunk massiveWatershedChunk = watershedGeneration.EnsureMassiveChunkAtStage(coordinate2.X, coordinate2.Z, GenerationStage.MassiveFinalPreparation);
								if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk.Value != null)
								{
									foreach (MassiveChunkMapCoordinate item in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
									{
										StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = watershedGeneration.chunkStorage.GetMassiveStreamSystem(item);
										if (massiveStreamSystem != null && massiveStreamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate2))
										{
											PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG3, num8 / 2, drawOverExistingPixel: true);
											break;
										}
									}
								}
								if (largeWatershedChunk.LargeMainStreamPathingData != null)
								{
									largeWatershedChunk.LargeMainStreamPathingData.TryGetStreams(streamPathingIterationStage, out var streamsDrainCoordinates);
									LargeChunkMapCoordinate? largeChunkMapCoordinate5 = null;
									bool flag = false;
									foreach (LargeChunkMapCoordinate item2 in largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value)
									{
										StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = watershedGeneration.chunkStorage.GetLargeStreamSystem(item2);
										if (largeStreamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate))
										{
											flag = true;
											largeChunkMapCoordinate5 = largeStreamSystem.DrainCoordinate;
											break;
										}
									}
									if ((drawFinalStreamPathInstead && largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value != null) & flag)
									{
										int slopeColorRGB = num6;
										queue.Enqueue(new PlotLineParams
										{
											Map = array,
											SizeX = num3,
											X0 = i,
											Y0 = j,
											X1 = i + 1,
											Y1 = j + 1,
											SlopeColorRGB = slopeColorRGB,
											StrokeSize = num8 / 2,
											DrawOverExistingPixel = true
										});
										int slopeColorRGB2 = GenerateColor(largeChunkMapCoordinate5.Value.X, largeChunkMapCoordinate5.Value.Z);
										queue.Enqueue(new PlotLineParams
										{
											Map = array,
											SizeX = num3,
											X0 = i,
											Y0 = j,
											X1 = i + 1,
											Y1 = j + 1,
											SlopeColorRGB = slopeColorRGB2,
											StrokeSize = num8 / 8,
											DrawOverExistingPixel = true
										});
									}
									else if (streamsDrainCoordinates != null && streamsDrainCoordinates.Count != 0)
									{
										int slopeColorRBG4 = num7;
										PlotLine(array, num3, i, j, i + 1, j + 1, slopeColorRBG4, num8 / 2, drawOverExistingPixel: true);
									}
								}
								if (largeWatershedChunk.WaterFlowData != null && largeWatershedChunk.WaterFlowData.FlowStageCount > 0)
								{
									WaterFlowCommon.FlowStage currentLastFlowStage = largeWatershedChunk.WaterFlowData.CurrentLastFlowStage;
									if (currentLastFlowStage != null)
									{
										Slope slope = currentLastFlowStage.Slope;
										double magnitude = currentLastFlowStage.Magnitude;
										double value = FlowMagnitudeDamping(magnitude);
										int num11 = slope.Height;
										int h;
										if (num11 <= WatershedsMod.SeaLevel)
										{
											h = num5;
										}
										else
										{
											double scaleMax = 0.0;
											double scaleMin = 85.0;
											double num12 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
											double num13 = WatershedsMod.SeaLevel;
											if ((double)num11 > num12)
											{
												num11 = api.WorldManager.MapSizeY - api.WorldManager.MapSizeY / 3;
											}
											if ((double)num11 < num13)
											{
												num11 = WatershedsMod.SeaLevel;
											}
											h = (int)Normalize(num11, scaleMax, scaleMin, num12, num13);
										}
										int num14 = ColorUtil.HsvToRgb(h, 255, 255);
										if (i < num3 && j < num4)
										{
											array[j * num3 + i] = num14;
										}
										double num15 = Math.PI * slope.DegreesAngle / 180.0;
										int num16 = -(int)(slope.Magnitude * Math.Cos(num15) * 10.0);
										int num17 = -(int)(slope.Magnitude * Math.Sin(num15) * 10.0);
										double scaleMax2 = 10.0;
										double scaleMin2 = 0.0;
										double valueMax = 1000.0;
										double valueMin = 0.0;
										int strokeSize = (int)Normalize(value, scaleMax2, scaleMin2, valueMax, valueMin);
										PlotLine(array, num3, i, j, i + num16, j + num17, num14, strokeSize, drawOverExistingPixel: true);
										PlotLine(array, num3, i, j, i + num16, j + num17, 0, 1, drawOverExistingPixel: true);
										PlotLine(array, num3, i, j, i + num16, j + num17, num14, 0, drawOverExistingPixel: true);
									}
								}
								break;
							}
							case ChunkType.OUT_OF_BOUNDS:
								break;
							}
						}
					}
				}
			}
			foreach (PlotLineParams item3 in queue)
			{
				PlotLine(item3.Map, item3.SizeX, item3.X0, item3.Y0, item3.X1, item3.Y1, item3.SlopeColorRGB, item3.StrokeSize, item3.DrawOverExistingPixel);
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

	public static int GenerateColor(int seed1, int seed2)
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
}
