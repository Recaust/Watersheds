using ProtoBuf;

namespace Watersheds.WorldGen.Terrain;

[ProtoContract]
public enum QuadrantIndex
{
	[ProtoEnum]
	NW,
	[ProtoEnum]
	NE,
	[ProtoEnum]
	SW,
	[ProtoEnum]
	SE
}
