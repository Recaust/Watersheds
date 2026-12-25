using System;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public abstract class StreamCoordinateTransformerBase<TCoordinate> where TCoordinate : IChunkCoordinate
{
	protected readonly TCoordinate drainChunkCoordinate;

	protected readonly int widthPixels;

	protected readonly int heightPixels;

	protected readonly int maxStreamSizeInChunks;

	protected readonly int mapSizeInBlocks;

	protected readonly int blockColumnsPerPixel;

	public int WidthPixels => widthPixels;

	public int HeightPixels => heightPixels;

	public int ChunkSize => GetChunkSize();

	public int BlockColumnsPerPixel => blockColumnsPerPixel;

	protected StreamCoordinateTransformerBase(TCoordinate drainChunkCoordinate, int widthPixels, int heightPixels, int maxStreamSizeInChunks, int blockColumnsPerPixel = 1)
	{
		this.drainChunkCoordinate = drainChunkCoordinate;
		this.widthPixels = widthPixels;
		this.heightPixels = heightPixels;
		this.maxStreamSizeInChunks = maxStreamSizeInChunks;
		this.blockColumnsPerPixel = blockColumnsPerPixel;
		mapSizeInBlocks = (maxStreamSizeInChunks * 2 + 1) * GetChunkSize() / blockColumnsPerPixel;
	}

	protected abstract int GetChunkSize();

	public PixelMapCoordinate WorldChunkToStreamMapCoordinate(TCoordinate chunkCoordinate)
	{
		int chunkSize = GetChunkSize();
		int x = drainChunkCoordinate.X;
		int z = drainChunkCoordinate.Z;
		int num = chunkCoordinate.X - x;
		int num2 = chunkCoordinate.Z - z;
		int num3 = num * chunkSize + chunkSize / 2;
		int num4 = num2 * chunkSize + chunkSize / 2;
		float x2 = (float)num3 / (float)blockColumnsPerPixel + (float)widthPixels / 2f;
		float z2 = (float)num4 / (float)blockColumnsPerPixel + (float)heightPixels / 2f;
		return new PixelMapCoordinate(x2, z2);
	}

	public PixelMapCoordinate? WorldToPixelCoordinate(WorldMapCoordinate worldCoord)
	{
		int chunkSize = GetChunkSize();
		int x = drainChunkCoordinate.X;
		int z = drainChunkCoordinate.Z;
		int num = x * chunkSize;
		int num2 = z * chunkSize;
		int num3 = worldCoord.X - num;
		int num4 = worldCoord.Z - num2;
		int num5 = maxStreamSizeInChunks * chunkSize;
		if (num3 > num5 || num3 < -num5 || num4 > num5 || num4 < -num5)
		{
			return null;
		}
		float num6 = (float)num3 / (float)blockColumnsPerPixel + (float)widthPixels / 2f;
		float num7 = (float)num4 / (float)blockColumnsPerPixel + (float)heightPixels / 2f;
		if (num6 < 0f || num6 >= (float)widthPixels || num7 < 0f || num7 >= (float)heightPixels)
		{
			return null;
		}
		return new PixelMapCoordinate(num6, num7);
	}

	public WorldMapCoordinate? PixelToWorldCoordinate(PixelMapCoordinate pixelCoord)
	{
		float num = pixelCoord.X - (float)widthPixels / 2f;
		float num2 = pixelCoord.Z - (float)heightPixels / 2f;
		int num3 = (int)(num * (float)blockColumnsPerPixel);
		int num4 = (int)(num2 * (float)blockColumnsPerPixel);
		int chunkSize = GetChunkSize();
		int num5 = maxStreamSizeInChunks * chunkSize;
		if (num3 > num5 || num3 < -num5 || num4 > num5 || num4 < -num5)
		{
			return null;
		}
		int x = drainChunkCoordinate.X;
		int z = drainChunkCoordinate.Z;
		int num6 = x * chunkSize;
		int num7 = z * chunkSize;
		int x2 = num3 + num6;
		int z2 = num4 + num7;
		return new WorldMapCoordinate(x2, z2);
	}

	public TCoordinate WorldToMapChunkCoordinate(WorldMapCoordinate worldCoordinate)
	{
		if (typeof(TCoordinate) == typeof(SmallChunkMapCoordinate))
		{
			SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldCoordinate.X, worldCoordinate.Z);
			return (TCoordinate)(object)smallChunkMapCoordinate;
		}
		if (typeof(TCoordinate) == typeof(LargeChunkMapCoordinate))
		{
			LargeChunkMapCoordinate largeChunkMapCoordinate = worldCoordinate.ToLargeChunkCoordinate();
			return (TCoordinate)(object)largeChunkMapCoordinate;
		}
		if (typeof(TCoordinate) == typeof(MassiveChunkMapCoordinate))
		{
			MassiveChunkMapCoordinate massiveChunkMapCoordinate = worldCoordinate.ToMassiveChunkCoordinate();
			return (TCoordinate)(object)massiveChunkMapCoordinate;
		}
		throw new NotSupportedException("Coordinate type " + typeof(TCoordinate).Name + " is not supported");
	}
}
