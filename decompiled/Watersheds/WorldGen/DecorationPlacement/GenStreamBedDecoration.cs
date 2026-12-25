using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.DecorationPlacement;

public class GenStreamBedDecoration : ModStdWorldGen
{
	private class DecorationType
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

		public float FlintConversionChance { get; set; }

		public bool IsAquaticPlant { get; set; }

		public int MinWaterDepth { get; set; } = 1;

		public int MaxWaterDepth { get; set; } = 10;

		public float AverageHeight { get; set; } = 2f;

		public float HeightVariation { get; set; } = 1f;
	}

	private ICoreServerAPI api;

	private LCGRandom rand;

	private IWorldGenBlockAccessor blockAccessor;

	private readonly Dictionary<string, DecorationType> decorationTypes = new Dictionary<string, DecorationType>();

	private readonly HashSet<BlockPos> placedDecorations = new HashSet<BlockPos>();

	private readonly Dictionary<int, int[]> rockToBoulderIds = new Dictionary<int, int[]>();

	private readonly Dictionary<int, int> rockToStoneId = new Dictionary<int, int>();

	private readonly Dictionary<int, int> rockToFlintId = new Dictionary<int, int>();

	private int[] fallbackBoulderIds = Array.Empty<int>();

	private int fallbackStoneId;

	private int fallbackFlintId;

	private int[] hornwortSectionIds = Array.Empty<int>();

	private int[] hornwortTopIds = Array.Empty<int>();

	private int[] northernMilfoilSectionIds = Array.Empty<int>();

	private int[] northernMilfoilTopIds = Array.Empty<int>();

	private int[] spikedMilfoilSectionIds = Array.Empty<int>();

	private int[] spikedMilfoilTopIds = Array.Empty<int>();

	private int[] muskgrassSectionIds = Array.Empty<int>();

	private int[] muskgrassTopIds = Array.Empty<int>();

	private int[] featherMilfoilIds = Array.Empty<int>();

	private int[] waterCrowfootSectionIds = Array.Empty<int>();

	private int[] waterCrowfootTopIds = Array.Empty<int>();

	public override double ExecuteOrder()
	{
		return 0.66;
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
		rand = new LCGRandom(api.WorldManager.Seed + 43);
		CacheBoulderBlockIds();
		CacheStoneAndFlintBlockIds();
		CacheAquaticPlantBlockIds();
	}

	private void CacheBoulderBlockIds()
	{
		Dictionary<string, List<int>> dictionary = new Dictionary<string, List<int>>();
		List<int> list = new List<int>();
		foreach (Block block in api.World.Blocks)
		{
			if (block?.Code == null || !block.Code.Path.StartsWith("looseboulders-") || block.Code.Path.Contains("snow") || !block.Code.Path.EndsWith("-free") || block.IsLiquid() || block.BlockMaterial != EnumBlockMaterial.Stone || block.CollisionBoxes == null || block.CollisionBoxes.Length == 0)
			{
				continue;
			}
			string[] array = block.Code.Path.Split('-');
			if (array.Length >= 2)
			{
				string text = array[1];
				if (!dictionary.ContainsKey(text))
				{
					dictionary[text] = new List<int>();
				}
				dictionary[text].Add(block.BlockId);
				if (text == "granite")
				{
					list.Add(block.BlockId);
				}
			}
		}
		foreach (Block block2 in api.World.Blocks)
		{
			if (block2?.Code != null && block2.Code.Path.StartsWith("rock-") && block2.Variant != null && block2.Variant.ContainsKey("rock"))
			{
				string key = block2.Variant["rock"];
				if (dictionary.TryGetValue(key, out var value))
				{
					rockToBoulderIds[block2.BlockId] = value.ToArray();
				}
			}
		}
		ref int[] reference = ref fallbackBoulderIds;
		int[] array2;
		if (list.Count > 0)
		{
			array2 = list.ToArray();
		}
		else
		{
			array2 = ((dictionary.Count > 0) ? dictionary.First().Value.ToArray() : Array.Empty<int>());
		}
		reference = array2;
		if (fallbackBoulderIds.Length != 0)
		{
			decorationTypes["boulder"] = new DecorationType
			{
				Name = "boulder",
				BlockIds = fallbackBoulderIds,
				Weight = WatershedsConfigAccess.STREAMBED_BOULDERS_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_BOULDERS_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_BOULDERS_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_BOULDERS_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_BOULDERS_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_BOULDERS_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_BOULDERS_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_BOULDERS_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_BOULDERS_MAX_RAIN
			};
		}
	}

	private void CacheStoneAndFlintBlockIds()
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>();
		Dictionary<string, int> dictionary2 = new Dictionary<string, int>();
		foreach (Block block in api.World.Blocks)
		{
			if (block?.Code == null || block.Code.Path.Contains("snow") || !block.Code.Path.EndsWith("-free"))
			{
				continue;
			}
			string[] array = block.Code.Path.Split('-');
			if (array.Length < 2)
			{
				continue;
			}
			string text = array[1];
			if (block.Code.Path.StartsWith("loosestones-") && !block.IsLiquid() && block.BlockMaterial == EnumBlockMaterial.Stone)
			{
				dictionary[text] = block.BlockId;
				if (text == "granite")
				{
					fallbackStoneId = block.BlockId;
				}
			}
			else if (block.Code.Path.StartsWith("looseflints-") && !block.IsLiquid())
			{
				dictionary2[text] = block.BlockId;
				if (text == "granite")
				{
					fallbackFlintId = block.BlockId;
				}
			}
		}
		foreach (Block block2 in api.World.Blocks)
		{
			if (block2?.Code != null && block2.Code.Path.StartsWith("rock-") && block2.Variant != null && block2.Variant.ContainsKey("rock"))
			{
				string key = block2.Variant["rock"];
				if (dictionary.TryGetValue(key, out var value))
				{
					rockToStoneId[block2.BlockId] = value;
				}
				if (dictionary2.TryGetValue(key, out value))
				{
					rockToFlintId[block2.BlockId] = value;
				}
			}
		}
		if (fallbackStoneId == 0 && dictionary.Count > 0)
		{
			fallbackStoneId = dictionary.First().Value;
		}
		if (fallbackFlintId == 0 && dictionary2.Count > 0)
		{
			fallbackFlintId = dictionary2.First().Value;
		}
		if (fallbackStoneId != 0)
		{
			decorationTypes["stone"] = new DecorationType
			{
				Name = "stone",
				BlockIds = new int[1] { fallbackStoneId },
				Weight = WatershedsConfigAccess.STREAMBED_STONES_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_STONES_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_STONES_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_STONES_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_STONES_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_STONES_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_STONES_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_STONES_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_STONES_MAX_RAIN,
				FlintConversionChance = WatershedsConfigAccess.STREAMBED_STONES_FLINT_CONVERSION_CHANCE
			};
		}
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		WatershedsMod instance = WatershedsMod.Instance;
		if (instance == null || WatershedsConfigAccess.InstanceOrNull == null || !WatershedsConfigAccess.STREAMBED_DECORATION_ENABLED)
		{
			return;
		}
		WatershedGeneration watershedGeneration = instance.watershedGeneration;
		IWorldGenBlockAccessor worldGenBlockAccessor = blockAccessor;
		MapLayerBase climateZoneGenerator = instance.ClimateZoneGenerator;
		WatershedChunkStorage watershedChunkStorage = watershedGeneration?.chunkStorage;
		if (watershedGeneration == null || worldGenBlockAccessor == null || climateZoneGenerator == null || watershedChunkStorage == null)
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
		placedDecorations.Clear();
		rand.InitPositionSeed(chunkX, chunkZ);
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				int num = chunkX * 32 + i;
				int num2 = chunkZ * 32 + j;
				var (num3, worldMapCoordinate) = GetStreambedAlpha(watershedChunkStorage, num, num2, smallWatershedChunk, largeWatershedChunk, massiveWatershedChunk);
				if (!(num3 > 0.3f))
				{
					continue;
				}
				int num4 = request.Chunks[0].MapChunk.WorldGenTerrainHeightMap[j * 32 + i];
				int rockBlockId = request.Chunks[0].MapChunk.TopRockIdMap[j * 32 + i];
				if (worldMapCoordinate.HasValue)
				{
					int waterHeightAtNearestStreamPoint = GetWaterHeightAtNearestStreamPoint(worldMapCoordinate.Value);
					if (waterHeightAtNearestStreamPoint != int.MaxValue)
					{
						int num5 = waterHeightAtNearestStreamPoint + WatershedsConfigAccess.STREAMBED_MAX_HEIGHT_ABOVE_WATER;
						if (num4 > num5)
						{
							continue;
						}
					}
				}
				int num6 = api.WorldManager.RegionSize / 32;
				float num7 = (float)regionMap.InnerSize / (float)num6;
				int num8 = chunkX % num6;
				int num9 = chunkZ % num6;
				int unpaddedColorLerped = regionMap.GetUnpaddedColorLerped((float)num8 * num7 + num7 * (float)i / 32f, (float)num9 * num7 + num7 * (float)j / 32f);
				float scaledAdjustedTemperatureFloat = Climate.GetScaledAdjustedTemperatureFloat((unpaddedColorLerped >> 16) & 0xFF, num4 - WatershedsMod.SeaLevel);
				float rainRel = (float)Climate.GetRainFall((unpaddedColorLerped >> 8) & 0xFF, num4) / 255f;
				int waterHeight = ((!worldMapCoordinate.HasValue) ? int.MaxValue : GetWaterHeightAtNearestStreamPoint(worldMapCoordinate.Value));
				GenerateDecorationPatches(num, num4, num2, scaledAdjustedTemperatureFloat, rainRel, rockBlockId, num3, waterHeight);
			}
		}
	}

	private int[] BlockIdOrEmpty(string assetPath)
	{
		Block block = api.World.GetBlock(new AssetLocation(assetPath));
		if (block == null)
		{
			return Array.Empty<int>();
		}
		return new int[1] { block.BlockId };
	}

	private void CacheAquaticPlantBlockIds()
	{
		hornwortSectionIds = BlockIdOrEmpty("aquatic-hornwort-section");
		hornwortTopIds = BlockIdOrEmpty("aquatic-hornwort-top");
		northernMilfoilSectionIds = BlockIdOrEmpty("aquatic-milfoilnorthern-section");
		northernMilfoilTopIds = BlockIdOrEmpty("aquatic-milfoilnorthern-top");
		spikedMilfoilSectionIds = BlockIdOrEmpty("aquatic-milfoilspiked-section");
		spikedMilfoilTopIds = BlockIdOrEmpty("aquatic-milfoilspiked-top");
		muskgrassSectionIds = BlockIdOrEmpty("aquatic-muskgrass-section");
		muskgrassTopIds = BlockIdOrEmpty("aquatic-muskgrass-top");
		featherMilfoilIds = BlockIdOrEmpty("aquaticplant-milfoilfeather");
		waterCrowfootSectionIds = BlockIdOrEmpty("aquatic-watercrowfoot-section");
		waterCrowfootTopIds = BlockIdOrEmpty("aquatic-watercrowfoot-top");
		if (hornwortSectionIds.Length != 0)
		{
			decorationTypes["hornwort"] = new DecorationType
			{
				Name = "hornwort",
				BlockIds = hornwortSectionIds,
				Weight = WatershedsConfigAccess.STREAMBED_HORNWORT_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_HORNWORT_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_HORNWORT_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_HORNWORT_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_HORNWORT_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_HORNWORT_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_HORNWORT_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_HORNWORT_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_HORNWORT_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_HORNWORT_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_HORNWORT_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_HORNWORT_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_HORNWORT_HEIGHT_VAR
			};
		}
		if (northernMilfoilSectionIds.Length != 0)
		{
			decorationTypes["northernmilfoil"] = new DecorationType
			{
				Name = "northernmilfoil",
				BlockIds = northernMilfoilSectionIds,
				Weight = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_NORTHERN_MILFOIL_HEIGHT_VAR
			};
		}
		if (spikedMilfoilSectionIds.Length != 0)
		{
			decorationTypes["spikedmilfoil"] = new DecorationType
			{
				Name = "spikedmilfoil",
				BlockIds = spikedMilfoilSectionIds,
				Weight = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_SPIKED_MILFOIL_HEIGHT_VAR
			};
		}
		if (muskgrassSectionIds.Length != 0)
		{
			decorationTypes["muskgrass"] = new DecorationType
			{
				Name = "muskgrass",
				BlockIds = muskgrassSectionIds,
				Weight = WatershedsConfigAccess.STREAMBED_MUSKGRASS_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_MUSKGRASS_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_MUSKGRASS_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_MUSKGRASS_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_MUSKGRASS_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_MUSKGRASS_HEIGHT_VAR
			};
		}
		if (featherMilfoilIds.Length != 0)
		{
			decorationTypes["feathermilfoil"] = new DecorationType
			{
				Name = "feathermilfoil",
				BlockIds = featherMilfoilIds,
				Weight = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_FEATHER_MILFOIL_HEIGHT_VAR
			};
		}
		if (waterCrowfootSectionIds.Length != 0)
		{
			decorationTypes["watercrowfoot"] = new DecorationType
			{
				Name = "watercrowfoot",
				BlockIds = waterCrowfootSectionIds,
				Weight = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_WEIGHT,
				Enabled = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_ENABLED,
				MinPatchSize = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MIN_PATCH_SIZE,
				MaxPatchSize = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MAX_PATCH_SIZE,
				PatchSpreadRadius = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_PATCH_SPREAD_RADIUS,
				MinTemp = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MIN_TEMP,
				MaxTemp = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MAX_TEMP,
				MinRain = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MIN_RAIN,
				MaxRain = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MAX_RAIN,
				IsAquaticPlant = true,
				MinWaterDepth = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MIN_WATER_DEPTH,
				MaxWaterDepth = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_MAX_WATER_DEPTH,
				AverageHeight = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_AVG_HEIGHT,
				HeightVariation = WatershedsConfigAccess.STREAMBED_WATER_CROWFOOT_HEIGHT_VAR
			};
		}
	}

	private static (float bedAlpha, WorldMapCoordinate? nearestStreamPoint) GetStreambedAlpha(WatershedChunkStorage chunkStorage, int worldX, int worldZ, SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk)
	{
		float maxBedAlpha = 0f;
		WorldMapCoordinate? nearestStreamPoint = null;
		WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(worldX, worldZ);
		if (watershedChunk?.StreamsInfluencingThisChunk?.Value != null)
		{
			foreach (SmallChunkMapCoordinate item in watershedChunk.StreamsInfluencingThisChunk.Value)
			{
				SmallStreamMap streamMap = chunkStorage.TryGetCachedStreamMap(item);
				FoldStrongestBedAlphaSample(streamMap, worldCoordinate, ref maxBedAlpha, ref nearestStreamPoint);
			}
		}
		if (largeWatershedChunk?.LargeStreamsInfluencingThisChunk?.Value != null)
		{
			foreach (LargeChunkMapCoordinate item2 in largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value)
			{
				StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = chunkStorage.GetLargeStreamSystem(item2);
				if (largeStreamSystem == null || largeStreamSystem.Validation.Status == StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					LargeStreamMap result = chunkStorage.GetCachedLargeStreamMapAsync((X: item2.X, Z: item2.Z)).Result;
					FoldStrongestBedAlphaSample(result, worldCoordinate, ref maxBedAlpha, ref nearestStreamPoint);
				}
			}
		}
		if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk?.Value != null)
		{
			foreach (MassiveChunkMapCoordinate item3 in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
			{
				StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = chunkStorage.GetMassiveStreamSystem(item3);
				if (massiveStreamSystem == null || massiveStreamSystem.Validation.Status == StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					MassiveStreamMap result2 = chunkStorage.GetCachedMassiveStreamMapAsync((X: item3.X, Z: item3.Z)).Result;
					FoldStrongestBedAlphaSample(result2, worldCoordinate, ref maxBedAlpha, ref nearestStreamPoint);
				}
			}
		}
		return (bedAlpha: maxBedAlpha, nearestStreamPoint: nearestStreamPoint);
	}

	private static void FoldStrongestBedAlphaSample<TCoordinate>(StreamMap<TCoordinate> streamMap, WorldMapCoordinate worldCoordinate, ref float maxBedAlpha, ref WorldMapCoordinate? nearestStreamPoint) where TCoordinate : IChunkCoordinate
	{
		if (streamMap == null)
		{
			return;
		}
		PixelMapCoordinate? pixelMapCoordinate = streamMap.coordinateTransformer.WorldToPixelCoordinate(worldCoordinate);
		if (!pixelMapCoordinate.HasValue)
		{
			return;
		}
		StreamMapSample streamMapSample = streamMap.SampleAtPoint(pixelMapCoordinate.Value);
		if (!(streamMapSample.bedAlpha <= maxBedAlpha))
		{
			maxBedAlpha = streamMapSample.bedAlpha;
			if (streamMapSample.nearestPointOnCurveLine.HasValue)
			{
				nearestStreamPoint = streamMapSample.nearestPointOnCurveLine.Value;
			}
		}
	}

	private int GetWaterHeightAtNearestStreamPoint(WorldMapCoordinate nearestStreamPoint)
	{
		int chunkX = nearestStreamPoint.X >> 5;
		int chunkZ = nearestStreamPoint.Z >> 5;
		int num = nearestStreamPoint.X & 0x1F;
		int num2 = nearestStreamPoint.Z & 0x1F;
		IServerChunk serverChunk = (IServerChunk)blockAccessor.GetChunk(chunkX, 0, chunkZ);
		if (serverChunk?.MapChunk == null)
		{
			return int.MaxValue;
		}
		int num3 = num2 * 32 + num;
		return serverChunk.MapChunk.RainHeightMap[num3];
	}

	private void GenerateDecorationPatches(int centerX, int centerY, int centerZ, float temp, float rainRel, int rockBlockId, float bedAlpha, int waterHeight)
	{
		foreach (DecorationType value in decorationTypes.Values)
		{
			if (value.Enabled && (value.BlockIds.Length != 0 || value.IsAquaticPlant) && !(temp < value.MinTemp) && !(temp > value.MaxTemp) && !(rainRel < value.MinRain) && !(rainRel > value.MaxRain))
			{
				float num = value.Weight * bedAlpha;
				if (rand.NextFloat() < num)
				{
					GenerateSingleDecorationPatch(centerX, centerY, centerZ, value, rockBlockId, waterHeight);
				}
			}
		}
	}

	private void GenerateSingleDecorationPatch(int centerX, int centerY, int centerZ, DecorationType decorationType, int rockBlockId, int waterHeight)
	{
		int max = decorationType.MaxPatchSize - decorationType.MinPatchSize + 1;
		int num = decorationType.MinPatchSize + rand.NextInt(max);
		int num2 = 0;
		int num3 = 0;
		int num4 = num * 4;
		if (TryPlaceDecorationOfType(centerX, centerY, centerZ, decorationType, rockBlockId))
		{
			num2++;
		}
		while (num2 < num && num3 < num4)
		{
			num3++;
			int num5 = rand.NextInt(decorationType.PatchSpreadRadius * 2 + 1) - decorationType.PatchSpreadRadius;
			int num6 = rand.NextInt(decorationType.PatchSpreadRadius * 2 + 1) - decorationType.PatchSpreadRadius;
			int num7 = centerX + num5;
			int num8 = centerZ + num6;
			if (placedDecorations.Contains(new BlockPos(num7, centerY, num8)))
			{
				continue;
			}
			int chunkX = num7 >> 5;
			int chunkZ = num8 >> 5;
			int num9 = num7 & 0x1F;
			int num10 = num8 & 0x1F;
			IServerChunk serverChunk = (IServerChunk)blockAccessor.GetChunk(chunkX, 0, chunkZ);
			if (serverChunk?.MapChunk != null)
			{
				int num11 = serverChunk.MapChunk.WorldGenTerrainHeightMap[num10 * 32 + num9];
				if ((waterHeight == int.MaxValue || num11 <= waterHeight + WatershedsConfigAccess.STREAMBED_MAX_HEIGHT_ABOVE_WATER) && TryPlaceDecorationOfType(num7, num11, num8, decorationType, rockBlockId))
				{
					num2++;
				}
			}
		}
	}

	private bool TryPlaceDecorationOfType(int x, int y, int z, DecorationType decorationType, int rockBlockId)
	{
		bool flag = (decorationType.IsAquaticPlant ? TryPlaceAquaticPlant(x, y, z, decorationType) : TryPlaceDecoration(x, y, z, GetDecorationBlockId(decorationType, rockBlockId)));
		if (flag)
		{
			placedDecorations.Add(new BlockPos(x, y, z));
		}
		return flag;
	}

	private int GetDecorationBlockId(DecorationType decorationType, int rockBlockId)
	{
		int num = 0;
		if (decorationType.Name == "boulder")
		{
			if (rockToBoulderIds.TryGetValue(rockBlockId, out var value) && value.Length != 0)
			{
				num = value[rand.NextInt(value.Length)];
			}
		}
		else if (decorationType.Name == "stone")
		{
			if (decorationType.FlintConversionChance > 0f && rand.NextDouble() <= (double)decorationType.FlintConversionChance)
			{
				if (rockToFlintId.TryGetValue(rockBlockId, out var value2))
				{
					num = value2;
				}
				if (num == 0 && fallbackFlintId != 0)
				{
					num = fallbackFlintId;
				}
			}
			else
			{
				if (rockToStoneId.TryGetValue(rockBlockId, out var value3))
				{
					num = value3;
				}
				if (num == 0 && fallbackStoneId != 0)
				{
					num = fallbackStoneId;
				}
			}
		}
		return num;
	}

	private bool TryPlaceDecoration(int x, int y, int z, int decorationBlockId)
	{
		Block block = blockAccessor.GetBlock(new BlockPos(x, y, z));
		Block block2 = blockAccessor.GetBlock(new BlockPos(x, y + 1, z));
		if (block != null && block2 != null && block2.Replaceable >= 6000 && block.SideSolid[BlockFacing.UP.Index])
		{
			blockAccessor.SetBlock(decorationBlockId, new BlockPos(x, y + 1, z));
			return true;
		}
		return false;
	}

	private bool TryPlaceAquaticPlant(int x, int y, int z, DecorationType decorationType)
	{
		Block block = blockAccessor.GetBlock(new BlockPos(x, y, z));
		if (block == null || !block.SideSolid[BlockFacing.UP.Index])
		{
			return false;
		}
		int num = 0;
		for (int i = 1; i <= decorationType.MaxWaterDepth; i++)
		{
			Block block2 = blockAccessor.GetBlock(new BlockPos(x, y + i, z));
			if (block2 == null || block2.LiquidCode != "water")
			{
				break;
			}
			num = i;
		}
		if (num < decorationType.MinWaterDepth || num > decorationType.MaxWaterDepth)
		{
			return false;
		}
		int val = Math.Min(num, (int)(decorationType.AverageHeight + rand.NextFloat() * decorationType.HeightVariation));
		val = Math.Max(1, val);
		if (decorationType.Name == "feathermilfoil")
		{
			if (num >= 3 && decorationType.BlockIds.Length != 0)
			{
				blockAccessor.SetBlock(decorationType.BlockIds[0], new BlockPos(x, y + 1, z));
				return true;
			}
			return false;
		}
		int num2 = ((decorationType.BlockIds.Length != 0) ? decorationType.BlockIds[0] : 0);
		int num3 = decorationType.Name switch
		{
			"hornwort" => (hornwortTopIds.Length != 0) ? hornwortTopIds[0] : num2, 
			"northernmilfoil" => (northernMilfoilTopIds.Length != 0) ? northernMilfoilTopIds[0] : num2, 
			"spikedmilfoil" => (spikedMilfoilTopIds.Length != 0) ? spikedMilfoilTopIds[0] : num2, 
			"muskgrass" => (muskgrassTopIds.Length != 0) ? muskgrassTopIds[0] : num2, 
			"watercrowfoot" => (waterCrowfootTopIds.Length != 0) ? waterCrowfootTopIds[0] : num2, 
			_ => num2, 
		};
		if (num2 == 0)
		{
			return false;
		}
		for (int j = 1; j < val; j++)
		{
			blockAccessor.SetBlock(num2, new BlockPos(x, y + j, z));
		}
		if (num3 != 0)
		{
			blockAccessor.SetBlock(num3, new BlockPos(x, y + val, z));
		}
		else
		{
			blockAccessor.SetBlock(num2, new BlockPos(x, y + val, z));
		}
		return true;
	}
}
