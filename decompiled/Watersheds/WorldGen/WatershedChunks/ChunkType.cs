using ProtoBuf;

namespace Watersheds.WorldGen.WatershedChunks;

[ProtoContract]
public enum ChunkType
{
	[ProtoEnum(Name = "PRE_GENERATION")]
	PRE_GENERATION,
	[ProtoEnum(Name = "LAND")]
	LAND,
	[ProtoEnum(Name = "DRAIN")]
	DRAIN,
	[ProtoEnum(Name = "OUT_OF_BOUNDS")]
	OUT_OF_BOUNDS,
	[ProtoEnum(Name = "RIVER_DRAIN")]
	RIVER_DRAIN,
	[ProtoEnum(Name = "STREAM_DRAIN")]
	STREAM_DRAIN
}
