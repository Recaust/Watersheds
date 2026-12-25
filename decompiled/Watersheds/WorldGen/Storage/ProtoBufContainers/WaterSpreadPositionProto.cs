using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class WaterSpreadPositionProto
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public int X { get; set; }

	[ProtoMember(3)]
	public int Y { get; set; }

	[ProtoMember(4)]
	public int Z { get; set; }

	[ProtoMember(5)]
	public int WaterLevel { get; set; }

	[ProtoMember(6)]
	public int ChunkY { get; set; }

	public WaterSpreadPositionProto()
	{
		Version = 11;
	}

	public WaterSpreadPositionProto(int x, int y, int z, int waterLevel, int chunkY)
	{
		Version = 11;
		X = x;
		Y = y;
		Z = z;
		WaterLevel = waterLevel;
		ChunkY = chunkY;
	}
}
