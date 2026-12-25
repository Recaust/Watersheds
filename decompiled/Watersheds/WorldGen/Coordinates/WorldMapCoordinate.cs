using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct WorldMapCoordinate(int x, int z) : IMapCoordinate, IEquatable<IMapCoordinate>, IEquatable<WorldMapCoordinate>
{
	[ProtoMember(1)]
	public int X { get; init; } = x;

	[ProtoMember(2)]
	public int Z { get; init; } = z;

	public SmallChunkMapCoordinate ToSmallChunkCoordinate()
	{
		return new SmallChunkMapCoordinate(X / 32, Z / 32);
	}

	public LargeChunkMapCoordinate ToLargeChunkCoordinate()
	{
		return new LargeChunkMapCoordinate(X / 64, Z / 64);
	}

	public MassiveChunkMapCoordinate ToMassiveChunkCoordinate()
	{
		return new MassiveChunkMapCoordinate(X / 128, Z / 128);
	}

	public PixelMapCoordinate ToPixelCoordinate(int blocksPerPixel = 1)
	{
		return new PixelMapCoordinate(X / blocksPerPixel, Z / blocksPerPixel);
	}

	public override string ToString()
	{
		return $"World(X: {X}, Z: {Z})";
	}

	public static WorldMapCoordinate operator +(WorldMapCoordinate a, WorldMapCoordinate b)
	{
		return new WorldMapCoordinate(a.X + b.X, a.Z + b.Z);
	}

	public static WorldMapCoordinate operator -(WorldMapCoordinate a, WorldMapCoordinate b)
	{
		return new WorldMapCoordinate(a.X - b.X, a.Z - b.Z);
	}

	public static WorldMapCoordinate operator *(WorldMapCoordinate a, int scalar)
	{
		return new WorldMapCoordinate(a.X * scalar, a.Z * scalar);
	}

	public static WorldMapCoordinate operator /(WorldMapCoordinate a, int scalar)
	{
		return new WorldMapCoordinate(a.X / scalar, a.Z / scalar);
	}

	public static WorldMapCoordinate operator %(WorldMapCoordinate a, int modulo)
	{
		return new WorldMapCoordinate(a.X % modulo, a.Z % modulo);
	}

	public static bool operator ==(WorldMapCoordinate left, WorldMapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(WorldMapCoordinate left, WorldMapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(WorldMapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is WorldMapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is WorldMapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (int X, int Z)(WorldMapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator WorldMapCoordinate((int X, int Z) tuple)
	{
		return new WorldMapCoordinate(tuple.X, tuple.Z);
	}
}
