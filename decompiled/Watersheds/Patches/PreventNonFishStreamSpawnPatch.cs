using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace Watersheds.Patches;

public static class PreventNonFishStreamSpawnPatch
{
	public static bool OnTrySpawnEntity(IBlockAccessor blockAccessor, ref EntityProperties properties, Vec3d spawnPosition, long herdId)
	{
		if (!StreamWaterSpawnHelper.ShouldPreventStreamSpawn(properties))
		{
			return true;
		}
		BlockPos pos = new BlockPos((int)spawnPosition.X, (int)spawnPosition.Y, (int)spawnPosition.Z);
		if (StreamWaterSpawnHelper.IsStreamWaterBlock(blockAccessor, pos))
		{
			return false;
		}
		return true;
	}
}
