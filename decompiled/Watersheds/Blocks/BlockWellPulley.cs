using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Watersheds.BlockEntities;

namespace Watersheds.Blocks;

public class BlockWellPulley : Block
{
	public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
	{
		BlockEntityWellPulley blockEntityWellPulley = world.BlockAccessor.GetBlockEntity(blockSel.Position) as BlockEntityWellPulley;
		if (byPlayer.Entity.Controls.CtrlKey)
		{
			return HandleCtrlHeldInteraction(blockEntityWellPulley);
		}
		bool flag = blockEntityWellPulley?.HasRopeAttached ?? false;
		bool flag2 = IsHoldingRope(byPlayer);
		bool flag3 = byPlayer.InventoryManager.ActiveHotbarSlot?.Empty ?? true;
		if (BlockEntityWellPulley.IsAttachableBucket(byPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack) && blockEntityWellPulley != null && !blockEntityWellPulley.BucketSlot.Empty)
		{
			return true;
		}
		if (!flag2 && blockEntityWellPulley != null && blockEntityWellPulley.TryHandleBucketInteraction(byPlayer))
		{
			return true;
		}
		bool flag4 = base.OnBlockInteractStart(world, byPlayer, blockSel);
		if ((flag4 & flag3 & flag) && !(blockEntityWellPulley?.HasRopeAttached ?? false))
		{
			RefreshPulleyVisuals(world, blockSel.Position);
		}
		else if (flag2 && !flag)
		{
			NotifyPulleyWhenRopeAttaches(world, blockEntityWellPulley, blockSel.Position);
		}
		return flag4;
	}

	private static bool HandleCtrlHeldInteraction(BlockEntityWellPulley pulley)
	{
		if (pulley != null && pulley.CanOperateBucket)
		{
			return pulley.HandleBucketOperation(isStarting: true);
		}
		return false;
	}

	private static bool IsHoldingRope(IPlayer byPlayer)
	{
		return byPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible?.Code?.Path == "rope";
	}

	private static void RefreshPulleyVisuals(IWorldAccessor world, BlockPos position)
	{
		world.BlockAccessor.MarkBlockDirty(position);
		world.BlockAccessor.MarkBlockEntityDirty(position);
	}

	private static void NotifyPulleyWhenRopeAttaches(IWorldAccessor world, BlockEntityWellPulley pulley, BlockPos position)
	{
		world.Api.Event.RegisterCallback((float _) =>
		{
			BlockEntityWellPulley blockEntityWellPulley = pulley;
			if (blockEntityWellPulley != null && blockEntityWellPulley.HasRopeAttached)
			{
				pulley.OnRopeAttached();
				RefreshPulleyVisuals(world, position);
			}
		}, 200);
	}

	public override bool OnBlockInteractStep(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
	{
		if (byPlayer.Entity.Controls.CtrlKey && world.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityWellPulley blockEntityWellPulley)
		{
			if (world.Side == EnumAppSide.Server)
			{
				blockEntityWellPulley.ContinueBucketOperation();
			}
			return true;
		}
		if (byPlayer.Entity.Controls.CtrlKey)
		{
			return false;
		}
		return base.OnBlockInteractStep(secondsUsed, world, byPlayer, blockSel);
	}

	public override void OnBlockInteractStop(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
	{
		if (world.Side == EnumAppSide.Server && world.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityWellPulley blockEntityWellPulley)
		{
			if (byPlayer.Entity.Controls.CtrlKey)
			{
				blockEntityWellPulley.StopBucketOperation();
			}
			else
			{
				blockEntityWellPulley.ResetInteraction();
			}
		}
		if (!byPlayer.Entity.Controls.CtrlKey)
		{
			base.OnBlockInteractStop(secondsUsed, world, byPlayer, blockSel);
		}
	}
}
