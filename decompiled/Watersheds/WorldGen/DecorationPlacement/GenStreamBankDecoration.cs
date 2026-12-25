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
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.DecorationPlacement;

public class GenStreamBankDecoration : ModStdWorldGen
{
	private class PlantType
	{
		public string Name { get; set; }

		public int BlockId { get; set; }

		public float MinTemp { get; set; }

		public float MaxTemp { get; set; }

		public float MinRain { get; set; }

		public float MaxRain { get; set; }

		public float Weight { get; set; }

		public bool Enabled { get; set; }

		public int MinPatchSize { get; set; }

		public int MaxPatchSize { get; set; }

		public int PatchSpreadRadius { get; set; }

		public int MaxUnderwaterDepth { get; set; }

		public int RealmMask { get; set; }
	}

	private class DebrisType
	{
		public string Name { get; set; }

		public int[] BlockIds { get; set; }

		public float Weight { get; set; }

		public bool Enabled { get; set; }

		public int MinPatchSize { get; set; }

		public int MaxPatchSize { get; set; }

		public int PatchSpreadRadius { get; set; }

		public float MinTemp { get; set; }

		public float MaxTemp { get; set; }

		public float MinRain { get; set; }

		public float MaxRain { get; set; }
	}

	private struct StrongestStreamAlphas
	{
		public float BedAlpha;

		public float BankAlpha;

		public float ValleyAlpha;

		public WorldMapCoordinate? NearestStreamPoint;

		public void Fold(StreamMapSample sample)
		{
			if (sample.bedAlpha > BedAlpha)
			{
				BedAlpha = sample.bedAlpha;
			}
			if (sample.bankAlpha > BankAlpha)
			{
				BankAlpha = sample.bankAlpha;
				if (sample.nearestPointOnCurveLine.HasValue)
				{
					NearestStreamPoint = sample.nearestPointOnCurveLine.Value;
				}
			}
			if (sample.valleyAlpha > ValleyAlpha)
			{
				ValleyAlpha = sample.valleyAlpha;
			}
		}
	}

	private ICoreServerAPI api;

	private LCGRandom rand;

	private IWorldGenBlockAccessor blockAccessor;

	private readonly Dictionary<string, PlantType> plantTypes = new Dictionary<string, PlantType>();

	private readonly Dictionary<string, DebrisType> debrisTypes = new Dictionary<string, DebrisType>();

	private readonly HashSet<BlockPos> placedVegetation = new HashSet<BlockPos>();

	public override double ExecuteOrder()
	{
		return 0.65;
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
		rand = new LCGRandom(api.WorldManager.Seed + 42);
		CacheWaterPlantBlockIds();
		CacheDebrisBlockIds();
	}

