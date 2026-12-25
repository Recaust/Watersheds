using Vintagestory.ServerMods;

namespace Watersheds.WorldGen.GenMapsReplacement;

public class WatershedsMapLayerZero : MapLayerBase
{
	public WatershedsMapLayerZero(long seed)
		: base(seed)
	{
	}

	public override int[] GenLayer(int xCoord, int zCoord, int sizeX, int sizeZ)
	{
		return new int[sizeX * sizeZ];
	}
}
