using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;
using Watersheds.Network;

namespace Watersheds.BlockEntities;

public class BlockEntityWellPulley : BlockEntity, ITexPositionSource
{
	private const float ROPE_PULLEY_Y_OFFSET = 0.5315f;

	private const float ROPE_TO_BUCKET_TOP = 0.75f;

	private const float BUCKET_RAISED_Y_OFFSET = -0.3f;

	private const float BUCKET_BOTTOM_CLEARANCE = 0.5f;

	private const float FALLBACK_TRAVEL_DISTANCE = 5f;

	private const int MAX_BUCKET_DEPTH = 15;

	private const float DROP_SPEED = 12f;

	private const float RAISE_SPEED = 3f;

	private const int SERVER_ANIMATION_TICK_MS = 50;

	private const int CLIENT_ANIMATION_TICK_MS = 16;

	private const int ROPE_STATE_POLL_MS = 500;

	private const int PULLEY_SOUND_DEBOUNCE_MS = 600;

	private const float BUCKET_FILL_LITRES = 10f;

	private const int WATER_ITEMS_PER_LITRE = 100;

	private ICoreClientAPI capi;

	private MeshData ropeMesh;

	private MeshData bucketMesh;

	private MeshData bucketRopeMesh;

	private ITexPositionSource blockTexPosSource;

	private InventoryGeneric inventory;

	private bool lastKnownRopeState;

	private long checkRopeListenerId;

	private int wellDepth;

	private float currentBucketDepthFactor;

	private long animationTickListenerId;

	private long clientAnimationTickListenerId;

	private bool isHoldingInteract;

	private bool isCurrentlyInteracting;

	private bool hasCompletedCycle;

	private long lastPulleySoundTime;

	private int firstWaterBlockDepth = -1;

	private bool isFirstWaterSaltwater;

	private bool isHydrateOrDiedrateWater;

	private string hydrateOrDiedrateWaterPortionCode = "";

	private bool hasPlayedSplashSound;

	private float animationTargetDepthFactor;

	public ItemSlot BucketSlot => inventory?[0];

	public WellPulleyAnimState AnimationState { get; private set; }

	public bool CanOperateBucket
	{
		get
		{
			if (HasRopeAttached && !BucketSlot.Empty)
			{
				if (AnimationState != WellPulleyAnimState.Idle && AnimationState != WellPulleyAnimState.InWater)
				{
					return AnimationState == WellPulleyAnimState.Paused;
				}
				return true;
			}
			return false;
		}
	}

	public bool IsBucketAnimating
	{
		get
		{
			WellPulleyAnimState animationState = AnimationState;
			if (animationState == WellPulleyAnimState.Lowering || animationState == WellPulleyAnimState.Raising)
			{
				return true;
			}
			return false;
		}
	}

	public bool IsBucketInWater => AnimationState == WellPulleyAnimState.InWater;

	public bool HasReleasedInteractSinceStart { get; private set; } = true;

	private float BucketTravelDistance
	{
		get
		{
			if (wellDepth <= 0)
			{
				return 5f;
			}
			return (float)wellDepth - 0.5f;
		}
	}

	private float CurrentBucketYOffset => -0.3f - currentBucketDepthFactor * BucketTravelDistance;

	public TextureAtlasPosition this[string textureCode] => blockTexPosSource?[textureCode];

	public Size2i AtlasSize => blockTexPosSource?.AtlasSize ?? new Size2i(1, 1);

	public bool HasRopeAttached => GetBehavior<BEBehaviorPulley>()?.HasRopeAttached ?? false;

	internal static bool IsAttachableBucket(ItemStack stack)
	{
		if (stack?.Collectible is BlockLiquidContainerBase { AllowHeldLiquidTransfer: not false, IsTopOpened: not false } blockLiquidContainerBase)
		{
			return blockLiquidContainerBase.CapacityLitres < 20f;
		}
		return false;
	}

