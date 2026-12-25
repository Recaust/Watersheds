namespace Watersheds.WorldGen.WatershedChunks;

public static class ChunkTypeExtensions
{
	public static bool IsDrainType(this ChunkType type)
	{
		if (type == ChunkType.DRAIN || (uint)(type - 4) <= 1u)
		{
			return true;
		}
		return false;
	}

	public static bool IsBlockingType(this ChunkType type)
	{
		if ((uint)(type - 2) <= 3u)
		{
			return true;
		}
		return false;
	}
}
