using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace Vintagestory.GameContent.Mechanics;

public class BEBehaviorMPWaterWheel : BEBehaviorMPRotor
{
	protected float flowRate;

	protected BlockFacing facing;

	protected float waterDirection;

	protected BEBehaviorRightClickConstructable bebconstructable;

	protected Vec3f flowVec = new Vec3f();

	protected bool blocked;

	protected int diameter = 3;

	protected int suitablePowerSourceBlockCount;

	protected float requiresMinFlowSpeed = 1.5f;

	private MechanicalRotor nextRotor;

	private AssetLocation sound;

	private ItemStack hubStack;

	private readonly Dictionary<string, (string Material, Vec2f Offset)> storedMaterialUvOffsets = new Dictionary<string, (string, Vec2f)>
	{
		["shaft"] = (null, new Vec2f()),
		["hub"] = (null, new Vec2f()),
		["wood"] = (null, new Vec2f()),
		["metal"] = (null, new Vec2f()),
		["metalshaft"] = (null, new Vec2f())
	};

	public override bool RequiresNetworkTick => true;

	protected override AssetLocation Sound => sound;

	protected override float Resistance => 0.003f;

	protected override double AccelerationFactor => 0.05;

	protected override float TargetSpeed => Math.Min(0.3f, flowRate);

	protected override float TorqueFactor => flowRate;

	protected override float TorqueDirection => base.TorqueDirection * waterDirection;

	public override EnumMechanicalPowerConnectorFlags ConnectorFlags
	{
		get
		{
			if (!(PlacedStack?.Block is BlockAxle blockAxle))
			{
				return EnumMechanicalPowerConnectorFlags.Cross;
			}
			return blockAxle.ConnectorFlags;
		}
	}

	protected override float GetSoundVolume()
	{
		return 0.5f + 0.5f * flowRate;
	}

	public BEBehaviorMPWaterWheel(BlockEntity blockentity)
		: base(blockentity)
	{
	}

	public override void Initialize(ICoreAPI api, JsonObject properties)
	{
		bebconstructable = Blockentity.GetBehavior<BEBehaviorRightClickConstructable>();
		BEBehaviorRightClickConstructable bEBehaviorRightClickConstructable = bebconstructable;
		if (bEBehaviorRightClickConstructable != null)
		{
			bEBehaviorRightClickConstructable.OnAttemptConstruct = OnAttemptConstruction;
		}
		facing = ownFacing.Opposite;
		base.Initialize(api, properties);
		sound = new AssetLocation("sounds/block/waterwheel-wood");
		Blockentity.RegisterGameTickListener(CheckWater, 1000);
		diameter = properties["diameter"].AsInt(3);
		requiresMinFlowSpeed = properties["requiresMinFlowSpeed"].AsFloat(1.5f);
		bebconstructable.OnShapeChanged += (CompositeShape _) =>
		{
			updateShape(Api.World);
		};
	}

	public override void OnBlockPlaced(ItemStack byItemStack = null)
	{
		base.OnBlockPlaced(byItemStack);
		updateShape(Api.World);
	}

	protected override CompositeShape GetShape()
	{
		CompositeShape compositeShape = bebconstructable?.shape.Clone();
		if (compositeShape != null)
		{
			compositeShape.SelectiveElements = getWheelElements(compositeShape.SelectiveElements);
		}
		return compositeShape;
	}

	private string[] getWheelElements(string[] elements)
	{
		int num = 0;
		string[] array = new string[1 + elements.Length];
		ReadOnlySpan<string> readOnlySpan = new ReadOnlySpan<string>(elements);
		readOnlySpan.CopyTo(new Span<string>(array).Slice(num, readOnlySpan.Length));
		num += readOnlySpan.Length;
		array[num] = ((BlockMPBase)Block).GetShaftElement(PlacedStack);
		return array;
	}

	protected override void updateShape(IWorldAccessor worldForResolve)
	{
		base.updateShape(worldForResolve);
		if (bebconstructable?.Api != null && (Block as BlockWaterWheel)?.CollisionShape != null)
		{
			refreshRotor(getRotor(Shape.SelectiveElements));
			nextRotor = null;
		}
	}