	public override void Initialize(ICoreAPI api)
	{
		base.Initialize(api);
		capi = api as ICoreClientAPI;
		if (inventory == null)
		{
			inventory = new InventoryGeneric(1, "wellpulley-bucket-" + Pos, api);
		}
		InventoryGeneric inventoryGeneric = inventory;
		if (inventoryGeneric != null)
		{
			inventoryGeneric.SlotModified += OnSlotModified;
		}
		if (capi != null)
		{
			Block block = Api.World.BlockAccessor.GetBlock(Pos);
			if (block != null)
			{
				blockTexPosSource = capi.Tesselator.GetTextureSource(block);
			}
			if (inventory != null && !BucketSlot.Empty)
			{
				GenBucketMesh();
				RefreshShape();
			}
		}
		if (HasRopeAttached)
		{
			StartRopeMonitoring();
		}
	}

	public void OnAnimationPacket(WellPulleyAnimPacket packet)
	{
		if (Api.Side == EnumAppSide.Client)
		{
			WellPulleyAnimState animationState = AnimationState;
			AnimationState = packet.AnimationState;
			wellDepth = packet.WellDepth;
			isHoldingInteract = packet.IsHoldingInteract;
			firstWaterBlockDepth = packet.FirstWaterBlockDepth;
			isFirstWaterSaltwater = packet.IsFirstWaterSaltwater;
			if (animationState != AnimationState)
			{
				BeginClientAnimationForState(animationState, packet);
			}
			else if (AnimationState == WellPulleyAnimState.Paused)
			{
				currentBucketDepthFactor = packet.CurrentBucketHeight;
				animationTargetDepthFactor = packet.CurrentBucketHeight;
			}
			SyncClientAnimationTickerToState();
			Api.World.BlockAccessor.MarkBlockDirty(Pos);
		}
	}

	private void BeginClientAnimationForState(WellPulleyAnimState previousState, WellPulleyAnimPacket packet)
	{
		switch (AnimationState)
		{
		case WellPulleyAnimState.Lowering:
			if (previousState == WellPulleyAnimState.Idle && clientAnimationTickListenerId == 0L)
			{
				currentBucketDepthFactor = packet.CurrentBucketHeight;
			}
			animationTargetDepthFactor = 1f;
			hasPlayedSplashSound = false;
			break;
		case WellPulleyAnimState.InWater:
			currentBucketDepthFactor = 1f;
			animationTargetDepthFactor = 1f;
			break;
		case WellPulleyAnimState.Raising:
			if ((previousState == WellPulleyAnimState.InWater || previousState == WellPulleyAnimState.Paused) ? true : false)
			{
				currentBucketDepthFactor = packet.CurrentBucketHeight;
			}
			animationTargetDepthFactor = 0f;
			break;
		case WellPulleyAnimState.Paused:
			currentBucketDepthFactor = packet.CurrentBucketHeight;
			animationTargetDepthFactor = packet.CurrentBucketHeight;
			break;
		case WellPulleyAnimState.Idle:
			currentBucketDepthFactor = 0f;
			animationTargetDepthFactor = 0f;
			break;
		}
	}

	private void SyncClientAnimationTickerToState()
	{
		if (IsBucketAnimating)
		{
			StartClientAnimationTicker();
		}
		else
		{
			StopClientAnimationTicker();
		}
	}

	private void SendAnimationPacket()
	{
		if (Api.Side == EnumAppSide.Server)
		{
			WellPulleyAnimPacket wellPulleyAnimPacket = new WellPulleyAnimPacket
			{
				AnimationState = AnimationState,
				CurrentBucketHeight = currentBucketDepthFactor,
				WellDepth = wellDepth,
				IsHoldingInteract = isHoldingInteract,
				FirstWaterBlockDepth = firstWaterBlockDepth,
				IsFirstWaterSaltwater = isFirstWaterSaltwater
			};
			wellPulleyAnimPacket.SetBlockPos(Pos);
			(Api as ICoreServerAPI).Network.GetChannel("wellpulleyanim").BroadcastPacket(wellPulleyAnimPacket);
		}
	}

