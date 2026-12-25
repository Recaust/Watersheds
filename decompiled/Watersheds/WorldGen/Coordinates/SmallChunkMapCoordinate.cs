using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct SmallChunkMapCoordinate(int x, int z) : IMapCoordinate, IEquatable<IMapCoordinate>, IChunkCoordinate, IEquatable<SmallChunkMapCoordinate>
{
	public const int CHUNK_SIZE = 32;

	[ProtoMember(1)]
	public int X { get; init; } = x;

	[ProtoMember(2)]
	public int Z { get; init; } = z;

	public ChunkScale Scale => ChunkScale.Small;

	IChunkCoordinate IChunkCoordinate.CreateCoordinate(int x, int z)
	{
		return new SmallChunkMapCoordinate(x, z);
	}

	public LargeChunkMapCoordinate ToLargeChunkCoordinate()
	{
		return new LargeChunkMapCoordinate(X / 2, Z / 2);
	}

	public WorldMapCoordinate ToWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 32, Z * 32);
	}

	public WorldMapCoordinate GetCenterWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 32 + 16, Z * 32 + 16);
	}

	public SmallChunkMapCoordinate[] GetCardinalNeighbors()
	{
		return new SmallChunkMapCoordinate[4]
		{
			new SmallChunkMapCoordinate(X, Z - 1),
			new SmallChunkMapCoordinate(X + 1, Z),
			new SmallChunkMapCoordinate(X, Z + 1),
			new SmallChunkMapCoordinate(X - 1, Z)
		};
	}

	public SmallChunkMapCoordinate GetCardinalNeighbor(CardinalDirection direction)
	{
		return direction switch
		{
			CardinalDirection.NORTH => new SmallChunkMapCoordinate(X, Z - 1), 
			CardinalDirection.EAST => new SmallChunkMapCoordinate(X + 1, Z), 
			CardinalDirection.SOUTH => new SmallChunkMapCoordinate(X, Z + 1), 
			CardinalDirection.WEST => new SmallChunkMapCoordinate(X - 1, Z), 
			_ => throw new ArgumentOutOfRangeException("direction"), 
		};
	}

	public int GetQuadrantInLargeChunk()
	{
		int num = X % 2;
		int num2 = Z % 2;
		return num2 * 2 + num;
	}

	public override string ToString()
	{
		return $"SmallChunk(X: {X}, Z: {Z})";
	}

	public static SmallChunkMapCoordinate operator +(SmallChunkMapCoordinate a, SmallChunkMapCoordinate b)
	{
		return new SmallChunkMapCoordinate(a.X + b.X, a.Z + b.Z);
	}

	public static SmallChunkMapCoordinate operator -(SmallChunkMapCoordinate a, SmallChunkMapCoordinate b)
	{
		return new SmallChunkMapCoordinate(a.X - b.X, a.Z - b.Z);
	}

	public static SmallChunkMapCoordinate operator *(SmallChunkMapCoordinate a, int scalar)
	{
		return new SmallChunkMapCoordinate(a.X * scalar, a.Z * scalar);
	}

	public static SmallChunkMapCoordinate operator /(SmallChunkMapCoordinate a, int scalar)
	{
		return new SmallChunkMapCoordinate(a.X / scalar, a.Z / scalar);
	}

	public static SmallChunkMapCoordinate operator %(SmallChunkMapCoordinate a, int modulo)
	{
		return new SmallChunkMapCoordinate(a.X % modulo, a.Z % modulo);
	}

	public static bool operator ==(SmallChunkMapCoordinate left, SmallChunkMapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(SmallChunkMapCoordinate left, SmallChunkMapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(SmallChunkMapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is SmallChunkMapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is SmallChunkMapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (int X, int Z)(SmallChunkMapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator SmallChunkMapCoordinate((int X, int Z) tuple)
	{
		return new SmallChunkMapCoordinate(tuple.X, tuple.Z);
	}
}
