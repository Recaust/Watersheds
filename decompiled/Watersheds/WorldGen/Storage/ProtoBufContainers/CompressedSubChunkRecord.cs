using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class CompressedSubChunkRecord
{
	[ProtoMember(1)]
	public bool IsEmpty { get; set; }

	[ProtoMember(2)]
	public byte[] Bytes { get; set; }
}