	private void StartRopeMonitoring()
	{
		if (checkRopeListenerId != 0L)
		{
			return;
		}
		checkRopeListenerId = Api.Event.RegisterGameTickListener((float dt) =>
		{
			bool hasRopeAttached = HasRopeAttached;
			if (hasRopeAttached != lastKnownRopeState)
			{
				lastKnownRopeState = hasRopeAttached;
				RefreshShape();
				if (!hasRopeAttached)
				{
					StopRopeMonitoring();
				}
			}
		}, 500);
	}

	private void StopRopeMonitoring()
	{
		if (checkRopeListenerId != 0L)
		{
			Api.Event.UnregisterGameTickListener(checkRopeListenerId);
			checkRopeListenerId = 0L;
		}
	}

	public void OnRopeAttached()
	{
		lastKnownRopeState = true;
		StartRopeMonitoring();
	}

	private void OnSlotModified(int slotId)
	{
		if (capi != null && slotId == 0)
		{
			GenBucketMesh();
			Api.World.BlockAccessor.MarkBlockDirty(Pos);
		}
	}

	private void GenRopeMesh()
	{
		if (capi == null)
		{
			return;
		}
		Block block = Api.World.BlockAccessor.GetBlock(Pos);
		if (block != null)
		{
			string orientation = block.LastCodePart();
			string text = SpooledShapeForOrientation(orientation, out var rotation);
			AssetLocation shapePath = AssetLocation.Create("shapes/" + text + ".json", "watersheds");
			Shape shape = Shape.TryGet(Api, shapePath);
			if (shape != null)
			{
				capi.Tesselator.TesselateShape("wellpulleyRope", shape, out ropeMesh, this, rotation, 0, 0, 0);
			}
		}
	}

	private static string SpooledShapeForOrientation(string orientation, out Vec3f rotation)
	{
		rotation = new Vec3f();
		switch (orientation)
		{
		case "north":
			rotation.Y = 180f;
			return "block/wood/wellpulley/wall-spooled";
		case "east":
			rotation.Y = 90f;
			return "block/wood/wellpulley/wall-spooled";
		case "south":
			return "block/wood/wellpulley/wall-spooled";
		case "west":
			rotation.Y = 270f;
			return "block/wood/wellpulley/wall-spooled";
		default:
			return "block/wood/wellpulley/ceiling-spooled";
		}
	}

	private void GenBucketMesh()
	{
		if (capi == null || inventory == null || BucketSlot.Empty)
		{
			return;
		}
		ItemStack itemstack = BucketSlot.Itemstack;
		if (itemstack?.Collectible == null)
		{
			return;
		}
		bucketMesh = null;
		IContainedMeshSource collectibleInterface = itemstack.Collectible.GetCollectibleInterface<IContainedMeshSource>();
		if (collectibleInterface != null)
		{
			bucketMesh = collectibleInterface.GenMesh(BucketSlot, capi.BlockTextureAtlas, Pos);
			if (bucketMesh != null)
			{
				TranslateToCurrentBucketDepth(bucketMesh);
				ApplyLightAffectedRenderFlags(bucketMesh);
			}
		}
		else if (itemstack.Block != null)
		{
			MeshData defaultBlockMesh = capi.TesselatorManager.GetDefaultBlockMesh(itemstack.Block);
			if (defaultBlockMesh != null)
			{
				bucketMesh = defaultBlockMesh.Clone();
				TranslateToCurrentBucketDepth(bucketMesh);
			}
		}
		GenBucketRopeMesh();
	}

	private void TranslateToCurrentBucketDepth(MeshData mesh)
	{
		mesh.Translate(0f, CurrentBucketYOffset, 0f);
	}

