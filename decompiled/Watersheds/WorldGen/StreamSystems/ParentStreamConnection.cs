using ProtoBuf;

namespace Watersheds.WorldGen.StreamSystems;

[ProtoContract]
public class ParentStreamConnection
{
	[ProtoMember(1)]
	public int ParentScaleStableId { get; set; }

	[ProtoMember(2)]
	public int ParentDrainX { get; set; }

	[ProtoMember(3)]
	public int ParentDrainZ { get; set; }

	public ChunkScale ParentScale => ChunkScaleExtensions.FromStableId(ParentScaleStableId);

	public ParentStreamConnection()
	{
	}

	public ParentStreamConnection(ChunkScale parentScale, (int X, int Z) parentDrain)
	{
		ParentScaleStableId = parentScale.StableId();
		(ParentDrainX, ParentDrainZ) = parentDrain;
	}

	public bool Matches(ChunkScale scale, (int X, int Z) drain)
	{
		if (ParentScaleStableId == scale.StableId() && ParentDrainX == drain.X)
		{
			return ParentDrainZ == drain.Z;
		}
		return false;
	}
}
