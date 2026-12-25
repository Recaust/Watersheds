using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.WorldGen.Water;

[ProtoContract]
public class StreamWaterChunkData
{
	[ProtoMember(1)]
	public int Version { get; set; } = 1;

	[ProtoMember(2)]
	public List<StreamWaterEntry> StreamWaterList { get; set; } = new List<StreamWaterEntry>();

	public StreamWaterChunkData()
	{
	}

	public StreamWaterChunkData(List<StreamWaterEntry> entries)
	{
		StreamWaterList = entries;
	}
}
