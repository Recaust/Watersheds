using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Watersheds.Config;

namespace Watersheds.Groundwater;

public static class GroundwaterStructure
{
	private static readonly string[] PorousStoneTypes = new string[7] { "sandstone", "limestone", "chalk", "conglomerate", "bauxite", "dolostone", "pumice" };

	public static bool IsValidGroundwaterBlock(Block block)
	{
		if (block == null || block.Code?.Path == null)
		{
			return false;
		}
		string path = block.Code.Path;
		if (path.StartsWith("soil-") || path.StartsWith("gravel-") || path.Contains("cracked"))
		{
			return true;
		}
		string[] porousStoneTypes = PorousStoneTypes;
		foreach (string value in porousStoneTypes)
		{
			if (path.Contains(value))
			{
				return true;
			}
		}
		return false;
	}

	public static bool ValidateWallConnectivity(IWorldAccessor world, BlockPos wallPos, int? minBlockCount = null, int? searchRadius = null)
	{
		int num = minBlockCount ?? WatershedsConfigAccess.GROUNDWATER_CONNECTIVITY_THRESHOLD;
		int num2 = searchRadius ?? WatershedsConfigAccess.GROUNDWATER_CONNECTIVITY_RADIUS;
		int num3 = 0;
		for (int i = -num2; i <= num2; i++)
		{
			for (int j = -num2; j <= num2; j++)
			{
				if (Math.Abs(i) + Math.Abs(j) <= num2)
				{
					BlockPos pos = new BlockPos(wallPos.X + i, wallPos.Y, wallPos.Z + j);
					Block block = world.BlockAccessor.GetBlock(pos);
					if (IsValidGroundwaterBlock(block) && ++num3 >= num)
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	public static BlockPos[] GetAdjacentPositions(BlockPos pos)
	{
		return new BlockPos[4]
		{
			pos.NorthCopy(),
			pos.EastCopy(),
			pos.SouthCopy(),
			pos.WestCopy()
		};
	}

	public static BlockPos[] FindValidDrippingWalls(IWorldAccessor world, BlockPos centerPos)
	{
		List<BlockPos> list = new List<BlockPos>();
		BlockPos[] adjacentPositions = GetAdjacentPositions(centerPos);
		foreach (BlockPos blockPos in adjacentPositions)
		{
			Block block = world.BlockAccessor.GetBlock(blockPos);
			if (IsValidGroundwaterBlock(block) && ValidateWallConnectivity(world, blockPos))
			{
				list.Add(blockPos.Copy());
			}
		}
		return list.ToArray();
	}
}
