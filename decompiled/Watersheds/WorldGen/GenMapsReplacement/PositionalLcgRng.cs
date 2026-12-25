using System.Runtime.CompilerServices;

namespace Watersheds.WorldGen.GenMapsReplacement;

internal static class PositionalLcgRng
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long DeriveMapGenSeed(long worldSeed)
	{
		long num = worldSeed;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		num++;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		num += 2;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		return num + 3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long ThreadLocalPositionSeed(long mapGenSeed, int xPos, int zPos)
	{
		long num = mapGenSeed;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		num += xPos;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		num += zPos;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		num += xPos;
		num *= num * 6364136223846793005L + 1442695040888963407L;
		return num + zPos;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int ThreadLocalNextInt(ref long currentSeed, long mapGenSeed, int max)
	{
		int num = (int)((currentSeed >> 24) % max);
		if (num < 0)
		{
			num += max;
		}
		currentSeed *= currentSeed * 6364136223846793005L + 1442695040888963407L;
		currentSeed += mapGenSeed;
		return num;
	}
}
