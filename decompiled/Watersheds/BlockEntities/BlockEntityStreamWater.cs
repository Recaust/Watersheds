using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Watersheds.BlockEntities;

public class BlockEntityStreamWater : BlockEntity, ITemperatureSensitive
{
	private const float DefaultMediumWidthFactor = 0.5f;

	public Vec3d PushVector { get; set; }

	public float WidthFactor { get; set; }

	public bool IsHot => false;

	public BlockEntityStreamWater()
	{
		PushVector = new Vec3d(0.0, 0.0, 0.0);
		WidthFactor = 0.5f;
	}

	public override void CreateBehaviors(Block block, IWorldAccessor worldForResolve)
	{
		Block = block;
	}

	public override void ToTreeAttributes(ITreeAttribute tree)
	{
		base.ToTreeAttributes(tree);
		if (PushVector != null)
		{
			tree.SetDouble("pushX", PushVector.X);
			tree.SetDouble("pushY", PushVector.Y);
			tree.SetDouble("pushZ", PushVector.Z);
		}
		tree.SetFloat("widthFactor", WidthFactor);
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		base.FromTreeAttributes(tree, worldAccessForResolve);
		double x = tree.GetDouble("pushX", 0.05);
		double y = tree.GetDouble("pushY");
		double z = tree.GetDouble("pushZ");
		PushVector = new Vec3d(x, y, z);
		WidthFactor = tree.GetFloat("widthFactor", 0.5f);
	}

	public void CoolNow(float amountRel, OnStackToCool onStackToCoolCallback)
	{
	}
}
