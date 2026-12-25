using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Water;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.DecorationPlacement;

public class GenStreamCleanupAndBedLayer : ModStdWorldGen
{
	private ICoreServerAPI api;

	private int mapheight;

	private IWorldGenBlockAccessor blockAccessor;

	private LakeBedLayerProperties lakebedLayerConfig;

	private LakeBedLayerProperties oceanbedLayerConfig;

	private long blockSeed;

	private long claySeed;

	public override double ExecuteOrder()
	{
		return 0.61;
	}

	public override bool ShouldLoad(EnumAppSide side)
	{
		return side == EnumAppSide.Server;
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		this.api = api;
		if (TerraGenConfig.DoDecorationPass)
		{
			api.Event.InitWorldGenerator(InitWorldGen, "standard");
			api.Event.ChunkColumnGeneration(OnChunkColumnGen, EnumWorldGenPass.Vegetation, "standard");
			api.Event.GetWorldgenBlockAccessor(OnWorldGenBlockAccessor);
		}
	}

	private void OnWorldGenBlockAccessor(IChunkProviderThread chunkProvider)
	{
		blockAccessor = chunkProvider.GetBlockAccessor(updateHeightmap: true);
	}

	public void InitWorldGen()
	{
		LoadGlobalConfig(api);
		BlockLayerConfig instance = BlockLayerConfig.GetInstance(api);
		lakebedLayerConfig = instance.LakeBedLayer;
		oceanbedLayerConfig = instance.OceanBedLayer;
		mapheight = api.WorldManager.MapSizeY;
		blockSeed = api.WorldManager.Seed - 12;
		claySeed = api.WorldManager.Seed + 99;
	}

	private static StreamColumnWork GetColumnWork(WatershedGeneration watershedGeneration, int chunkX, int chunkZ)
	{
		return watershedGeneration.StreamColumnHandoff?.Peek(chunkX, chunkZ);
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		WatershedsMod instance = WatershedsMod.Instance;
		if (instance == null || WatershedsConfigAccess.InstanceOrNull == null)
		{
			return;
		}
		WatershedGeneration watershedGeneration = instance.watershedGeneration;
		IWorldGenBlockAccessor worldGenBlockAccessor = blockAccessor;
		MapLayerBase climateZoneGenerator = instance.ClimateZoneGenerator;
		if (watershedGeneration == null || worldGenBlockAccessor == null || climateZoneGenerator == null)
		{
			return;
		}
		try
		{
			PlaceStreamBedForColumn(request, watershedGeneration, worldGenBlockAccessor, climateZoneGenerator, instance.CoastalGenerator);
		}
		finally
		{
			watershedGeneration.StreamColumnHandoff?.Release(request.ChunkX, request.ChunkZ);
		}
	}

