using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace Watersheds.Groundwater;

public class BlockBehaviorGroundwaterDetector : BlockBehavior
{
	public BlockBehaviorGroundwaterDetector(Block block)
		: base(block)
	{
	}

	[Obsolete]
	public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, ref EnumHandling handling)
	{
		if (world.Side == EnumAppSide.Server && GroundwaterStructure.IsValidGroundwaterBlock(block) && TryGetGroundwaterData(world, pos, out var chunk, out var groundwaterData, out var localX, out var localZ) && !groundwaterData.HasSpawnedAt(localX, localZ, pos.Y))
		{
			ICoreServerAPI api = world.Api as ICoreServerAPI;
			groundwaterData.MarkSpawned(localX, localZ, pos.Y);
			chunk.SetModdata("watershedGroundwater", SerializerUtil.Serialize(groundwaterData));
			chunk.MarkModified();
			SpawnFiniteWater(api, pos);
			BlockPos[] array = GroundwaterStructure.FindValidDrippingWalls(world, pos);
			foreach (BlockPos wallPos in array)
			{
				SpawnGroundwaterEntity(api, wallPos, pos);
			}
		}
	}

	private static bool TryGetGroundwaterData(IWorldAccessor world, BlockPos pos, out IServerChunk chunk, out GroundwaterColumnData groundwaterData, out int localX, out int localZ)
	{
		chunk = null;
		groundwaterData = null;
		localX = 0;
		localZ = 0;
		int chunkX = pos.X / 32;
		int chunkZ = pos.Z / 32;
		if (!(world.ChunkProvider.GetChunk(chunkX, 0, chunkZ) is IServerChunk serverChunk))
		{
			return false;
		}
		chunk = serverChunk;
		object moddata = chunk.GetModdata("watershedGroundwater");
		if (!(moddata is byte[] data))
		{
			return false;
		}
		try
		{
			groundwaterData = SerializerUtil.Deserialize<GroundwaterColumnData>(data);
		}
		catch
		{
			return false;
		}
		if (groundwaterData == null)
		{
			return false;
		}
		localX = GameMath.Mod(pos.X, 32);
		localZ = GameMath.Mod(pos.Z, 32);
		int mapIndex = GroundwaterColumnData.GetMapIndex(localX, localZ);
		return groundwaterData.IsInGroundwaterZone(mapIndex, pos.Y);
	}

	private static void SpawnFiniteWater(ICoreServerAPI api, BlockPos pos)
	{
		Block block = api.World.GetBlock(new AssetLocation("water-still-2"));
		if (block != null)
		{
			api.World.BlockAccessor.SetBlock(block.BlockId, pos, 2);
		}
	}

	private static void SpawnGroundwaterEntity(ICoreServerAPI api, BlockPos wallPos, BlockPos targetWaterPos)
	{
		if (!(api.World.BlockAccessor.GetBlockEntity(wallPos) is BlockEntityGroundwater))
		{
			api.World.BlockAccessor.SpawnBlockEntity("BlockEntityGroundwater", wallPos);
			if (api.World.BlockAccessor.GetBlockEntity(wallPos) is BlockEntityGroundwater blockEntityGroundwater)
			{
				blockEntityGroundwater.SetTargetWaterPos(targetWaterPos.Copy());
			}
		}
	}
}
