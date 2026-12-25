using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Watersheds.Config;

namespace Watersheds.Groundwater;

public class BlockEntityGroundwater : BlockEntity
{
	private const string SeepWaterBlockCode = "water-still-2";

	private const string FinalWaterBlockCode = "water-still-7";

	private DateTime startTime;

	private long tickListenerId;

	private long particleTickListenerId;

	private bool isSeeping;

	private bool isCleanedUp;

	public BlockPos TargetWaterPos { get; private set; }

	private bool HasSeepDurationElapsed => (DateTime.Now - startTime).TotalSeconds >= WatershedsConfigAccess.GROUNDWATER_DRIP_TIME_SECONDS;

	public override void Initialize(ICoreAPI api)
	{
		base.Initialize(api);
		if (api.Side == EnumAppSide.Server)
		{
			if (!isSeeping)
			{
				StartSeeping();
			}
			else
			{
				ResumeSeepingAfterServerRestart();
			}
		}
		if (api.Side == EnumAppSide.Client && isSeeping)
		{
			StartDrippingParticles();
		}
	}

	private void ResumeSeepingAfterServerRestart()
	{
		if (HasSeepDurationElapsed)
		{
			SpawnWaterAtTarget("water-still-7");
			CleanupAndRemove();
		}
		else
		{
			RegisterSeepTickListener();
		}
	}

	public void SetTargetWaterPos(BlockPos pos)
	{
		TargetWaterPos = pos;
		MarkDirty(redrawOnClient: true);
	}

	private void StartSeeping()
	{
		isSeeping = true;
		startTime = DateTime.Now;
		RegisterSeepTickListener();
		MarkDirty(redrawOnClient: true);
	}

	private void RegisterSeepTickListener()
	{
		int millisecondInterval = (int)(WatershedsConfigAccess.GROUNDWATER_SEEP_INTERVAL_SECONDS * 1000.0);
		tickListenerId = RegisterGameTickListener(OnSeepTick, millisecondInterval);
	}

	private void OnSeepTick(float dt)
	{
		if (!isCleanedUp)
		{
			if (IsTargetBlocked())
			{
				CleanupAndRemove();
			}
			else if (HasSeepDurationElapsed)
			{
				SpawnWaterAtTarget("water-still-7");
				CleanupAndRemove();
			}
			else
			{
				SpawnWaterAtTarget("water-still-2");
			}
		}
	}

	private bool IsTargetBlocked()
	{
		if (TargetWaterPos == null)
		{
			return true;
		}
		Block block = Api.World.BlockAccessor.GetBlock(TargetWaterPos, 1);
		if (block != null)
		{
			return block.BlockMaterial != EnumBlockMaterial.Air;
		}
		return false;
	}

	private void SpawnWaterAtTarget(string waterBlockCode)
	{
		if (isCleanedUp || TargetWaterPos == null)
		{
			return;
		}
		if (IsTargetBlocked())
		{
			CleanupAndRemove();
			return;
		}
		Block block = Api.World.GetBlock(new AssetLocation(waterBlockCode));
		if (block != null)
		{
			Api.World.BlockAccessor.SetBlock(block.BlockId, TargetWaterPos, 2);
			Api.World.BlockAccessor.TriggerNeighbourBlockUpdate(TargetWaterPos);
		}
	}

	private void StartDrippingParticles()
	{
		if (Api.Side == EnumAppSide.Client && isSeeping)
		{
			particleTickListenerId = RegisterGameTickListener(OnClientParticleTick, 500);
		}
	}

	private void StopDrippingParticles()
	{
		if (isSeeping)
		{
			isSeeping = false;
			if (particleTickListenerId != 0L)
			{
				UnregisterGameTickListener(particleTickListenerId);
			}
		}
	}

	private void OnClientParticleTick(float dt)
	{
		if (Api.Side != EnumAppSide.Client)
		{
			return;
		}
		if (IsTargetBlocked())
		{
			StopDrippingParticles();
			return;
		}
		ICoreClientAPI clientApi = Api as ICoreClientAPI;
		Random rand = Api.World.Rand;
		Vec3d offsetTowardTargetFace = GetOffsetTowardTargetFace();
		if (rand.NextDouble() < 0.30000001192092896)
		{
			for (int i = 0; i < 9; i++)
			{
				double x = (double)Pos.X + offsetTowardTargetFace.X + (rand.NextDouble() - 0.5) * 0.5;
				double y = (double)Pos.Y + 0.2 + rand.NextDouble() * 0.6;
				double z = (double)Pos.Z + offsetTowardTargetFace.Z + (rand.NextDouble() - 0.5) * 0.5;
				SpawnDrippingParticle(clientApi, x, y, z);
			}
		}
	}

