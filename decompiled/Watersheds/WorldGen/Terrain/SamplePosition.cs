using System;
using ProtoBuf;

namespace Watersheds.WorldGen.Terrain;

[ProtoContract]
public readonly record struct SamplePosition
{
	[ProtoMember(1)]
	public int WorldX { get; init; }

	[ProtoMember(2)]
	public int WorldZ { get; init; }

	[ProtoMember(3)]
	public QuadrantIndex Quadrant { get; init; }

	public SamplePosition(int worldX, int worldZ, QuadrantIndex quadrant)
	{
		WorldX = worldX;
		WorldZ = worldZ;
		Quadrant = quadrant;
	}

	public bool Equals(SamplePosition other)
	{
		if (WorldX == other.WorldX && WorldZ == other.WorldZ)
		{
			return Quadrant == other.Quadrant;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(WorldX, WorldZ, Quadrant);
	}
}
