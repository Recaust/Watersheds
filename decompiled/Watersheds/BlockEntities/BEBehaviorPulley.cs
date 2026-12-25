using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace Watersheds.BlockEntities;

public class BEBehaviorPulley : BlockEntityBehavior
{
	private ClothManager clothManager;

	public bool HasRopeAttached => clothManager?.GetClothSystemAttachedToBlock(Blockentity.Pos) != null;

	public BEBehaviorPulley(BlockEntity blockentity)
		: base(blockentity)
	{
	}

	public override void Initialize(ICoreAPI api, JsonObject properties)
	{
		base.Initialize(api, properties);
		clothManager = api.ModLoader.GetModSystem<ClothManager>();
	}
}
