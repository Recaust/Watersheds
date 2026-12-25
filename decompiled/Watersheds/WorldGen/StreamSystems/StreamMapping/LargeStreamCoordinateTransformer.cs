using System.Numerics;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class LargeStreamCoordinateTransformer : StreamCoordinateTransformerBase<LargeChunkMapCoordinate>
{
	public LargeStreamCoordinateTransformer(LargeChunkMapCoordinate drainChunkCoordinate, int widthPixels, int heightPixels, int maxStreamSizeInChunks, int blockColumnsPerPixel = 1)
		: base(drainChunkCoordinate, widthPixels, heightPixels, maxStreamSizeInChunks, blockColumnsPerPixel)
	{
	}

	protected override int GetChunkSize()
	{
		return 64;
	}

	public static PixelMapCoordinate Vector2ToMapCoordinate(Vector2 vector)
	{
		return new PixelMapCoordinate(vector.X, vector.Y);
	}
}
