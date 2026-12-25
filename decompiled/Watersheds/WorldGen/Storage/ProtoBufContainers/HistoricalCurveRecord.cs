using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class HistoricalCurveRecord
{
	[ProtoMember(1)]
	public float[] PointsXY { get; set; }
}