	private MechanicalRotor getRotor(string[] elements)
	{
		if (rotor != null && ((ReadOnlySpan<string>)elements.AsSpan()).SequenceEqual((ReadOnlySpan<string>)rotor.Geometry.Source.SelectiveElements))
		{
			return rotor;
		}
		if (nextRotor != null && ((ReadOnlySpan<string>)elements.AsSpan()).SequenceEqual((ReadOnlySpan<string>)nextRotor.Geometry.Source.SelectiveElements))
		{
			return nextRotor;
		}
		return ((BlockWaterWheel)Block).CreateRotor(Api, Pos, elements);
	}

	public override bool TryGetMaterialUvOffset(string textureCode, Vec2f offset)
	{
		if (!storedMaterialUvOffsets.TryGetValue(textureCode, out (string, Vec2f) value))
		{
			return base.TryGetMaterialUvOffset(textureCode, offset);
		}
		string text = textureCode switch
		{
			"shaft" => PlacedStack?.Attributes.GetString("wood"), 
			"metalshaft" => PlacedStack?.Attributes.GetString("metal"), 
			"hub" => hubStack?.Collectible?.Variant["metal"], 
			_ => bebconstructable.StoredWildCards.GetValueOrDefault(textureCode), 
		};
		if (text != value.Item1)
		{
			((BlockMPBase)Block).GetMaterialUvOffset((ICoreClientAPI)Api, textureCode, text, value.Item2);
			storedMaterialUvOffsets[textureCode] = (text, value.Item2);
		}
		offset.X = value.Item2.X;
		offset.Y = value.Item2.Y;
		return true;
	}

	public override string GetShaftMaterial(BlockFacing face)
	{
		if (face.Axis != ownFacing.Axis)
		{
			return null;
		}
		return BlockMPBase.GetShaftMaterial(PlacedStack);
	}

	public ItemStack GetHubStack()
	{
		if (hubStack?.Collectible != null)
		{
			return hubStack.Clone();
		}
		return null;
	}

	public void SetHubStack(ItemStack stack)
	{
		hubStack = stack;
		Blockentity.MarkDirty(redrawOnClient: true);
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		base.FromTreeAttributes(tree, worldAccessForResolve);
		hubStack = tree.GetItemstack("hubStack");
		hubStack?.ResolveBlockOrItem(worldAccessForResolve);
	}

	public override void ToTreeAttributes(ITreeAttribute tree)
	{
		base.ToTreeAttributes(tree);
		if (hubStack == null)
		{
			tree.RemoveAttribute("hubStack");
		}
		else
		{
			tree.SetItemstack("hubStack", hubStack);
		}
	}

