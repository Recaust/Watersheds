using ProtoBuf;
using Vintagestory.API.MathTools;
using Watersheds.BlockEntities;

namespace Watersheds.Network;

[ProtoContract]
public class WellPulleyAnimPacket
{
	[ProtoMember(1)]
	public WellPulleyAnimState AnimationState { get; set; }

	[ProtoMember(2)]
	public float CurrentBucketHeight { get; set; }

	[ProtoMember(3)]
	public int WellDepth { get; set; }

	[ProtoMember(4)]
	public bool IsHoldingInteract { get; set; }

	[ProtoMember(5)]
	public int FirstWaterBlockDepth { get; set; } = -1;

	[ProtoMember(6)]
	public bool IsFirstWaterSaltwater { get; set; }

	[ProtoMember(7)]
	public int PosX { get; set; }

	[ProtoMember(8)]
	public int PosY { get; set; }

	[ProtoMember(9)]
	public int PosZ { get; set; }

	public BlockPos GetBlockPos()
	{
		return new BlockPos(PosX, PosY, PosZ);
	}

	public void SetBlockPos(BlockPos pos)
	{
		PosX = pos.X;
		PosY = pos.Y;
		PosZ = pos.Z;
	}
}
