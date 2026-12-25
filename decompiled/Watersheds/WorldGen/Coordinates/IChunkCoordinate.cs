namespace Watersheds.WorldGen.Coordinates;

public interface IChunkCoordinate
{
	int X { get; }

	int Z { get; }

	ChunkScale Scale { get; }

	IChunkCoordinate CreateCoordinate(int x, int z);

	IChunkCoordinate North()
	{
		return CreateCoordinate(X, Z - 1);
	}

	IChunkCoordinate South()
	{
		return CreateCoordinate(X, Z + 1);
	}

	IChunkCoordinate East()
	{
		return CreateCoordinate(X + 1, Z);
	}

	IChunkCoordinate West()
	{
		return CreateCoordinate(X - 1, Z);
	}
}
