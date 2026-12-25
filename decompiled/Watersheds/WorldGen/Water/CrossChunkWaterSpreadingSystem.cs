using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Watersheds.WorldGen.Water;

public class CrossChunkWaterSpreadingSystem(ICoreServerAPI api)
{
	private readonly ConcurrentDictionary<Vec2i, List<WaterSpreadPosition>> pendingCrossChunkSpreads = new ConcurrentDictionary<Vec2i, List<WaterSpreadPosition>>();

	private readonly ICoreServerAPI api = api;

	public void AddPendingSpread(int targetChunkX, int targetChunkZ, WaterSpreadPosition spreadPosition)
	{
		Vec2i key = new Vec2i(targetChunkX, targetChunkZ);
		ConcurrentDictionary<Vec2i, List<WaterSpreadPosition>> concurrentDictionary = pendingCrossChunkSpreads;
		int num = 1;
		List<WaterSpreadPosition> list = new List<WaterSpreadPosition>(num);
		CollectionsMarshal.SetCount(list, num);
		CollectionsMarshal.AsSpan(list)[0] = spreadPosition;
		concurrentDictionary.AddOrUpdate(key, list, (Vec2i vec2i, List<WaterSpreadPosition> list2) =>
		{
			lock (list2)
			{
				list2.Add(spreadPosition);
				return list2;
			}
		});
	}

	public void ProcessPendingSpreads(int chunkX, int chunkZ, IWorldGenBlockAccessor blockAccessor)
	{
		Vec2i key = new Vec2i(chunkX, chunkZ);
		if (!pendingCrossChunkSpreads.TryRemove(key, out var value))
		{
			return;
		}
		Stack<WaterSpreadPosition> stack = new Stack<WaterSpreadPosition>();
		HashSet<BlockPos> hashSet = new HashSet<BlockPos>();
		foreach (WaterSpreadPosition item in value)
		{
			if (!hashSet.Contains(item.Position))
			{
				hashSet.Add(item.Position.Copy());
				string flowDirection = DetermineFlowDirection(item.Position, chunkX, chunkZ);
				if (TryPlaceWaterAt(item.Position, item.WaterLevel, flowDirection, item.IsRapids, blockAccessor))
				{
					stack.Push(item);
				}
			}
		}
		while (stack.Count > 0)
		{
			WaterSpreadPosition source = stack.Pop();
			TrySpreadToNeighbors(source, stack, hashSet, blockAccessor, chunkX, chunkZ);
		}
	}

	private static string DetermineFlowDirection(BlockPos pos, int chunkX, int chunkZ)
	{
		int num = pos.X - chunkX * 32;
		int num2 = pos.Z - chunkZ * 32;
		return num switch
		{
			0 => "e", 
			31 => "w", 
			_ => num2 switch
			{
				0 => "s", 
				31 => "n", 
				_ => "still", 
			}, 
		};
	}

	private void TrySpreadToNeighbors(WaterSpreadPosition source, Stack<WaterSpreadPosition> spreadStack, HashSet<BlockPos> processedPositions, IWorldGenBlockAccessor blockAccessor, int currentChunkX, int currentChunkZ)
	{
		int num = source.WaterLevel - 1;
		if (num < 1)
		{
			return;
		}
		BlockPos[] array = new BlockPos[4]
		{
			new BlockPos(source.Position.X, source.Position.Y, source.Position.Z - 1),
			new BlockPos(source.Position.X + 1, source.Position.Y, source.Position.Z),
			new BlockPos(source.Position.X, source.Position.Y, source.Position.Z + 1),
			new BlockPos(source.Position.X - 1, source.Position.Y, source.Position.Z)
		};
		string[] array2 = new string[4] { "n", "e", "s", "w" };
		for (int i = 0; i < 4; i++)
		{
			BlockPos blockPos = array[i];
			if (processedPositions.Contains(blockPos))
			{
				continue;
			}
			string flowDirection = array2[i];
			int num2 = blockPos.X >> 5;
			int num3 = blockPos.Z >> 5;
			if (num2 != currentChunkX || num3 != currentChunkZ)
			{
				int chunkY = blockPos.Y >> 5;
				AddPendingSpread(num2, num3, new WaterSpreadPosition(blockPos.Copy(), num, chunkY)
				{
					IsRapids = source.IsRapids
				});
				continue;
			}
			processedPositions.Add(blockPos.Copy());
			if (TryPlaceWaterAt(blockPos, num, flowDirection, source.IsRapids, blockAccessor))
			{
				int chunkY2 = blockPos.Y >> 5;
				spreadStack.Push(new WaterSpreadPosition(blockPos.Copy(), num, chunkY2)
				{
					IsRapids = source.IsRapids
				});
			}
		}
	}