	private static void ApplyLightAffectedRenderFlags(MeshData mesh)
	{
		mesh.CustomInts = new CustomMeshDataPartInt(mesh.FlagsCount)
		{
			Count = mesh.FlagsCount
		};
		mesh.CustomInts.Values.Fill(268435456);
		mesh.CustomFloats = new CustomMeshDataPartFloat(mesh.FlagsCount * 2)
		{
			Count = mesh.FlagsCount * 2
		};
	}

	private void GenBucketRopeMesh()
	{
		if (capi == null || inventory == null || BucketSlot.Empty || !HasRopeAttached)
		{
			bucketRopeMesh = null;
			return;
		}
		Block block = Api.World.GetBlock(new AssetLocation("game:supportrope-one-new"));
		ModSystemSupportBeamPlacer modSystem = Api.ModLoader.GetModSystem<ModSystemSupportBeamPlacer>();
		MeshData[] orCreateBeamMeshes = modSystem.getOrCreateBeamMeshes(block, partialEnds: false);
		if (orCreateBeamMeshes == null || orCreateBeamMeshes.Length == 0)
		{
			bucketRopeMesh = null;
			return;
		}
		Vec3f vec3f = new Vec3f(0.5f, 0.5315f, 0.5f);
		Vec3f vec3f2 = new Vec3f(0.5f, CurrentBucketYOffset + 0.75f, 0.5f);
		bucketRopeMesh = ModSystemSupportBeamPlacer.generateMesh(vec3f, vec3f2, BlockFacing.UP, orCreateBeamMeshes, 0f);
	}

	private int DetectWellDepth()
	{
		firstWaterBlockDepth = -1;
		isFirstWaterSaltwater = false;
		isHydrateOrDiedrateWater = false;
		for (int i = 1; i <= 15; i++)
		{
			Block block = Api.World.BlockAccessor.GetBlock(Pos.DownCopy(i));
			if (block == null)
			{
				continue;
			}
			if (firstWaterBlockDepth == -1)
			{
				TryRecordFirstWaterBlock(block, i);
			}
			if (IsSolidCollisionBlock(block))
			{
				if (firstWaterBlockDepth > 0 && firstWaterBlockDepth < i)
				{
					return firstWaterBlockDepth;
				}
				if (i <= 1)
				{
					return 0;
				}
				return i - 1;
			}
		}
		if (firstWaterBlockDepth > 0)
		{
			return firstWaterBlockDepth;
		}
		return 15;
	}

	private void TryRecordFirstWaterBlock(Block block, int depth)
	{
		string text = block.Code?.Path;
		if (text != null)
		{
			if (text.StartsWith("wellwater"))
			{
				hydrateOrDiedrateWaterPortionCode = BuildHydrateOrDiedrateWaterPortionCode(text);
				isHydrateOrDiedrateWater = true;
				firstWaterBlockDepth = depth;
			}
			else if (text.StartsWith("water"))
			{
				firstWaterBlockDepth = depth;
				isFirstWaterSaltwater = false;
			}
			else if (text.StartsWith("saltwater"))
			{
				firstWaterBlockDepth = depth;
				isFirstWaterSaltwater = true;
			}
		}
	}

	private static string BuildHydrateOrDiedrateWaterPortionCode(string blockCode)
	{
		string text = "hydrateordiedrate:wellwaterportion-";
		if (blockCode.Contains("muddy"))
		{
			text += "muddy";
		}
		else if (blockCode.Contains("poisoned"))
		{
			text += "poisoned";
		}
		else if (blockCode.Contains("tainted"))
		{
			text += "tainted";
		}
		if (blockCode.Contains("fresh"))
		{
			text += "fresh";
		}
		else if (blockCode.Contains("salt"))
		{
			text += "salt";
		}
		return text;
	}

	private static bool IsSolidCollisionBlock(Block block)
	{
		if (block.Id != 0 && block.CollisionBoxes != null)
		{
			return block.CollisionBoxes.Length != 0;
		}
		return false;
	}