	private void PlaceStreamBedForColumn(IChunkColumnGenerateRequest request, WatershedGeneration watershedGeneration, IWorldGenBlockAccessor blockAccessor, MapLayerBase climateGenerator, MapLayerBase coastalGenerator)
	{
		int chunkX = request.ChunkX;
		int chunkZ = request.ChunkZ;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / MagicNum.ChunkRegionSizeInChunks, smallChunkMapCoordinate.Z / MagicNum.ChunkRegionSizeInChunks);
		SmallWatershedChunk smallWatershedChunk = watershedGeneration.EnsureSmallChunkAtStage(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z, GenerationStage.SmallFinalPreparation);
		if (smallWatershedChunk == null)
		{
			return;
		}
		StreamColumnWork columnWork = GetColumnWork(watershedGeneration, chunkX, chunkZ);
		LCGRandom lCGRandom = new LCGRandom(blockSeed);
		lCGRandom.InitPositionSeed(chunkX, chunkZ);
		LCGRandom lCGRandom2 = new LCGRandom(claySeed);
		lCGRandom2.InitPositionSeed(chunkX, chunkZ);
		blockAccessor.BeginColumn();
		int[] topRockIdMap = request.Chunks[0].MapChunk.TopRockIdMap;
		watershedGeneration.CrossChunkWaterSpreading?.ProcessPendingSpreads(chunkX, chunkZ, blockAccessor);
		List<BlockPos> list = new List<BlockPos>();
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, api.WorldManager.RegionSize, 2, TerraGenConfig.climateMapScale, climateGenerator, "climate");
		IntDataMap2D intDataMap2D = null;
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		if (WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED && coastalGenerator != null)
		{
			int cOASTAL_EROSION_SLOPE_BLUR_RADIUS = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS;
			intDataMap2D = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, api.WorldManager.RegionSize, cOASTAL_EROSION_SLOPE_BLUR_RADIUS, TerraGenConfig.oceanMapScale, coastalGenerator, "coastal");
			int num5 = api.WorldManager.RegionSize / 32;
			float num6 = (float)intDataMap2D.InnerSize / (float)num5;
			int num7 = chunkX % num5;
			int num8 = chunkZ % num5;
			num = intDataMap2D.GetUnpaddedInt((int)((float)num7 * num6), (int)((float)num8 * num6));
			num2 = intDataMap2D.GetUnpaddedInt((int)((float)num7 * num6 + num6), (int)((float)num8 * num6));
			num3 = intDataMap2D.GetUnpaddedInt((int)((float)num7 * num6), (int)((float)num8 * num6 + num6));
			num4 = intDataMap2D.GetUnpaddedInt((int)((float)num7 * num6 + num6), (int)((float)num8 * num6 + num6));
		}
		TpCoastCorners tpCoastCorners = default;
		if (TerraPretyCoastMapBridge.Available)
		{
			int regionChunkSize = api.WorldManager.RegionSize / 32;
			tpCoastCorners = TerraPretyCoastMapBridge.GetCornersForChunk(request.Chunks[0].MapChunk.MapRegion, chunkX, chunkZ, regionChunkSize);
		}
		int num9 = api.WorldManager.RegionSize / 32;
		float num10 = (float)regionMap.InnerSize / (float)num9;
		int num11 = chunkX % num9;
		int num12 = chunkZ % num9;
		int unpaddedInt = regionMap.GetUnpaddedInt((int)((float)num11 * num10), (int)((float)num12 * num10));
		int unpaddedInt2 = regionMap.GetUnpaddedInt((int)((float)num11 * num10 + num10), (int)((float)num12 * num10));
		int unpaddedInt3 = regionMap.GetUnpaddedInt((int)((float)num11 * num10), (int)((float)num12 * num10 + num10));
		int unpaddedInt4 = regionMap.GetUnpaddedInt((int)((float)num11 * num10 + num10), (int)((float)num12 * num10 + num10));
		StreamBankBlockInfo blockInfo;
		while (columnWork != null && columnWork.BankBlocks.TryGetNextStreamBankBlock(out blockInfo))
		{
			int y = blockInfo.LocalPositionInChunk.Y;
			if (y <= 0 || y >= mapheight - 1)
			{
				continue;
			}
			int x = blockInfo.LocalPositionInChunk.X;
			int z = blockInfo.LocalPositionInChunk.Z;
			list.Add(new BlockPos(chunkX * 32 + x, y, chunkZ * 32 + z));
			int chunkY = y / 32;
			int num13 = GameMath.Mod(y, 32);
			IServerChunk serverChunk = (IServerChunk)blockAccessor.GetChunk(chunkX, chunkY, chunkZ);
			if (serverChunk == null)
			{
				serverChunk = api.WorldManager.GetChunk(chunkX, chunkY, chunkZ);
				if (serverChunk == null)
				{
					continue;
				}
			}
			serverChunk.Unpack();
			int num14 = (num13 * 32 + z) * 32 + x;
			if ((num14 < 0 || num14 >= 32768) ? true : false)
			{
				continue;
			}
			int num15 = GameMath.BiLerpRgbColor((float)x / 32f, (float)z / 32f, unpaddedInt, unpaddedInt2, unpaddedInt3, unpaddedInt4);
			float scaledAdjustedTemperatureFloat = Climate.GetScaledAdjustedTemperatureFloat((num15 >> 16) & 0xFF, y - WatershedsMod.SeaLevel);
			float rainRel = (float)Climate.GetRainFall((num15 >> 8) & 0xFF, y) / 255f;
			Block block = api.World.Blocks[serverChunk.Data.GetBlockIdUnsafe(num14)];
			if (!(blockInfo.StreamMouthFade > 0f) || block.BlockMaterial != EnumBlockMaterial.Sand)
			{
				bool flag;
				if (tpCoastCorners.Available)
				{
					float num16 = GameMath.BiLerp(tpCoastCorners.UpLeft, tpCoastCorners.UpRight, tpCoastCorners.BotLeft, tpCoastCorners.BotRight, (float)x / 32f, (float)z / 32f);
					flag = Math.Round(num16) >= 1.0;
				}
				else if (intDataMap2D != null)
				{
					float num17 = GameMath.BiLerp(num, num2, num3, num4, (float)x / 32f, (float)z / 32f);
					flag = num17 / 255f >= WatershedsConfigAccess.COASTAL_EROSION_SLOPE_SAND_THRESHOLD;
				}
				else
				{
					flag = false;
				}
				int num18 = topRockIdMap[z * 32 + x];
				if (num18 == 0)
				{
					num18 = FindMotherRockBelow(blockAccessor, chunkX, chunkZ, x, z, y);
				}
				float yRel = (float)y / (float)mapheight;
				LakeBedLayerProperties lakeBedLayerProperties = (flag ? oceanbedLayerConfig : lakebedLayerConfig);
				int suitable = lakeBedLayerProperties.GetSuitable(scaledAdjustedTemperatureFloat, rainRel, yRel, lCGRandom, num18);
				if (suitable != 0)
				{
					serverChunk.Data[num14] = suitable;
					serverChunk.MarkModified();
				}
				if (!flag)
				{
					GenerateStreambedClayDeposit(chunkX, chunkZ, x, z, y, serverChunk, chunkY, lCGRandom2);
				}
			}
		}
		if (list.Count > 0)
		{
			watershedGeneration.CrossChunkWaterSpreading?.SpreadSurfaceWaterInChunk(chunkX, chunkZ, list, blockAccessor);
		}
	}

	private static int FindMotherRockBelow(IWorldGenBlockAccessor blockAccessor, int chunkX, int chunkZ, int lx, int lz, int bedY)
	{
		int x = chunkX * 32 + lx;
		int z = chunkZ * 32 + lz;
		BlockPos blockPos = new BlockPos(x, bedY, z);
		int num = 0;
		while (num < 24 && blockPos.Y > 0)
		{
			Block block = blockAccessor.GetBlock(blockPos);
			if (block != null && block.BlockMaterial == EnumBlockMaterial.Stone)
			{
				return block.BlockId;
			}
			num++;
			blockPos.Y--;
		}
		return 0;
	}

	private void GenerateStreambedClayDeposit(int chunkX, int chunkZ, int lx, int lz, int YPos, IServerChunk chunk, int chunkY, LCGRandom clayRand)
	{
		if (!WatershedsConfigAccess.STREAMBED_CLAY_ENABLED)
		{
			return;
		}
		float sTREAMBED_CLAY_SPAWN_WEIGHT = WatershedsConfigAccess.STREAMBED_CLAY_SPAWN_WEIGHT;
		if (!(clayRand.NextFloat() < sTREAMBED_CLAY_SPAWN_WEIGHT))
		{
			return;
		}
		int max = WatershedsConfigAccess.STREAMBED_CLAY_MAX_RADIUS - WatershedsConfigAccess.STREAMBED_CLAY_MIN_RADIUS + 1;
		int num = WatershedsConfigAccess.STREAMBED_CLAY_MIN_RADIUS + clayRand.NextInt(max);
		int max2 = WatershedsConfigAccess.STREAMBED_CLAY_MAX_THICKNESS - WatershedsConfigAccess.STREAMBED_CLAY_MIN_THICKNESS + 1;
		int num2 = WatershedsConfigAccess.STREAMBED_CLAY_MIN_THICKNESS + clayRand.NextInt(max2);
		Block block = api.World.GetBlock(new AssetLocation("rawclay-blue-none"));
		if (block == null)
		{
			return;
		}
		int blockId = block.BlockId;
		for (int i = -num; i <= num; i++)
		{
			for (int j = -num; j <= num; j++)
			{
				for (int k = 0; k < num2; k++)
				{
					int num3 = lx + i;
					int num4 = lz + j;
					int num5 = YPos - k;
					if (num3 < 0 || num3 >= 32 || num4 < 0 || num4 >= 32)
					{
						continue;
					}
					double num6 = i * i + j * j;
					if (num6 > (double)(num * num))
					{
						continue;
					}
					float num7 = 1f - (float)(num6 / (double)(num * num));
					if (clayRand.NextFloat() > num7)
					{
						continue;
					}
					int num8 = num5 / 32;
					int num9 = GameMath.Mod(num5, 32);
					IServerChunk serverChunk = ((num8 == chunkY) ? chunk : api.WorldManager.GetChunk(chunkX, num8, chunkZ));
					if (serverChunk == null || num5 <= 0)
					{
						continue;
					}
					int num10 = (num9 * 32 + num4) * 32 + num3;
					if ((num10 >= 0 && num10 < 32768) || 1 == 0)
					{
						Block block2 = api.World.GetBlock(serverChunk.Data.GetBlockIdUnsafe(num10));
						EnumBlockMaterial blockMaterial = block2.BlockMaterial;
						if ((uint)(blockMaterial - 1) <= 1u)
						{
							serverChunk.Data[num10] = blockId;
							serverChunk.MarkModified();
						}
					}
				}
			}
		}
	}
}
