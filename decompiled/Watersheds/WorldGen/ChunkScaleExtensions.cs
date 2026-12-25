using System;

namespace Watersheds.WorldGen;

public static class ChunkScaleExtensions
{
	public const int Count = 3;

	private const int SmallChunkBlockSize = 32;

	public static int BlockSize(this ChunkScale scale)
	{
		return 128 >> (int)scale;
	}

	public static int SmallChunksPerAxis(this ChunkScale scale)
	{
		return scale.BlockSize() / 32;
	}

	public static ChunkScale? ParentScale(this ChunkScale scale)
	{
		if (scale != ChunkScale.Massive)
		{
			return scale - 1;
		}
		return null;
	}

	public static ChunkScale? ChildScale(this ChunkScale scale)
	{
		if (scale != ChunkScale.Small)
		{
			return scale + 1;
		}
		return null;
	}

	public static string DbName(this ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Massive => "massive", 
			ChunkScale.Large => "large", 
			ChunkScale.Small => "small", 
			_ => throw new ArgumentOutOfRangeException("scale", scale, "Unmapped scale"), 
		};
	}

	public static int StableId(this ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => 1, 
			ChunkScale.Large => 2, 
			ChunkScale.Massive => 3, 
			_ => throw new ArgumentOutOfRangeException("scale", scale, "Unmapped scale"), 
		};
	}

	public static ChunkScale FromStableId(int stableId)
	{
		return stableId switch
		{
			1 => ChunkScale.Small, 
			2 => ChunkScale.Large, 
			3 => ChunkScale.Massive, 
			_ => throw new ArgumentOutOfRangeException("stableId", stableId, "Unknown scale id"), 
		};
	}
}
