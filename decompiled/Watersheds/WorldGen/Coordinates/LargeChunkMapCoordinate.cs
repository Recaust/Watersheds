using System;
using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct LargeChunkMapCoordinate(int x, int z) : IMapCoordinate, IEquatable<IMapCoordinate>, IChunkCoordinate, IEquatable<LargeChunkMapCoordinate>
{
	public const int CHUNK_SIZE = 64;

	public const int SMALL_CHUNKS_PER_SIDE = 2;

	public const int TOTAL_SMALL_CHUNKS = 4;

	[ProtoMember(1)]
	public int X { get; init; } = x;

	[ProtoMember(2)]
	public int Z { get; init; } = z;

	public ChunkScale Scale => ChunkScale.Large;

	IChunkCoordinate IChunkCoordinate.CreateCoordinate(int x, int z)
	{
		return new LargeChunkMapCoordinate(x, z);
	}

	public MassiveChunkMapCoordinate ToMassiveChunkCoordinate()
	{
		return new MassiveChunkMapCoordinate(X / 2, Z / 2);
	}

	public int GetQuadrantInMassiveChunk()
	{
		int num = X % 2;
		int num2 = Z % 2;
		return num2 * 2 + num;
	}

	public SmallChunkMapCoordinate ToNorthwestSmallChunk()
	{
		return new SmallChunkMapCoordinate(X * 2, Z * 2);
	}

	public SmallChunkMapCoordinate[] GetContainedSmallChunks()
	{
		int num = X * 2;
		int num2 = Z * 2;
		return new SmallChunkMapCoordinate[4]
		{
			new SmallChunkMapCoordinate(num, num2),
			new SmallChunkMapCoordinate(num + 1, num2),
			new SmallChunkMapCoordinate(num, num2 + 1),
			new SmallChunkMapCoordinate(num + 1, num2 + 1)
		};
	}

	public SmallChunkMapCoordinate GetSmallChunkByQuadrant(int quadrant)
	{
		if ((quadrant < 0 || quadrant > 3) ? true : false)
		{
			throw new ArgumentOutOfRangeException("quadrant", "Quadrant must be 0-3");
		}
		int num = X * 2;
		int num2 = Z * 2;
		int num3 = quadrant % 2;
		int num4 = quadrant / 2;
		return new SmallChunkMapCoordinate(num + num3, num2 + num4);
	}

	public WorldMapCoordinate ToWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 64, Z * 64);
	}

	public WorldMapCoordinate GetCenterWorldCoordinate()
	{
		return new WorldMapCoordinate(X * 64 + 32, Z * 64 + 32);
	}

	public LargeChunkMapCoordinate[] GetCardinalNeighbors()
	{
		return new LargeChunkMapCoordinate[4]
		{
			new LargeChunkMapCoordinate(X, Z - 1),
			new LargeChunkMapCoordinate(X + 1, Z),
			new LargeChunkMapCoordinate(X, Z + 1),
			new LargeChunkMapCoordinate(X - 1, Z)
		};
	}

	public LargeChunkMapCoordinate GetCardinalNeighbor(CardinalDirection direction)
	{
		return direction switch
		{
			CardinalDirection.NORTH => new LargeChunkMapCoordinate(X, Z - 1), 
			CardinalDirection.EAST => new LargeChunkMapCoordinate(X + 1, Z), 
			CardinalDirection.SOUTH => new LargeChunkMapCoordinate(X, Z + 1), 
			CardinalDirection.WEST => new LargeChunkMapCoordinate(X - 1, Z), 
			_ => throw new ArgumentOutOfRangeException("direction"), 
		};
	}

	public bool ContainsSmallChunk(SmallChunkMapCoordinate smallChunk)
	{
		return smallChunk.ToLargeChunkCoordinate() == this;
	}

	public List<SmallChunkMapCoordinate> GetSmallChunksInRadius(int radiusInLargeChunks)
	{
		List<SmallChunkMapCoordinate> list = new List<SmallChunkMapCoordinate>();
		for (int i = -radiusInLargeChunks; i <= radiusInLargeChunks; i++)
		{
			for (int j = -radiusInLargeChunks; j <= radiusInLargeChunks; j++)
			{
				if (Math.Abs(i) + Math.Abs(j) <= radiusInLargeChunks)
				{
					list.AddRange(new LargeChunkMapCoordinate(X + i, Z + j).GetContainedSmallChunks());
				}
			}
		}
		return list;
	}

	public override string ToString()
	{
		return $"LargeChunk(X: {X}, Z: {Z})";
	}

	public static LargeChunkMapCoordinate operator +(LargeChunkMapCoordinate a, LargeChunkMapCoordinate b)
	{
		return new LargeChunkMapCoordinate(a.X + b.X, a.Z + b.Z);
	}

	public static LargeChunkMapCoordinate operator -(LargeChunkMapCoordinate a, LargeChunkMapCoordinate b)
	{
		return new LargeChunkMapCoordinate(a.X - b.X, a.Z - b.Z);
	}

	public static LargeChunkMapCoordinate operator *(LargeChunkMapCoordinate a, int scalar)
	{
		return new LargeChunkMapCoordinate(a.X * scalar, a.Z * scalar);
	}

	public static LargeChunkMapCoordinate operator /(LargeChunkMapCoordinate a, int scalar)
	{
		return new LargeChunkMapCoordinate(a.X / scalar, a.Z / scalar);
	}

	public static LargeChunkMapCoordinate operator %(LargeChunkMapCoordinate a, int modulo)
	{
		return new LargeChunkMapCoordinate(a.X % modulo, a.Z % modulo);
	}

	public static bool operator ==(LargeChunkMapCoordinate left, LargeChunkMapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(LargeChunkMapCoordinate left, LargeChunkMapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(LargeChunkMapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is LargeChunkMapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is LargeChunkMapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (int X, int Z)(LargeChunkMapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator LargeChunkMapCoordinate((int X, int Z) tuple)
	{
		return new LargeChunkMapCoordinate(tuple.X, tuple.Z);
	}
}
