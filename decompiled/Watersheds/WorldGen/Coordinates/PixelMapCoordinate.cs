using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct PixelMapCoordinate(float x, float z) : IMapCoordinate, IEquatable<IMapCoordinate>, IEquatable<PixelMapCoordinate>
{
	[ProtoMember(1)]
	public float X { get; init; } = x;

	[ProtoMember(2)]
	public float Z { get; init; } = z;

	int IMapCoordinate.X => (int)X;

	int IMapCoordinate.Z => (int)Z;

	public WorldMapCoordinate ToWorldCoordinate(int blockColumnsPerPixel = 1)
	{
		return new WorldMapCoordinate((int)(X * (float)blockColumnsPerPixel), (int)(Z * (float)blockColumnsPerPixel));
	}

	public override string ToString()
	{
		return $"Pixel(X: {X}, Z: {Z})";
	}

	public static PixelMapCoordinate operator +(PixelMapCoordinate a, PixelMapCoordinate b)
	{
		return new PixelMapCoordinate(a.X + b.X, a.Z + b.Z);
	}

	public static PixelMapCoordinate operator -(PixelMapCoordinate a, PixelMapCoordinate b)
	{
		return new PixelMapCoordinate(a.X - b.X, a.Z - b.Z);
	}

	public static PixelMapCoordinate operator *(PixelMapCoordinate a, float scalar)
	{
		return new PixelMapCoordinate(a.X * scalar, a.Z * scalar);
	}

	public static PixelMapCoordinate operator /(PixelMapCoordinate a, float scalar)
	{
		return new PixelMapCoordinate(a.X / scalar, a.Z / scalar);
	}

	public static bool operator ==(PixelMapCoordinate left, PixelMapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(PixelMapCoordinate left, PixelMapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(PixelMapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is PixelMapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is PixelMapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (float X, float Z)(PixelMapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator PixelMapCoordinate((float X, float Z) tuple)
	{
		return new PixelMapCoordinate(tuple.X, tuple.Z);
	}
}