	private void CacheWaterPlantBlockIds()
	{
		Block block = api.World.GetBlock(new AssetLocation("tallplant-coopersreed-land-normal-free"));
		if (block != null)
		{
			plantTypes["cattail"] = new PlantType
			{
				Name = "cattail",
				BlockId = block.BlockId,
				MinTemp = WatershedsConfigAccess.STREAMBANK_CATTAILS_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_CATTAILS_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_CATTAILS_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_CATTAILS_MAX_RAIN,
				Weight = WatershedsConfigAccess.STREAMBANK_CATTAILS_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_CATTAILS_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_CATTAILS_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_CATTAILS_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_CATTAILS_PATCH_SPREAD_RADIUS,
				MaxUnderwaterDepth = WatershedsConfigAccess.STREAMBANK_CATTAILS_MAX_UNDERWATER_DEPTH,
				RealmMask = BiomesCompatibility.GetBlockRealmMask(block.Code.Path)
			};
		}
		Block block2 = api.World.GetBlock(new AssetLocation("tallplant-papyrus-land-normal-free"));
		if (block2 != null)
		{
			plantTypes["papyrus"] = new PlantType
			{
				Name = "papyrus",
				BlockId = block2.BlockId,
				MinTemp = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MAX_RAIN,
				Weight = WatershedsConfigAccess.STREAMBANK_PAPYRUS_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_PAPYRUS_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_PAPYRUS_PATCH_SPREAD_RADIUS,
				MaxUnderwaterDepth = WatershedsConfigAccess.STREAMBANK_PAPYRUS_MAX_UNDERWATER_DEPTH,
				RealmMask = BiomesCompatibility.GetBlockRealmMask(block2.Code.Path)
			};
		}
		Block block3 = api.World.GetBlock(new AssetLocation("tallplant-tule-land-normal-free"));
		if (block3 != null)
		{
			plantTypes["tule"] = new PlantType
			{
				Name = "tule",
				BlockId = block3.BlockId,
				MinTemp = WatershedsConfigAccess.STREAMBANK_TULE_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_TULE_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_TULE_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_TULE_MAX_RAIN,
				Weight = WatershedsConfigAccess.STREAMBANK_TULE_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_TULE_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_TULE_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_TULE_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_TULE_PATCH_SPREAD_RADIUS,
				MaxUnderwaterDepth = WatershedsConfigAccess.STREAMBANK_TULE_MAX_UNDERWATER_DEPTH,
				RealmMask = BiomesCompatibility.GetBlockRealmMask(block3.Code.Path)
			};
		}
		Block block4 = api.World.GetBlock(new AssetLocation("tallplant-brownsedge-land-normal-free"));
		if (block4 != null)
		{
			plantTypes["brownsedge"] = new PlantType
			{
				Name = "brownsedge",
				BlockId = block4.BlockId,
				MinTemp = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MAX_RAIN,
				Weight = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_PATCH_SPREAD_RADIUS,
				MaxUnderwaterDepth = WatershedsConfigAccess.STREAMBANK_BROWNSEDGE_MAX_UNDERWATER_DEPTH,
				RealmMask = BiomesCompatibility.GetBlockRealmMask(block4.Code.Path)
			};
		}
	}