	public bool HandleBucketOperation(bool isStarting)
	{
		if (!isStarting)
		{
			return false;
		}
		if (hasCompletedCycle && !HasReleasedInteractSinceStart)
		{
			return false;
		}
		if (AnimationState == WellPulleyAnimState.Idle && !isCurrentlyInteracting)
		{
			return TryStartBucketOperation();
		}
		ContinueBucketOperation();
		return true;
	}

	private bool TryStartBucketOperation()
	{
		if (!CanOperateBucket || AnimationState != WellPulleyAnimState.Idle)
		{
			return false;
		}
		if (!HasReleasedInteractSinceStart && isCurrentlyInteracting)
		{
			return false;
		}
		isCurrentlyInteracting = true;
		hasCompletedCycle = false;
		HasReleasedInteractSinceStart = false;
		hasPlayedSplashSound = false;
		wellDepth = DetectWellDepth();
		if (Api.Side == EnumAppSide.Client)
		{
			BeginPredictiveLoweringOnClient();
			return true;
		}
		if (Api.Side == EnumAppSide.Server)
		{
			if (wellDepth == 0)
			{
				AnimationState = WellPulleyAnimState.InWater;
				currentBucketDepthFactor = 0f;
				MarkDirty(redrawOnClient: true);
				SendAnimationPacket();
				return true;
			}
			AnimationState = WellPulleyAnimState.Lowering;
			currentBucketDepthFactor = 0f;
			StartServerAnimationTicker();
			MarkDirty(redrawOnClient: true);
			SendAnimationPacket();
		}
		return true;
	}

	private void BeginPredictiveLoweringOnClient()
	{
		AnimationState = WellPulleyAnimState.Lowering;
		currentBucketDepthFactor = 0f;
		animationTargetDepthFactor = 1f;
		StartClientAnimationTicker();
		Api.World.BlockAccessor.MarkBlockDirty(Pos);
	}

	public void ContinueBucketOperation()
	{
		if (Api.Side != EnumAppSide.Server)
		{
			return;
		}
		WellPulleyAnimState animationState = AnimationState;
		if ((animationState == WellPulleyAnimState.InWater || animationState == WellPulleyAnimState.Paused) ? true : false)
		{
			AnimationState = WellPulleyAnimState.Raising;
			isHoldingInteract = true;
			StartServerAnimationTicker();
			MarkDirty(redrawOnClient: true);
			SendAnimationPacket();
		}
		else if (AnimationState == WellPulleyAnimState.Raising)
		{
			if (currentBucketDepthFactor >= 0.1f)
			{
				PlayPulleyCreakDebounced();
			}
			isHoldingInteract = true;
		}
	}

	private void PlayPulleyCreakDebounced()
	{
		long elapsedMilliseconds = Api.World.ElapsedMilliseconds;
		if (elapsedMilliseconds - lastPulleySoundTime >= 600)
		{
			Api.World.PlaySoundAt(new AssetLocation("watersheds:sounds/429215__michaelgillighan__14-polea"), Pos, 0.0, null, randomizePitch: false);
			lastPulleySoundTime = elapsedMilliseconds;
		}
	}

	public void StopBucketOperation()
	{
		if (Api.Side == EnumAppSide.Server)
		{
			HasReleasedInteractSinceStart = true;
			isHoldingInteract = false;
			if (AnimationState == WellPulleyAnimState.Raising)
			{
				AnimationState = WellPulleyAnimState.Paused;
				MarkDirty(redrawOnClient: true);
				SendAnimationPacket();
			}
			else if (AnimationState == WellPulleyAnimState.Idle && hasCompletedCycle)
			{
				isCurrentlyInteracting = false;
			}
		}
	}

	public void ResetInteraction()
	{
		if (Api.Side == EnumAppSide.Server)
		{
			isCurrentlyInteracting = false;
			isHoldingInteract = false;
			HasReleasedInteractSinceStart = true;
			if (AnimationState == WellPulleyAnimState.Idle)
			{
				hasCompletedCycle = false;
			}
		}
	}

