using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class CompressedLayerRecord
{
	[ProtoMember(1)]
	public int Width { get; set; }

	[ProtoMember(2)]
	public int Height { get; set; }

	[ProtoMember(3)]
	public int NumChunksX { get; set; }

	[ProtoMember(4)]
	public int NumChunksY { get; set; }

	[ProtoMember(5)]
	public List<CompressedSubChunkRecord> SubChunks { get; set; }
}