	private bool TryPlaceWaterAt(BlockPos targetPos, int waterLevel, string flowDirection, bool isRapids, IWorldGenBlockAccessor blockAccessor)
	{
		Block block = blockAccessor.GetBlock(targetPos);
		if (block == null || block.BlockMaterial != EnumBlockMaterial.Air)
		{
			return false;
		}
		Block block2 = blockAccessor.GetBlock(targetPos, 2);
		if (block2 != null && block2.IsLiquid())
		{
			if (block2.LiquidLevel >= waterLevel)
			{
				return false;
			}
		}
		else if (!HasFullWaterBelow(targetPos, blockAccessor))
		{
			return false;
		}
		string value = (isRapids ? "rapidwater" : "water");
		AssetLocation blockCode = new AssetLocation($"{value}-{flowDirection}-{waterLevel}");
		Block block3 = api.World.GetBlock(blockCode);
		if (block3 != null)
		{
			blockAccessor.SetBlock(block3.BlockId, targetPos, 2);
			return true;
		}
		return false;
	}

	private static bool HasFullWaterBelow(BlockPos targetPos, IWorldGenBlockAccessor blockAccessor)
	{
		BlockPos pos = new BlockPos(targetPos.X, targetPos.Y - 1, targetPos.Z);
		Block block = blockAccessor.GetBlock(pos, 2);
		if (block != null && block.IsLiquid() && (block.Code.Path.StartsWith("water") || block.Code.Path.StartsWith("rapidwater")))
		{
			return block.LiquidLevel == 7;
		}
		return false;
	}

	public void SpreadSurfaceWaterInChunk(int chunkX, int chunkZ, IEnumerable<BlockPos> streamSurfacePositions, IWorldGenBlockAccessor blockAccessor)
	{
		Stack<WaterSpreadPosition> stack = new Stack<WaterSpreadPosition>();
		HashSet<BlockPos> hashSet = new HashSet<BlockPos>();
		foreach (BlockPos streamSurfacePosition in streamSurfacePositions)
		{
			BlockPos blockPos = FindTopmostLevel7Water(streamSurfacePosition.X, streamSurfacePosition.Z, blockAccessor);
			if (!(blockPos == null) && !hashSet.Contains(blockPos))
			{
				hashSet.Add(blockPos.Copy());
				stack.Push(new WaterSpreadPosition(blockPos.Copy(), 7, blockPos.Y >> 5));
			}
		}
		while (stack.Count > 0)
		{
			WaterSpreadPosition source = stack.Pop();
			TrySpreadToNeighbors(source, stack, hashSet, blockAccessor, chunkX, chunkZ);
		}
	}

	private static BlockPos FindTopmostLevel7Water(int worldX, int worldZ, IWorldGenBlockAccessor blockAccessor)
	{
		int num = WatershedsMod.SeaLevel + 50;
		int num2 = WatershedsMod.SeaLevel - 30;
		for (int num3 = num; num3 >= num2; num3--)
		{
			BlockPos blockPos = new BlockPos(worldX, num3, worldZ);
			Block block = blockAccessor.GetBlock(blockPos, 2);
			if (block != null && block.IsLiquid() && (block.Code.Path.StartsWith("water") || block.Code.Path.StartsWith("rapidwater")) && block.LiquidLevel == 7)
			{
				BlockPos pos = new BlockPos(worldX, num3 + 1, worldZ);
				Block block2 = blockAccessor.GetBlock(pos, 2);
				Block block3 = blockAccessor.GetBlock(pos);
				if ((block2 == null || !block2.IsLiquid()) && (block3 == null || block3.BlockMaterial == EnumBlockMaterial.Air))
				{
					return blockPos;
				}
			}
		}
		return null;
	}

	public void Clear()
	{
		pendingCrossChunkSpreads.Clear();
	}
}