	private void FillBucketFromWater()
	{
		if (Api.Side != EnumAppSide.Server || firstWaterBlockDepth <= 0 || BucketSlot.Empty || !(BucketSlot.Itemstack?.Block is BlockLiquidContainerBase blockLiquidContainerBase))
		{
			return;
		}
		ItemStack content = blockLiquidContainerBase.GetContent(BucketSlot.Itemstack);
		if (content != null)
		{
			blockLiquidContainerBase.SetContent(BucketSlot.Itemstack, null);
		}
		Item item = Api.World.GetItem(new AssetLocation(ResolveWaterPortionCode()));
		if (item != null)
		{
			ItemStack liquidStack = new ItemStack(item, 1000);
			int num = blockLiquidContainerBase.TryPutLiquid(BucketSlot.Itemstack, liquidStack, 10f);
			if (num > 0)
			{
				BucketSlot.MarkDirty();
				MarkDirty(redrawOnClient: true);
				Api.World.BlockAccessor.MarkBlockEntityDirty(Pos);
			}
		}
	}

	private string ResolveWaterPortionCode()
	{
		if (isHydrateOrDiedrateWater)
		{
			return hydrateOrDiedrateWaterPortionCode;
		}
		if (!isFirstWaterSaltwater)
		{
			return "waterportion";
		}
		return "saltwaterportion";
	}

	private void StartServerAnimationTicker()
	{
		if (animationTickListenerId == 0L)
		{
			animationTickListenerId = RegisterGameTickListener(OnAnimationTick, 50);
		}
	}

	private void StopServerAnimationTicker()
	{
		if (animationTickListenerId != 0L)
		{
			UnregisterGameTickListener(animationTickListenerId);
			animationTickListenerId = 0L;
		}
	}

	private void StartClientAnimationTicker()
	{
		if (clientAnimationTickListenerId == 0L)
		{
			clientAnimationTickListenerId = RegisterGameTickListener(OnClientAnimationTick, 16);
		}
	}

	private void StopClientAnimationTicker()
	{
		if (clientAnimationTickListenerId != 0L)
		{
			UnregisterGameTickListener(clientAnimationTickListenerId);
			clientAnimationTickListenerId = 0L;
		}
	}

	private void OnAnimationTick(float dt)
	{
		if (Api.Side == EnumAppSide.Server)
		{
			bool flag = false;
			switch (AnimationState)
			{
			case WellPulleyAnimState.Lowering:
				flag = TickServerLowering(dt);
				break;
			case WellPulleyAnimState.Raising:
				flag = TickServerRaising(dt);
				break;
			default:
				StopServerAnimationTicker();
				break;
			}
			if (flag)
			{
				MarkDirty(redrawOnClient: true);
				SendAnimationPacket();
			}
		}
	}

	private bool TickServerLowering(float dt)
	{
		currentBucketDepthFactor += dt * (12f / BucketTravelDistance);
		if (currentBucketDepthFactor < 1f)
		{
			return false;
		}
		currentBucketDepthFactor = 1f;
		AnimationState = WellPulleyAnimState.InWater;
		StopServerAnimationTicker();
		FillBucketFromWater();
		return true;
	}

	private bool TickServerRaising(float dt)
	{
		if (!isHoldingInteract)
		{
			AnimationState = WellPulleyAnimState.Paused;
			return true;
		}
		currentBucketDepthFactor -= dt * (3f / BucketTravelDistance);
		if (currentBucketDepthFactor > 0f)
		{
			return false;
		}
		currentBucketDepthFactor = 0f;
		AnimationState = WellPulleyAnimState.Idle;
		isCurrentlyInteracting = false;
		hasCompletedCycle = true;
		StopServerAnimationTicker();
		return true;
	}

