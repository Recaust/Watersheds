using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct MassiveChunkMapCoordinate(int x, int z) : IMapCoordinate, IEquatable<IMapCoordinate>, IChunkCoordinate, IEquatable<MassiveChunkMapCoordinate>
{
	public const int CHUNK_SIZE = 128;

	public const int LARGE_CHUNKS_PER_SIDE = 2;

	public const int TOTAL_LARGE_CHUNKS = 4;

	[ProtoMember(1)]
	public int X { get; init; } = x;

	[ProtoMember(2)]
	public int Z { get; init; } = z;

	public ChunkScale Scale => ChunkScale.Massive;

	IChunkCoordinate IChunkCoordinate.CreateCoordinate(int x, int z)
	{
		return new MassiveChunkMapCoordinate(x, z);
	}

	public LargeChunkMapCoordinate ToNorthwestLargeChunk()
	{
		return new LargeChunkMapCoordinate(X * 2, Z * 2);
	}

	public LargeChunkMapCoordinate[] GetContainedLargeChunks()
	{
		int num = X * 2;
		int num2 = Z * 2;
		return new LargeChunkMapCoordinate[4]
		{
			new LargeChunkMapCoordinate(num, num2),
			new LargeChunkMapCoordinate(num + 1, num2),
			new LargeChunkMapCoordinate(num, num2 + 1),
			new LargeChunkMapCoordinate(num + 1, num2 + 1)
		};
	}

	public LargeChunkMapCoordinate GetLargeChunkByQuadrant(int quadrant)
	{
		if ((quadrant < 0 || quadrant > 3) ? true : false)
		{
			throw new ArgumentOutOfRangeException("quadrant", "Quadrant must be 0-3");
		}
		int num = X * 2;
		int num2 = Z * 2;
		int num3 = quadrant % 2;
		int num4 = quadrant / 2;
		return new LargeChunkMapCoordinate(num + num3, num2 + num4);
	}

	public WorldMapCoordinate ToWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 128, Z * 128);
	}

	public WorldMapCoordinate GetCenterWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 128 + 64, Z * 128 + 64);
	}

	public MassiveChunkMapCoordinate[] GetCardinalNeighbors()
	{
		return new MassiveChunkMapCoordinate[4]
		{
			new MassiveChunkMapCoordinate(X, Z - 1),
			new MassiveChunkMapCoordinate(X + 1, Z),
			new MassiveChunkMapCoordinate(X, Z + 1),
			new MassiveChunkMapCoordinate(X - 1, Z)
		};
	}

	public MassiveChunkMapCoordinate GetCardinalNeighbor(CardinalDirection direction)
	{
		return direction switch
		{
			CardinalDirection.NORTH => new MassiveChunkMapCoordinate(X, Z - 1), 
			CardinalDirection.EAST => new MassiveChunkMapCoordinate(X + 1, Z), 
			CardinalDirection.SOUTH => new MassiveChunkMapCoordinate(X, Z + 1), 
			CardinalDirection.WEST => new MassiveChunkMapCoordinate(X - 1, Z), 
			_ => throw new ArgumentOutOfRangeException("direction"), 
		};
	}

	public bool ContainsLargeChunk(LargeChunkMapCoordinate largeChunk)
	{
		return largeChunk.ToMassiveChunkCoordinate() == this;
	}

	public override string ToString()
	{
		return $"MassiveChunk(X: {X}, Z: {Z})";
	}

	public static MassiveChunkMapCoordinate operator +(MassiveChunkMapCoordinate a, MassiveChunkMapCoordinate b)
	{
		return new MassiveChunkMapCoordinate(a.X + b.X, a.Z + b.Z);
	}

	public static MassiveChunkMapCoordinate operator -(MassiveChunkMapCoordinate a, MassiveChunkMapCoordinate b)
	{
		return new MassiveChunkMapCoordinate(a.X - b.X, a.Z - b.Z);
	}

	public static MassiveChunkMapCoordinate operator *(MassiveChunkMapCoordinate a, int scalar)
	{
		return new MassiveChunkMapCoordinate(a.X * scalar, a.Z * scalar);
	}

	public static MassiveChunkMapCoordinate operator /(MassiveChunkMapCoordinate a, int scalar)
	{
		return new MassiveChunkMapCoordinate(a.X / scalar, a.Z / scalar);
	}

	public static MassiveChunkMapCoordinate operator %(MassiveChunkMapCoordinate a, int modulo)
	{
		return new MassiveChunkMapCoordinate(a.X % modulo, a.Z % modulo);
	}

	public static bool operator ==(MassiveChunkMapCoordinate left, MassiveChunkMapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(MassiveChunkMapCoordinate left, MassiveChunkMapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(MassiveChunkMapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is MassiveChunkMapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is MassiveChunkMapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (int X, int Z)(MassiveChunkMapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator MassiveChunkMapCoordinate((int X, int Z) tuple)
	{
		return new MassiveChunkMapCoordinate(tuple.X, tuple.Z);
	}
}
