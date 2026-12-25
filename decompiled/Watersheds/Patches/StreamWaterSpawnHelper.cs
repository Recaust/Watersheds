using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

internal static class StreamWaterSpawnHelper
{
	public static bool ShouldPreventStreamSpawn(EntityProperties type)
	{
		EnumHabitat habitat = type.Habitat;
		if ((habitat == EnumHabitat.Sea || habitat == EnumHabitat.Underwater) ? true : false)
		{
			return !type.Code.Path.StartsWith("fish-freshwater-");
		}
		return false;
	}

	public static bool IsStreamWaterBlock(IBlockAccessor blockAccessor, BlockPos pos)
	{
		Vec3d push;
		float width;
		return StreamWaterCache.TryGet(blockAccessor, pos.X, pos.Y, pos.Z, out push, out width);
	}
}