	private void OnClientAnimationTick(float dt)
	{
		if (Api.Side == EnumAppSide.Client && IsBucketAnimating)
		{
			bool flag = AnimationState == WellPulleyAnimState.Lowering;
			float num = (flag ? 12f : 3f) / BucketTravelDistance;
			float num2 = (flag ? 1f : (-1f));
			float previousDepthFactor = currentBucketDepthFactor;
			currentBucketDepthFactor += dt * num * num2;
			if (flag)
			{
				PlaySplashIfBucketEnteredWater(previousDepthFactor);
				currentBucketDepthFactor = Math.Min(currentBucketDepthFactor, animationTargetDepthFactor);
			}
			else
			{
				currentBucketDepthFactor = Math.Max(currentBucketDepthFactor, animationTargetDepthFactor);
			}
			if (bucketMesh != null && capi != null)
			{
				GenBucketMesh();
				Api.World.BlockAccessor.MarkBlockDirty(Pos);
			}
		}
	}

	private void PlaySplashIfBucketEnteredWater(float previousDepthFactor)
	{
		if (firstWaterBlockDepth > 0 && !hasPlayedSplashSound)
		{
			float num = (-0.3f + (float)firstWaterBlockDepth) / BucketTravelDistance;
			if (previousDepthFactor < num && currentBucketDepthFactor >= num)
			{
				Api.World.PlaySoundAt(new AssetLocation("game:sounds/environment/largesplash2"), Pos.DownCopy(firstWaterBlockDepth), 0.0, null, randomizePitch: false);
				hasPlayedSplashSound = true;
			}
		}
	}

