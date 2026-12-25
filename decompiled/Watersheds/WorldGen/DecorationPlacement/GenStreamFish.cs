using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Water;

namespace Watersheds.WorldGen.DecorationPlacement;

public class GenStreamFish : ModStdWorldGen
{
	private readonly struct StreamFishType(EntityProperties properties, ClimateSpawnCondition climate, int realmMask)
	{
		public EntityProperties Properties { get; } = properties;

		public ClimateSpawnCondition Climate { get; } = climate;

		public int RealmMask { get; } = realmMask;
	}

	private ICoreServerAPI api;

	private Random rand;

	private IWorldGenBlockAccessor blockAccessor;

	private List<StreamFishType> streamFishTypes;

	public override double ExecuteOrder()
	{
		return 0.67;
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

	private void InitWorldGen()
	{
		LoadGlobalConfig(api);
		rand = new Random(api.WorldManager.Seed + 8472);
		streamFishTypes = new List<StreamFishType>();
		foreach (EntityProperties entityType in api.World.EntityTypes)
		{
			if (entityType.Class == "EntityFish" && entityType.Code.Path.StartsWith("fish-freshwater-"))
			{
				streamFishTypes.Add(new StreamFishType(entityType, ResolveClimateCondition(entityType), BiomesCompatibility.GetEntityRealmMask(entityType)));
			}
		}
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		if (WatershedsMod.Instance == null || WatershedsConfigAccess.InstanceOrNull == null)
		{
			return;
		}
		int chunkX = request.ChunkX;
		int chunkZ = request.ChunkZ;
		if (streamFishTypes.Count == 0 || !WatershedsConfigAccess.STREAM_FISH_SPAWN_ENABLED)
		{
			return;
		}
		byte[] moddata = request.Chunks[0].GetModdata("watersheds:streamwater");
		if (moddata == null)
		{
			return;
		}
		StreamWaterChunkData streamWaterChunkData;
		try
		{
			streamWaterChunkData = SerializerUtil.Deserialize<StreamWaterChunkData>(moddata);
		}
		catch
		{
			return;
		}
		if (streamWaterChunkData?.StreamWaterList == null || streamWaterChunkData.StreamWaterList.Count == 0)
		{
			return;
		}
		blockAccessor.BeginColumn();
		int chunkRealmMask = BiomesCompatibility.GetChunkRealmMask(request.Chunks[0]?.MapChunk);
		IntDataMap2D intDataMap2D = request.Chunks[0].MapChunk?.MapRegion?.ClimateMap;
		bool flag = intDataMap2D != null;
		int distToSealevel = (int)((double)TerraGenConfig.seaLevel * 0.09);
		int leftTop = 0;
		int rightTop = 0;
		int leftBottom = 0;
		int rightBottom = 0;
		if (flag)
		{
			int num = api.WorldManager.RegionSize / 32;
			int num2 = chunkX % num;
			int num3 = chunkZ % num;
			float num4 = (float)intDataMap2D.InnerSize / (float)num;
			leftTop = intDataMap2D.GetUnpaddedInt((int)((float)num2 * num4), (int)((float)num3 * num4));
			rightTop = intDataMap2D.GetUnpaddedInt((int)((float)num2 * num4 + num4), (int)((float)num3 * num4));
			leftBottom = intDataMap2D.GetUnpaddedInt((int)((float)num2 * num4), (int)((float)num3 * num4 + num4));
			rightBottom = intDataMap2D.GetUnpaddedInt((int)((float)num2 * num4 + num4), (int)((float)num3 * num4 + num4));
		}
		int num5 = chunkX * 32;
		int num6 = chunkZ * 32;
		BlockPos blockPos = new BlockPos(0);
		foreach (StreamWaterEntry streamWater in streamWaterChunkData.StreamWaterList)
		{
			blockPos.X = num5 + streamWater.LocalX;
			blockPos.Y = streamWater.WorldY;
			blockPos.Z = num6 + streamWater.LocalZ;
			float num7 = CalculateSpawnChance(streamWater.StreamWidth);
			if (!(rand.NextDouble() >= (double)num7))
			{
				float temp = 0f;
				float rain = 0f;
				if (flag)
				{
					float lx = (float)(int)streamWater.LocalX / 32f;
					float ly = (float)(int)streamWater.LocalZ / 32f;
					int num8 = GameMath.BiLerpRgbColor(lx, ly, leftTop, rightTop, leftBottom, rightBottom);
					temp = Climate.GetScaledAdjustedTemperatureFloat((num8 >> 16) & 0xFF, distToSealevel);
					rain = (float)((num8 >> 8) & 0xFF) / 255f;
				}
				TrySpawnFish(blockPos, temp, rain, flag, chunkRealmMask);
			}
		}
	}

	private static float CalculateSpawnChance(float widthFactor)
	{
		float num = 1f - widthFactor;
		float sTREAM_FISH_CHUNKGEN_BASE_SPAWN_CHANCE = WatershedsConfigAccess.STREAM_FISH_CHUNKGEN_BASE_SPAWN_CHANCE;
		float num2 = num * WatershedsConfigAccess.STREAM_FISH_CHUNKGEN_NARROW_STREAM_BONUS;
		return sTREAM_FISH_CHUNKGEN_BASE_SPAWN_CHANCE + num2;
	}

	private void TrySpawnFish(BlockPos pos, float temp, float rain, bool filterByClimate, int chunkRealmMask)
	{
		BlockPos pos2 = pos.UpCopy();
		Block block = blockAccessor.GetBlock(pos2);
		if (block.BlockMaterial != EnumBlockMaterial.Water)
		{
			return;
		}
		EntityProperties entityProperties = SelectFish(temp, rain, filterByClimate, chunkRealmMask);
		if (entityProperties != null)
		{
			Vec3d position = new Vec3d((double)pos.X + 0.5, (double)pos.Y + 0.5, (double)pos.Z + 0.5);
			Entity entity = CreateEntity(entityProperties, position);
			if (entity != null)
			{
				blockAccessor.AddEntity(entity);
			}
		}
	}

	private EntityProperties SelectFish(float temp, float rain, bool filterByClimate, int chunkRealmMask)
	{
		EntityProperties result = null;
		int num = 0;
		foreach (StreamFishType streamFishType in streamFishTypes)
		{
			if (BiomesCompatibility.IsRealmAllowed(chunkRealmMask, streamFishType.RealmMask) && (!filterByClimate || ClimateMatches(streamFishType.Climate, temp, rain)))
			{
				num++;
				if (rand.Next(num) == 0)
				{
					result = streamFishType.Properties;
				}
			}
		}
		return result;
	}

	private static bool ClimateMatches(ClimateSpawnCondition climate, float temp, float rain)
	{
		if (climate != null)
		{
			if (climate.MinTemp <= temp && climate.MaxTemp >= temp && climate.MinRain <= rain)
			{
				return climate.MaxRain >= rain;
			}
			return false;
		}
		return true;
	}

	private static ClimateSpawnCondition ResolveClimateCondition(EntityProperties type)
	{
		SpawnConditions spawnConditions = type.Server?.SpawnConditions;
		if (spawnConditions == null)
		{
			return null;
		}
		ClimateSpawnCondition climateSpawnCondition = spawnConditions.Climate;
		if (climateSpawnCondition == null)
		{
			climateSpawnCondition = spawnConditions.Worldgen;
		}
		if (climateSpawnCondition == null)
		{
			climateSpawnCondition = spawnConditions.Runtime;
		}
		return climateSpawnCondition;
	}

	private Entity CreateEntity(EntityProperties entityType, Vec3d position)
	{
		Entity entity = api.ClassRegistry.CreateEntity(entityType);
		if (entity != null)
		{
			entity.Pos.SetPos(position);
			entity.PositionBeforeFalling.Set(position);
			entity.Attributes.SetString("origin", "worldgen");
		}
		return entity;
	}
}
