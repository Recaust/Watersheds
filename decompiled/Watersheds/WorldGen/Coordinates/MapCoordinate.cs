using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Coordinates;

[ProtoContract]
public readonly struct MapCoordinate(int x, int z) : IMapCoordinate, IEquatable<IMapCoordinate>, IEquatable<MapCoordinate>
{
	[ProtoMember(1)]
	public int X { get; init; } = x;

	[ProtoMember(2)]
	public int Z { get; init; } = z;

	public override string ToString()
	{
		return $"({X}, {Z})";
	}

	public static bool operator ==(MapCoordinate left, MapCoordinate right)
	{
		if (left.X == right.X)
		{
			return left.Z == right.Z;
		}
		return false;
	}

	public static bool operator !=(MapCoordinate left, MapCoordinate right)
	{
		return !(left == right);
	}

	public bool Equals(MapCoordinate other)
	{
		if (X == other.X)
		{
			return Z == other.Z;
		}
		return false;
	}

	public bool Equals(IMapCoordinate other)
	{
		if (other is MapCoordinate other2)
		{
			return Equals(other2);
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is MapCoordinate other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(X, Z);
	}

	public static implicit operator (int X, int Z)(MapCoordinate coordinate)
	{
		return (X: coordinate.X, Z: coordinate.Z);
	}

	public static implicit operator MapCoordinate((int X, int Z) tuple)
	{
		return new MapCoordinate(tuple.X, tuple.Z);
	}
}