	public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessThreadTesselator)
	{
		bool hasRopeAttached = HasRopeAttached;
		if (hasRopeAttached != lastKnownRopeState)
		{
			lastKnownRopeState = hasRopeAttached;
			if (Api?.World?.BlockAccessor != null)
			{
				Api.World.BlockAccessor.MarkBlockDirty(Pos);
			}
		}
		if (hasRopeAttached)
		{
			if (ropeMesh == null && capi != null)
			{
				GenRopeMesh();
			}
			if (ropeMesh != null)
			{
				mesher.AddMeshData(ropeMesh);
			}
		}
		else if (ropeMesh != null)
		{
			ropeMesh = null;
		}
		if (inventory != null && !BucketSlot.Empty)
		{
			if (bucketMesh == null && capi != null)
			{
				GenBucketMesh();
			}
			if (bucketRopeMesh != null)
			{
				mesher.AddMeshData(bucketRopeMesh);
			}
			if (bucketMesh != null)
			{
				mesher.AddMeshData(bucketMesh);
			}
		}
		return false;
	}

	public void RefreshShape()
	{
		if (Api?.World?.BlockAccessor != null && Pos != null)
		{
			Api.World.BlockAccessor.MarkBlockEntityDirty(Pos);
			Api.World.BlockAccessor.MarkBlockDirty(Pos);
		}
	}

	public bool TryHandleBucketInteraction(IPlayer byPlayer)
	{
		ItemSlot activeHotbarSlot = byPlayer.InventoryManager.ActiveHotbarSlot;
		ItemStack itemstack = activeHotbarSlot.Itemstack;
		if (itemstack?.Collectible?.Code?.Path == "rope")
		{
			return false;
		}
		if (AnimationState != WellPulleyAnimState.Idle)
		{
			ShowBucketBusyError();
			return true;
		}
		if (activeHotbarSlot.Empty && !BucketSlot.Empty)
		{
			GiveBucketToPlayer(byPlayer);
			return true;
		}
		if (IsAttachableBucket(itemstack) && BucketSlot.Empty)
		{
			return TryTakeBucketFromHand(byPlayer, activeHotbarSlot, itemstack);
		}
		return false;
	}

	private void ShowBucketBusyError()
	{
		if (capi != null)
		{
			string text;
			if (IsBucketInWater)
			{
				text = Lang.Get("watersheds:wellpulley-raisebucketfirst");
			}
			else
			{
				text = (IsBucketAnimating ? Lang.Get("watersheds:wellpulley-waitbucketstop") : Lang.Get("watersheds:wellpulley-finishraising"));
			}
			capi.TriggerIngameError(this, "bucketbusy", text);
		}
	}

	private void GiveBucketToPlayer(IPlayer byPlayer)
	{
		if (!byPlayer.InventoryManager.TryGiveItemstack(BucketSlot.Itemstack, slotNotifyEffect: true))
		{
			Api.World.SpawnItemEntity(BucketSlot.Itemstack, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
		}
		if (BucketSlot.Itemstack.Block?.Sounds?.Place != null)
		{
			Api.World.PlaySoundAt(BucketSlot.Itemstack.Block.Sounds.Place, Pos, -0.5, byPlayer);
		}
		BucketSlot.Itemstack = null;
		bucketMesh?.Clear();
		bucketMesh = null;
		MarkDirty(redrawOnClient: true);
		RefreshShape();
	}

	private bool TryTakeBucketFromHand(IPlayer byPlayer, ItemSlot handSlot, ItemStack handStack)
	{
		if (handSlot.TryPutInto(Api.World, BucketSlot) <= 0)
		{
			return false;
		}
		handSlot.MarkDirty();
		MarkDirty(redrawOnClient: true);
		GenBucketMesh();
		RefreshShape();
		if (handStack.Block?.Sounds?.Place != null)
		{
			Api.World.PlaySoundAt(handStack.Block.Sounds.Place, Pos, -0.5, byPlayer);
		}
		return true;
	}

	public override void OnBlockRemoved()
	{
		base.OnBlockRemoved();
		StopRopeMonitoring();
		InventoryGeneric inventoryGeneric = inventory;
		if (inventoryGeneric != null)
		{
			inventoryGeneric.SlotModified -= OnSlotModified;
		}
		if (!BucketSlot.Empty)
		{
			Api.World.SpawnItemEntity(BucketSlot.Itemstack, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
			BucketSlot.Itemstack = null;
		}
	}

	public override void ToTreeAttributes(ITreeAttribute tree)
	{
		base.ToTreeAttributes(tree);
		if (inventory != null)
		{
			ITreeAttribute treeAttribute = new TreeAttribute();
			inventory.ToTreeAttributes(treeAttribute);
			tree["inventory"] = treeAttribute;
		}
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		base.FromTreeAttributes(tree, worldAccessForResolve);
		ICoreAPI coreAPI = Api ?? worldAccessForResolve.Api;
		if (inventory == null && coreAPI != null)
		{
			inventory = new InventoryGeneric(1, "wellpulley-bucket-" + Pos, coreAPI);
		}
		if (tree.HasAttribute("inventory") && inventory != null && tree["inventory"] is ITreeAttribute tree2)
		{
			inventory.FromTreeAttributes(tree2);
			inventory.ResolveBlocksOrItems();
		}
		ICoreAPI api = Api;
		if (api != null && api.Side == EnumAppSide.Server)
		{
			ResetServerAnimationStateAfterLoad();
		}
		if (inventory != null && !BucketSlot.Empty)
		{
			ICoreAPI api2 = Api;
			if (api2 != null && api2.Side == EnumAppSide.Server)
			{
				MarkDirty(redrawOnClient: true);
			}
			ICoreAPI api3 = Api;
			if (api3 != null && api3.Side == EnumAppSide.Client && capi != null)
			{
				GenBucketMesh();
				RefreshShape();
			}
		}
	}

	private void ResetServerAnimationStateAfterLoad()
	{
		AnimationState = WellPulleyAnimState.Idle;
		wellDepth = 0;
		currentBucketDepthFactor = 0f;
		isHoldingInteract = false;
		isCurrentlyInteracting = false;
		hasCompletedCycle = false;
		HasReleasedInteractSinceStart = true;
		StopServerAnimationTicker();
	}
}