	private void CacheDebrisBlockIds()
	{
		List<int> list = new List<int>();
		string[] array = new string[4] { "flotsam-driftwood-1", "flotsam-driftwood-2", "flotsam-driftwood-3", "flotsam-driftwood-4" };
		string[] array2 = array;
		foreach (string domainAndPath in array2)
		{
			Block block = api.World.GetBlock(new AssetLocation(domainAndPath));
			if (block != null)
			{
				list.Add(block.BlockId);
			}
		}
		if (list.Count > 0)
		{
			debrisTypes["driftwood"] = new DebrisType
			{
				Name = "driftwood",
				BlockIds = list.ToArray(),
				Weight = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_DRIFTWOOD_MAX_RAIN
			};
		}
		List<int> list2 = new List<int>();
		string[] array3 = new string[3] { "rottenlog-east", "rottenlog-mid", "rottenlog-west" };
		string[] array4 = array3;
		foreach (string domainAndPath2 in array4)
		{
			Block block2 = api.World.GetBlock(new AssetLocation(domainAndPath2));
			if (block2 != null)
			{
				list2.Add(block2.BlockId);
			}
		}
		if (list2.Count > 0)
		{
			debrisTypes["rottenlog"] = new DebrisType
			{
				Name = "rottenlog",
				BlockIds = list2.ToArray(),
				Weight = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBANK_ROTTENLOG_MAX_RAIN
			};
		}
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		WatershedsMod instance = WatershedsMod.Instance;
		if (instance == null || WatershedsConfigAccess.InstanceOrNull == null || !WatershedsConfigAccess.STREAMBANK_VEGETATION_ENABLED)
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
		int chunkX = request.ChunkX;
		int chunkZ = request.ChunkZ;
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / MagicNum.ChunkRegionSizeInChunks, smallChunkMapCoordinate.Z / MagicNum.ChunkRegionSizeInChunks);
		SmallWatershedChunk smallWatershedChunk = watershedGeneration.EnsureSmallChunkToCeiling(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		LargeChunkMapCoordinate largeChunkMapCoordinate = smallChunkMapCoordinate.ToLargeChunkCoordinate();
		LargeWatershedChunk largeWatershedChunk = watershedGeneration.EnsureLargeChunkToCeiling(largeChunkMapCoordinate.X, largeChunkMapCoordinate.Z);
		MassiveWatershedChunk massiveWatershedChunk = null;
		if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			MassiveChunkMapCoordinate massiveChunkMapCoordinate = largeChunkMapCoordinate.ToMassiveChunkCoordinate();
			massiveWatershedChunk = watershedGeneration.EnsureMassiveChunkToCeiling(massiveChunkMapCoordinate.X, massiveChunkMapCoordinate.Z);
		}
		bool flag = smallWatershedChunk != null && smallWatershedChunk.StreamsInfluencingThisChunk?.Value?.Count > 0;
		bool flag2 = largeWatershedChunk != null && largeWatershedChunk.LargeStreamsInfluencingThisChunk?.Value?.Count > 0;
		bool flag3 = massiveWatershedChunk != null && massiveWatershedChunk.MassiveStreamsInfluencingThisChunk?.Value?.Count > 0;
		if (!(flag | flag2 | flag3))
		{
			return;
		}
		worldGenBlockAccessor.BeginColumn();
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, api.WorldManager.RegionSize, 2, TerraGenConfig.climateMapScale, climateZoneGenerator, "climate");
		placedVegetation.Clear();
		rand.InitPositionSeed(chunkX, chunkZ);
		ushort[] array = request.Chunks[0]?.MapChunk?.WorldGenTerrainHeightMap;
		if (array == null)
		{
			return;
		}
		int chunkRealmMask = BiomesCompatibility.GetChunkRealmMask(request.Chunks[0]?.MapChunk);
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				int num = chunkX * 32 + i;
				int num2 = chunkZ * 32 + j;
				var (num3, num4, num5, worldMapCoordinate) = GetStreamAlphas(num, num2, smallWatershedChunk, largeWatershedChunk, massiveWatershedChunk, watershedGeneration);
				if ((!(num4 > 0.1f) && !(num5 > 0.75f)) || !(num3 < 0.4f))
				{
					continue;
				}
				int num6 = array[j * 32 + i];
				if (worldMapCoordinate.HasValue)
				{
					int waterHeightAtNearestStreamPoint = GetWaterHeightAtNearestStreamPoint(worldMapCoordinate.Value);
					if (waterHeightAtNearestStreamPoint != int.MaxValue)
					{
						int num7 = waterHeightAtNearestStreamPoint + WatershedsConfigAccess.STREAMBANK_VEGETATION_MAX_HEIGHT_ABOVE_WATER;
						if (num6 > num7)
						{
							continue;
						}
					}
				}
				int num8 = api.WorldManager.RegionSize / 32;
				float num9 = (float)regionMap.InnerSize / (float)num8;
				int num10 = chunkX % num8;
				int num11 = chunkZ % num8;
				int unpaddedColorLerped = regionMap.GetUnpaddedColorLerped((float)num10 * num9 + num9 * (float)i / 32f, (float)num11 * num9 + num9 * (float)j / 32f);
				float scaledAdjustedTemperatureFloat = Climate.GetScaledAdjustedTemperatureFloat((unpaddedColorLerped >> 16) & 0xFF, num6 - WatershedsMod.SeaLevel);
				float rainRel = (float)Climate.GetRainFall((unpaddedColorLerped >> 8) & 0xFF, num6) / 255f;
				bool flag4 = num4 > 0.1f && num3 < 0.4f;
				bool canSpawnDryPlants = num5 > 0.75f && num3 < 0.4f;
				int waterHeight = ((!worldMapCoordinate.HasValue) ? int.MaxValue : GetWaterHeightAtNearestStreamPoint(worldMapCoordinate.Value));
				GenerateVegetationPatches(num, num6, num2, scaledAdjustedTemperatureFloat, rainRel, flag4, canSpawnDryPlants, num5, waterHeight, chunkRealmMask);
				if (flag4)
				{
					GenerateDebrisPatches(num, num6, num2, scaledAdjustedTemperatureFloat, rainRel, waterHeight);
				}
			}
		}
	}

	private static void FoldStreamAlphaSample<TCoordinate>(StreamMap<TCoordinate> streamMap, WorldMapCoordinate worldCoordinate, ref StrongestStreamAlphas alphas) where TCoordinate : IChunkCoordinate
	{
		if (streamMap != null)
		{
			PixelMapCoordinate? pixelMapCoordinate = streamMap.coordinateTransformer.WorldToPixelCoordinate(worldCoordinate);
			if (pixelMapCoordinate.HasValue)
			{
				alphas.Fold(streamMap.SampleAtPoint(pixelMapCoordinate.Value));
			}
		}
	}

	private static (float bedAlpha, float bankAlpha, float valleyAlpha, WorldMapCoordinate? nearestStreamPoint) GetStreamAlphas(int worldX, int worldZ, SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk, WatershedGeneration watershedGeneration)
	{
		StrongestStreamAlphas alphas = default;
		WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(worldX, worldZ);
		if (watershedChunk?.StreamsInfluencingThisChunk?.Value != null)
		{
			foreach (SmallChunkMapCoordinate item in watershedChunk.StreamsInfluencingThisChunk.Value)
			{
				SmallStreamMap streamMap = watershedGeneration.chunkStorage.TryGetCachedStreamMap(item);
				FoldStreamAlphaSample(streamMap, worldCoordinate, ref alphas);
			}
		}
		if (largeWatershedChunk?.LargeStreamsInfluencingThisChunk?.Value != null)
		{
			foreach (LargeChunkMapCoordinate item2 in largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value)
			{
				StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = watershedGeneration.chunkStorage.GetLargeStreamSystem(item2);
				if (largeStreamSystem == null || largeStreamSystem.Validation.Status == StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					LargeStreamMap result = watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: item2.X, Z: item2.Z)).Result;
					FoldStreamAlphaSample(result, worldCoordinate, ref alphas);
				}
			}
		}
		if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk?.Value != null)
		{
			foreach (MassiveChunkMapCoordinate item3 in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
			{
				StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = watershedGeneration.chunkStorage.GetMassiveStreamSystem(item3);
				if (massiveStreamSystem == null || massiveStreamSystem.Validation.Status == StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					MassiveStreamMap result2 = watershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync((X: item3.X, Z: item3.Z)).Result;
					FoldStreamAlphaSample(result2, worldCoordinate, ref alphas);
				}
			}
		}
		return (bedAlpha: alphas.BedAlpha, bankAlpha: alphas.BankAlpha, valleyAlpha: alphas.ValleyAlpha, nearestStreamPoint: alphas.NearestStreamPoint);
	}

	private int GetWaterHeightAtNearestStreamPoint(WorldMapCoordinate nearestStreamPoint)
	{
		int chunkX = nearestStreamPoint.X >> 5;
		int chunkZ = nearestStreamPoint.Z >> 5;
		int num = nearestStreamPoint.X & 0x1F;
		int num2 = nearestStreamPoint.Z & 0x1F;
		ushort[] array = ((IServerChunk)blockAccessor.GetChunk(chunkX, 0, chunkZ))?.MapChunk?.RainHeightMap;
		if (array == null)
		{
			return int.MaxValue;
		}
		int num3 = num2 * 32 + num;
		return array[num3];
	}

	private void GenerateVegetationPatches(int centerX, int centerY, int centerZ, float temp, float rainRel, bool canSpawnWaterPlants, bool canSpawnDryPlants, float valleyAlpha, int waterHeight, int chunkRealmMask)
	{
		List<PlantType> validPlantTypes = GetValidPlantTypes(temp, rainRel, chunkRealmMask);
		foreach (PlantType item in validPlantTypes)
		{
			if ((!(item.Name == "brownsedge") || canSpawnDryPlants) && (!(item.Name != "brownsedge") || canSpawnWaterPlants))
			{
				float num = item.Weight;
				if (item.Name == "brownsedge")
				{
					num *= Math.Clamp(valleyAlpha * valleyAlpha, 0f, 1f);
				}
				float num2 = rand.NextFloat();
				if (num2 < num)
				{
					GenerateSinglePlantPatch(centerX, centerY, centerZ, item, waterHeight);
				}
			}
		}
	}

	private bool TryGetTerrainHeightBelowWaterCeiling(int worldX, int worldZ, int waterHeight, out int terrainY)
	{
		terrainY = 0;
		ushort[] array = ((IServerChunk)blockAccessor.GetChunk(worldX >> 5, 0, worldZ >> 5))?.MapChunk?.WorldGenTerrainHeightMap;
		if (array == null)
		{
			return false;
		}
		terrainY = array[(worldZ & 0x1F) * 32 + (worldX & 0x1F)];
		bool flag = waterHeight != int.MaxValue && terrainY > waterHeight + WatershedsConfigAccess.STREAMBANK_VEGETATION_MAX_HEIGHT_ABOVE_WATER;
		return !flag;
	}

	private void GenerateSinglePlantPatch(int centerX, int centerY, int centerZ, PlantType plantType, int waterHeight)
	{
		int max = plantType.MaxPatchSize - plantType.MinPatchSize + 1;
		int num = plantType.MinPatchSize + rand.NextInt(max);
		int num2 = 0;
		int num3 = 0;
		int num4 = num * 4;
		if (TryPlacePlant(centerX, centerY, centerZ, plantType.BlockId, plantType.MaxUnderwaterDepth))
		{
			num2++;
			placedVegetation.Add(new BlockPos(centerX, centerY, centerZ));
		}
		while (num2 < num && num3 < num4)
		{
			num3++;
			int num5 = rand.NextInt(plantType.PatchSpreadRadius * 2 + 1) - plantType.PatchSpreadRadius;
			int num6 = rand.NextInt(plantType.PatchSpreadRadius * 2 + 1) - plantType.PatchSpreadRadius;
			int num7 = centerX + num5;
			int num8 = centerZ + num6;
			if (!placedVegetation.Contains(new BlockPos(num7, centerY, num8)) && TryGetTerrainHeightBelowWaterCeiling(num7, num8, waterHeight, out var terrainY) && TryPlacePlant(num7, terrainY, num8, plantType.BlockId, plantType.MaxUnderwaterDepth))
			{
				num2++;
				placedVegetation.Add(new BlockPos(num7, terrainY, num8));
			}
		}
	}

	private List<PlantType> GetValidPlantTypes(float temp, float rainRel, int chunkRealmMask)
	{
		List<PlantType> list = new List<PlantType>();
		foreach (PlantType value in plantTypes.Values)
		{
			if (value.Enabled && BiomesCompatibility.IsRealmAllowed(chunkRealmMask, value.RealmMask) && temp >= value.MinTemp && temp <= value.MaxTemp && rainRel >= value.MinRain && rainRel <= value.MaxRain)
			{
				list.Add(value);
			}
		}
		return list;
	}

	private bool TryPlacePlant(int x, int y, int z, int plantBlockId, int maxUnderwaterDepth)
	{
		Block block = blockAccessor.GetBlock(new BlockPos(x, y, z));
		Block block2 = blockAccessor.GetBlock(new BlockPos(x, y + 1, z));
		Block block3 = blockAccessor.GetBlock(new BlockPos(x, y - 1, z));
		int num = -1;
		if (block != null && block2 != null)
		{
			if (block2.Replaceable >= 6000 && (block.Fertility > 0 || block.BlockMaterial == EnumBlockMaterial.Sand || block.BlockMaterial == EnumBlockMaterial.Gravel))
			{
				num = y + 1;
			}
			else if (block.Replaceable >= 6000 && block3 != null && (block3.Fertility > 0 || block3.BlockMaterial == EnumBlockMaterial.Sand || block3.BlockMaterial == EnumBlockMaterial.Gravel))
			{
				num = y;
			}
		}
		if (num == -1)
		{
			return false;
		}
		int num2 = 0;
		for (int i = num; i < num + 10; i++)
		{
			Block block4 = blockAccessor.GetBlock(new BlockPos(x, i, z));
			if (block4 == null || !block4.IsLiquid())
			{
				break;
			}
			num2++;
		}
		if (num2 > maxUnderwaterDepth)
		{
			return false;
		}
		blockAccessor.SetBlock(plantBlockId, new BlockPos(x, num, z));
		return true;
	}

	private void GenerateDebrisPatches(int centerX, int centerY, int centerZ, float temp, float rainRel, int waterHeight)
	{
		foreach (DebrisType value in debrisTypes.Values)
		{
			if (value.Enabled && value.BlockIds.Length != 0 && !(temp < value.MinTemp) && !(temp > value.MaxTemp) && !(rainRel < value.MinRain) && !(rainRel > value.MaxRain) && rand.NextFloat() < value.Weight)
			{
				GenerateSingleDebrisPatch(centerX, centerY, centerZ, value, waterHeight);
			}
		}
	}

	private void GenerateSingleDebrisPatch(int centerX, int centerY, int centerZ, DebrisType debrisType, int waterHeight)
	{
		int max = debrisType.MaxPatchSize - debrisType.MinPatchSize + 1;
		int num = debrisType.MinPatchSize + rand.NextInt(max);
		int num2 = 0;
		if (debrisType.Name == "rottenlog")
		{
			for (int i = 0; i < num; i++)
			{
				if (num2 >= num)
				{
					break;
				}
				int num3 = centerX + i;
				if (!placedVegetation.Contains(new BlockPos(num3, centerY, centerZ)) && TryGetTerrainHeightBelowWaterCeiling(num3, centerZ, waterHeight, out var terrainY))
				{
					int val = debrisType.BlockIds.Length - 1;
					int num4 = Math.Min(1, val);
					int num5 = Math.Min(2, val);
					int debrisBlockId = ((i == 0 && num > 1) ? debrisType.BlockIds[num5] : debrisType.BlockIds[num4]);
					if (TryPlaceDebris(num3, terrainY, centerZ, debrisBlockId))
					{
						num2++;
						placedVegetation.Add(new BlockPos(num3, terrainY, centerZ));
					}
				}
			}
			return;
		}
		int num6 = 0;
		int num7 = num * 3;
		int debrisBlockId2 = debrisType.BlockIds[rand.NextInt(debrisType.BlockIds.Length)];
		if (TryPlaceDebris(centerX, centerY, centerZ, debrisBlockId2))
		{
			num2++;
			placedVegetation.Add(new BlockPos(centerX, centerY, centerZ));
		}
		while (num2 < num && num6 < num7)
		{
			num6++;
			int num8 = rand.NextInt(debrisType.PatchSpreadRadius * 2 + 1) - debrisType.PatchSpreadRadius;
			int num9 = rand.NextInt(debrisType.PatchSpreadRadius * 2 + 1) - debrisType.PatchSpreadRadius;
			int num10 = centerX + num8;
			int num11 = centerZ + num9;
			if (!placedVegetation.Contains(new BlockPos(num10, centerY, num11)) && TryGetTerrainHeightBelowWaterCeiling(num10, num11, waterHeight, out var terrainY2))
			{
				debrisBlockId2 = debrisType.BlockIds[rand.NextInt(debrisType.BlockIds.Length)];
				if (TryPlaceDebris(num10, terrainY2, num11, debrisBlockId2))
				{
					num2++;
					placedVegetation.Add(new BlockPos(num10, terrainY2, num11));
				}
			}
		}
	}

	private bool TryPlaceDebris(int x, int y, int z, int debrisBlockId)
	{
		Block block = blockAccessor.GetBlock(new BlockPos(x, y, z));
		Block block2 = blockAccessor.GetBlock(new BlockPos(x, y + 1, z));
		if (block != null && block2 != null && block2.Replaceable >= 6000 && block.SideSolid[BlockFacing.UP.Index])
		{
			if (block2.IsLiquid())
			{
				return false;
			}
			blockAccessor.SetBlock(debrisBlockId, new BlockPos(x, y + 1, z));
			return true;
		}
		return false;
	}
}