	public override void OnLoadCollectibleMappings(IWorldAccessor worldForNewMappings, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, int schematicSeed, bool resolveImports)
	{
		base.OnLoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping, schematicSeed, resolveImports);
		ItemStack itemStack = hubStack;
		if (itemStack != null && !itemStack.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings))
		{
			hubStack = null;
		}
	}

	public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping)
	{
		base.OnStoreCollectibleMappings(blockIdMapping, itemIdMapping);
		hubStack?.Collectible?.OnStoreCollectibleMappings(Api.World, new DummySlot(hubStack), blockIdMapping, itemIdMapping);
	}

	public override float GetTorque(long tick, float speed, out float resistance)
	{
		float torque = base.GetTorque(tick, speed, out resistance);
		if (flowRate <= 0f)
		{
			resistance += Resistance;
		}
		return torque;
	}

	public override MechPowerPath[] GetMechPowerExits(MechPowerPath entryDir)
	{
		return new MechPowerPath[2]
		{
			entryDir,
			entryDir.PropagatedClone(entryDir.OutFacing.Opposite, !entryDir.invert, null, Position)
		};
	}

	public bool OnAttemptConstruction(IPlayer byPlayer, BlockSelection blockSel)
	{
		if (bebconstructable.IsComplete)
		{
			return true;
		}
		if (rotor != null)
		{
			string[] wheelElements = getWheelElements(bebconstructable.GetNextShapeElements());
			nextRotor = getRotor(wheelElements);
			if (!nextRotor.CanFit(Api.World, UnwrappedAngleRad, collider.Id))
			{
				(Api as ICoreClientAPI)?.TriggerIngameError(this, "waterwheelblocked", Lang.Get("error-wheel-blocked"));
				return false;
			}
		}
		CheckWater(0f);
		if (suitablePowerSourceBlockCount == 0)
		{
			(Api as ICoreClientAPI)?.TriggerIngameError(this, "waterwheelnowater", Lang.Get("error-wheel-nowater"));
		}
		return true;
	}

	protected void CheckWater(float dt)
	{
		blocked = false;
		if (dt > 0f && rotor != null && Api is ICoreClientAPI coreClientAPI && CurrentSpeed == 0f && coreClientAPI.World.Player?.CurrentBlockSelection?.Position == Pos && IsMotionLoaded)
		{
			double unwrappedAngleRad = UnwrappedAngleRad;
			blocked = rotor.GetMotionFraction(Api.World, unwrappedAngleRad, unwrappedAngleRad + Math.PI * 2.0, collider.Id) < 1.0;
		}
		bool flag = !bebconstructable.IsComplete;
		suitablePowerSourceBlockCount = 0;
		flowVec.Set(0f, 0f, 0f);
		BlockFacing cW = facing.GetCW();
		int x = cW.Normali.X;
		int z = cW.Normali.Z;
		FastVec3f vec = new FastVec3f(facing.Normalf);
		int num = diameter / 2;
		if (num < 1)
		{
			flowRate = 0f;
			return;
		}
		float num2 = 0f;
		BlockPos blockPos = new BlockPos(Pos.dimension);
		FastVec3i fastVec3i = new FastVec3i(-1, -1, -1);
		FastVec3i pos = new FastVec3i(-1, -1, -1);
		Block block = null;
		Block block2 = null;
		int num3 = 4 + num * 4;
		for (int i = 0; i < num3; i++)
		{
			int num4 = (int)(GameMath.Sin((float)Math.PI * 2f * (float)i / (float)num3) * ((float)num + 0.5f));
			int num5 = (int)(GameMath.Cos((float)Math.PI * 2f * (float)i / (float)num3) * ((float)num + 0.5f));
			int num6 = num4 * z;
			num4 *= x;
			blockPos.Set(Pos.X + num4, Pos.Y + num5, Pos.Z + num6);
			Block block3 = Api.World.BlockAccessor.GetBlock(blockPos, 2);
			if (block3 is IBlockFlowing { IsStill: false } blockFlowing && getFlowSpeed(block3) > requiresMinFlowSpeed)
			{
				FastVec3f pushVector = blockFlowing.GetPushVector(blockPos);
				num2 += new FastVec3f(num4, num5, num6).Normalize().Cross(vec).Dot(pushVector);
				suitablePowerSourceBlockCount++;
				pos.Set(blockPos);
				block2 = block3;
				if (block == null)
				{
					fastVec3i.Set(blockPos);
					block = block3;
				}
			}
		}
		num2 *= (float)num;
		if (num2 > 0f)
		{
			block2 = block;
			pos = fastVec3i;
		}
		BlockBehaviorFiniteSpreadingLiquid blockBehaviorFiniteSpreadingLiquid = block2?.GetBehavior<BlockBehaviorFiniteSpreadingLiquid>();
		if (Api.Side == EnumAppSide.Server && blockBehaviorFiniteSpreadingLiquid != null)
		{
			IBlockAccessor blockAccessor = Api.World.BlockAccessor;
			blockPos.Set(pos);
			Block block4 = blockAccessor.GetBlock(blockPos, 1);
			BlockPos blockPos2 = blockPos.Copy();
			BlockFacing[] aLLFACES = BlockFacing.ALLFACES;
			foreach (BlockFacing blockFacing in aLLFACES)
			{
				blockFacing.IterateThruFacingOffsets(blockPos2);
				if (blockFacing != BlockFacing.UP && (blockFacing == BlockFacing.DOWN || blockBehaviorFiniteSpreadingLiquid.CanSpreadIntoBlock(block2, block4, blockPos, blockPos2, blockFacing, Api.World)))
				{
					ReplaceRapidWater(blockPos2);
				}
			}
			foreach (PosAndDist item in blockBehaviorFiniteSpreadingLiquid.FindDownwardPaths(Api.World, blockPos, block2))
			{
				if (blockBehaviorFiniteSpreadingLiquid.CanSpreadIntoBlock(block2, block4, blockPos, item.pos, item.pos.FacingFrom(blockPos), Api.World))
				{
					if (blockAccessor.GetBlock(item.pos, 2).BlockId == 0)
					{
						blockAccessor.SetBlock(blockBehaviorFiniteSpreadingLiquid.GetLessLiquidBlockId(Api.World, item.pos, block2), item.pos, 2);
					}
					ReplaceRapidWater(item.pos);
				}
			}
		}
		flowRate = Math.Abs(num2 * 750f);
		if (flowRate > 0f)
		{
			waterDirection = -Math.Sign(num2);
		}
		if (flag)
		{
			flowRate = 0f;
			flowVec.Set(0f, 0f, 0f);
		}
	}

	protected bool ReplaceRapidWater(BlockPos pos)
	{
		Block block = Api.World.BlockAccessor.GetBlock(pos, 2);
		BlockBehaviorFiniteSpreadingLiquid behavior = block.GetBehavior<BlockBehaviorFiniteSpreadingLiquid>();
		if (behavior != null && block.LiquidCode == "water")
		{
			if (!behavior.multiplySpread)
			{
				string text = block.Code.FirstCodePart();
				text = "water" + block.Code.Path.Substring(text.Length);
				Block? block2 = Api.World.GetBlock(new AssetLocation(block.Code.Domain, text));
				int blockId = block2?.Id ?? 0;
				Api.World.BlockAccessor.SetBlock(blockId, pos, 2);
				block2.OnNeighbourBlockChange(Api.World, pos, pos);
				Api.World.BlockAccessor.TriggerNeighbourBlockUpdate(pos);
			}
			return true;
		}
		return false;
	}

	public override MechanicalNetwork CreateJoinAndDiscoverNetwork(BlockFacing powerOutFacing)
	{
		MechanicalNetwork mechanicalNetwork = base.CreateJoinAndDiscoverNetwork(powerOutFacing);
		if (powerOutFacing != facing || mechanicalNetwork == null)
		{
			return mechanicalNetwork;
		}
		BlockFacing opposite = powerOutFacing.Opposite;
		MechPowerPath propagatePath = new MechPowerPath(opposite, GearedRatio, Position, GetPropagationDirection() != opposite, AngleTransform);
		if (!spreadTo(Api, mechanicalNetwork, Position.AddCopy(opposite), propagatePath, out var missingChunkPos))
		{
			mechanicalNetwork.AwaitChunkThenDiscover(missingChunkPos);
			manager.testFullyLoaded(mechanicalNetwork);
		}
		return mechanicalNetwork;
	}

	private float getFlowSpeed(Block block)
	{
		return block.Attributes?["flowspeed"].AsFloat() ?? 0f;
	}

	protected bool blockedBy(Block block, BlockPos pos, BlockFacing face)
	{
		if (block.SideIsSolid(pos, face.Index))
		{
			blocked = true;
			flowRate = 0f;
			return true;
		}
		return false;
	}

	public override void GetBlockInfo(IPlayer forPlayer, StringBuilder sb)
	{
		if (!bebconstructable.IsComplete)
		{
			sb.AppendLine(Lang.Get("waterwheel-construction-step-with-stage-current-and-total", bebconstructable.CurrentCompletedStage, bebconstructable.Stages));
			if (blocked)
			{
				sb.AppendLine(Lang.Get("Wheel is blocked, make sure the entire wheel is free from solid blocks."));
			}
		}
		else
		{
			if (blocked)
			{
				sb.AppendLine(Lang.Get("Wheel is blocked, make sure the entire wheel is free from solid blocks."));
			}
			else
			{
				sb.AppendLine(Lang.Get("waterwheel-suitable-power-source-blocks-nearby-blockamount", suitablePowerSourceBlockCount));
			}
			if (Api.World.EntityDebugMode)
			{
				sb.AppendLine("<font color='#ccc'>flow vector= " + flowVec?.ToString() + "</font>");
				sb.AppendLine("<font color='#ccc'>torque= " + TorqueFactor + "</font>");
				sb.AppendLine("<font color='#ccc'>targetspeed= " + TargetSpeed + "</font>");
				sb.AppendLine("<font color='#ccc'>flowrate = " + flowRate + "</font>");
			}
		}
		base.GetBlockInfo(forPlayer, sb);
	}
}
