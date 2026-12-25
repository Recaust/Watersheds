using ProtoBuf;

namespace Watersheds.WorldGen.Water;

[ProtoContract]
public class StreamWaterEntry
{
	[ProtoMember(1)]
	public byte LocalX { get; set; }

	[ProtoMember(2)]
	public int WorldY { get; set; }

	[ProtoMember(3)]
	public byte LocalZ { get; set; }

	[ProtoMember(4)]
	public float PushX { get; set; }

	[ProtoMember(5)]
	public float PushY { get; set; }

	[ProtoMember(6)]
	public float PushZ { get; set; }

	[ProtoMember(7)]
	public float StreamWidth { get; set; }

	public StreamWaterEntry()
	{
	}

	public StreamWaterEntry(byte localX, int worldY, byte localZ, float pushX, float pushY, float pushZ, float widthFactor)
	{
		LocalX = localX;
		WorldY = worldY;
		LocalZ = localZ;
		PushX = pushX;
		PushY = pushY;
		PushZ = pushZ;
		StreamWidth = widthFactor;
	}
}
