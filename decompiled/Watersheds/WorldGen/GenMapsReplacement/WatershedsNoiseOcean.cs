using Vintagestory.ServerMods;

namespace Watersheds.WorldGen.GenMapsReplacement;

public class WatershedsNoiseOcean(long seed, float scale, float landcover) : NoiseBase(seed)
{
	private readonly long _mapGenSeed = PositionalLcgRng.DeriveMapGenSeed(seed);

	public int GetOceanIndexAt(int unscaledXpos, int unscaledZpos)
	{
		int xPos = (int)((float)unscaledXpos / scale);
		int zPos = (int)((float)unscaledZpos / scale);
		long num = PositionalLcgRng.ThreadLocalPositionSeed(_mapGenSeed, xPos, zPos);
		if ((double)PositionalLcgRng.ThreadLocalNextInt(ref num, _mapGenSeed, 10000) / 10000.0 < (double)landcover)
		{
			return 0;
		}
		return 255;
	}
}
