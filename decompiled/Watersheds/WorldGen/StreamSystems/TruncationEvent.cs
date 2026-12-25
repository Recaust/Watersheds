using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems;

[ProtoContract]
public class TruncationEvent<TCoordinate> where TCoordinate : struct, IChunkCoordinate
{
	[ProtoMember(1)]
	public TCoordinate PreTruncationSourceCoordinate { get; set; }

	[ProtoMember(2)]
	public TCoordinate PostTruncationSourceCoordinate { get; set; }

	[ProtoMember(3)]
	public TCoordinate ConflictCoordinate { get; set; }

	[ProtoMember(4)]
	public TCoordinate StrongerStreamDrainCoordinate { get; set; }

	[ProtoMember(5)]
	public TCoordinate WeakerStreamDrainCoordinate { get; set; }

	[ProtoMember(6)]
	public double OtherStreamTotalFlow { get; set; }

	[ProtoMember(7)]
	public double PreTruncationTotalFlow { get; set; }

	[ProtoMember(8)]
	public double PostTruncationTotalFlow { get; set; }

	[ProtoMember(9)]
	public int PreTruncationLength { get; set; }

	[ProtoMember(10)]
	public int PostTruncationLength { get; set; }
}