	private Vec3d GetOffsetTowardTargetFace()
	{
		Vec3d result = new Vec3d(0.5, 0.0, 0.5);
		if (TargetWaterPos == null)
		{
			return result;
		}
		int num = TargetWaterPos.X - Pos.X;
		int num2 = TargetWaterPos.Z - Pos.Z;
		if (num > 0)
		{
			return new Vec3d(0.9, 0.0, 0.5);
		}
		if (num < 0)
		{
			return new Vec3d(0.1, 0.0, 0.5);
		}
		if (num2 > 0)
		{
			return new Vec3d(0.5, 0.0, 0.9);
		}
		if (num2 < 0)
		{
			return new Vec3d(0.5, 0.0, 0.1);
		}
		return result;
	}

	private static void SpawnDrippingParticle(ICoreClientAPI clientApi, double x, double y, double z)
	{
		NatFloat natFloat = NatFloat.createUniform(110f, 0f);
		NatFloat natFloat2 = NatFloat.createUniform(65f, 25f);
		NatFloat natFloat3 = NatFloat.createUniform(215f, 15f);
		NatFloat natFloat4 = NatFloat.createUniform(120f, 20f);
		AdvancedParticleProperties advancedParticleProperties = new AdvancedParticleProperties();
		advancedParticleProperties.HsvaColor = new NatFloat[4] { natFloat, natFloat2, natFloat3, natFloat4 };
		advancedParticleProperties.GravityEffect = NatFloat.createUniform(0.5f, 0.15f);
		advancedParticleProperties.LifeLength = NatFloat.createUniform(1.5f, 0.5f);
		advancedParticleProperties.Velocity = new NatFloat[3]
		{
			NatFloat.createUniform(0f, 0.1f),
			NatFloat.createUniform(0.003f, 0.025f),
			NatFloat.createUniform(0f, 0.15f)
		};
		advancedParticleProperties.Size = NatFloat.createUniform(0.24f, 0.16f);
		advancedParticleProperties.Quantity = NatFloat.createUniform(1f, 0f);
		advancedParticleProperties.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 0.5f);
		advancedParticleProperties.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -100f);
		advancedParticleProperties.ParticleModel = EnumParticleModel.Quad;
		advancedParticleProperties.SwimOnLiquid = true;
		AdvancedParticleProperties advancedParticleProperties2 = advancedParticleProperties;
		advancedParticleProperties2.basePos.Set(x, y, z);
		advancedParticleProperties2.PosOffset = new NatFloat[3]
		{
			NatFloat.createUniform(0f, 0.05f),
			NatFloat.createUniform(0f, 0.05f),
			NatFloat.createUniform(0f, 0.05f)
		};
		clientApi.World.SpawnParticles(advancedParticleProperties2);
	}

	public void CleanupAndRemove()
	{
		if (!isCleanedUp)
		{
			isCleanedUp = true;
			if (tickListenerId != 0L)
			{
				UnregisterGameTickListener(tickListenerId);
			}
			isSeeping = false;
			MarkDirty(redrawOnClient: true);
			Api.World.BlockAccessor.RemoveBlockEntity(Pos);
		}
	}

	public override void OnBlockRemoved()
	{
		base.OnBlockRemoved();
		ICoreAPI api = Api;
		if (api != null && api.Side == EnumAppSide.Client)
		{
			StopDrippingParticles();
		}
	}

	public override void OnBlockUnloaded()
	{
		base.OnBlockUnloaded();
		ICoreAPI api = Api;
		if (api != null && api.Side == EnumAppSide.Client)
		{
			StopDrippingParticles();
		}
	}

	public override void ToTreeAttributes(ITreeAttribute tree)
	{
		base.ToTreeAttributes(tree);
		tree.SetBool("isSeeping", isSeeping);
		tree.SetLong("startTime", startTime.Ticks);
		if (TargetWaterPos != null)
		{
			tree.SetInt("targetX", TargetWaterPos.X);
			tree.SetInt("targetY", TargetWaterPos.Y);
			tree.SetInt("targetZ", TargetWaterPos.Z);
		}
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		base.FromTreeAttributes(tree, worldAccessForResolve);
		bool flag = isSeeping;
		isSeeping = tree.GetBool("isSeeping");
		startTime = new DateTime(tree.GetLong("startTime", 0L));
		if (tree.HasAttribute("targetX"))
		{
			TargetWaterPos = new BlockPos(tree.GetInt("targetX"), tree.GetInt("targetY"), tree.GetInt("targetZ"));
		}
		ICoreAPI api = Api;
		if (api != null && api.Side == EnumAppSide.Client)
		{
			if (flag && !isSeeping)
			{
				StopDrippingParticles();
			}
			else if (isSeeping && !flag)
			{
				StartDrippingParticles();
			}
		}
	}
}
