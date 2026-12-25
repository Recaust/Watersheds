using System;
using System.Diagnostics;
using System.Threading;
using HarmonyLib;
using Microsoft.Data.Sqlite;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Watersheds.BlockEntities;
using Watersheds.Blocks;
using Watersheds.Commands;
using Watersheds.Config;
using Watersheds.GUI;
using Watersheds.Groundwater;
using Watersheds.Network;
using Watersheds.Patches;
using Watersheds.Profiling;
using Watersheds.WorldGen;
using Watersheds.WorldGen.GenMapsReplacement;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds;

public class WatershedsMod : ModSystem
{
	private Harmony harmony;

	public ICoreAPI api;

	public ICoreServerAPI serverAPI;

	public ICoreClientAPI clientAPI;

	public WatershedGeneration watershedGeneration;

	public WatershedsGenMaps watershedsGenMaps;

	public WatershedsGenTerra watershedsGenTerra;

	public GenTerraSampler terrainSampler;

	private WatershedChunkDatabase watershedChunkDatabase;

	public WorkUnitVisualizationWindow workUnitVisualizationWindow;

	public LargeChunkVisualizationWindow largeChunkVisualizationWindow;

	public MassiveChunkVisualizationWindow massiveChunkVisualizationWindow;

	private Stopwatch startupToFirstChunkTimer;

	private bool _didPlaceBlockHandlerRegistered;

	public MapLayerBase LandformsGenerator => watershedsGenMaps?.landformsGen;

	public MapLayerBase TerrainUpheavalGenerator => watershedsGenMaps?.upheavelGen;

	public MapLayerBase OceanDepthGenerator => watershedsGenMaps?.oceanGen;

	public MapLayerBase CoastalGenerator => watershedsGenMaps?.coastalGen;

	public MapLayerBase ClimateZoneGenerator => watershedsGenMaps?.climateGen;

	public static SemaphoreSlim ThreadLimiter { get; private set; }

	public static WatershedsMod Instance { get; set; } = null;

	public static int MaxThreads { get; set; }

	public static string ModVersion { get; private set; } = "";

	public static int SeaLevel => (Instance?.api?.World?.SeaLevel).GetValueOrDefault();

	public static bool IsTerraPretyLoaded { get; private set; }

	public static bool IsTerraPretyRiversGen { get; private set; }

	public static bool IsSeaLevelRiseEffectDisabled => IsTerraPretyLoaded;

	public static bool IsRiversLoaded { get; private set; }

	public static bool IsRealisticBiomeGenerationLoaded { get; private set; }

	public static bool IsWilderlandsSeaLevelLoaded { get; private set; }

	public static bool IsBiomesLoaded { get; private set; }

	public override double ExecuteOrder()
	{
		return 0.0;
	}

	public WatershedsMod()
	{
		if (Instance == null)
		{
			Instance = this;
		}
	}

	public override bool ShouldLoad(EnumAppSide side)
	{
		return true;
	}

	public override void Start(ICoreAPI api)
	{
		this.api = api ?? throw new ArgumentNullException("api");
		ModVersion = Mod?.Info?.Version ?? "";
		api.Logger.Event("WatershedsMod: Setting up the watershed model.");
		api.Logger.Event("WatershedsMod: We may cause a harmless landform error here while Watersheds gets attached to the vintage story code.");
		harmony = new Harmony("WatershedsMod") ?? throw new InvalidOperationException("Failed to create Harmony instance");
		RegisterBlockAndEntityClasses(api);
		DetectInstalledCompatibilityMods();
		harmony.PatchAll();
		WorldgenPauseCoordination.TryPatch(harmony, api.Logger);
		InitializeRiversCompatibility(api);
		InitializeRealisticBiomeGenerationCompatibility(api);
		if (api.Side == EnumAppSide.Server)
		{
			RegisterWellPulleyAnimationChannel((api as ICoreServerAPI).Network);
		}
	}

	private static void RegisterBlockAndEntityClasses(ICoreAPI api)
	{
		api.RegisterBlockClass("BlockWellPulley", typeof(BlockWellPulley));
		api.RegisterBlockEntityClass("StreamWater", typeof(BlockEntityStreamWater));
		api.RegisterBlockEntityClass("WellPulley", typeof(BlockEntityWellPulley));
		api.RegisterBlockEntityClass("BlockEntityGroundwater", typeof(BlockEntityGroundwater));
		api.RegisterBlockEntityBehaviorClass("Watersheds.BlockEntities.BEBehaviorPulley", typeof(BEBehaviorPulley));
	}

	private static void DetectInstalledCompatibilityMods()
	{
		IsTerraPretyLoaded = AccessTools.TypeByName("TerraPrety.LandformHeights.LandformHeightNoise") != null;
		IsTerraPretyRiversGen = IsTerraPretyLoaded && AccessTools.TypeByName("TerraPrety.Rivers.CoastMap") != null;
		IsRiversLoaded = AccessTools.TypeByName("Rivers.RiversApi") != null;
		IsRealisticBiomeGenerationLoaded = AccessTools.TypeByName("RealisticBiomeGeneration.RealisticBiomeGenerationModSystem") != null;
		IsWilderlandsSeaLevelLoaded = AccessTools.TypeByName("WilderlandsCustomSeaLevel.WilderlandsCustomSeaLevelMod") != null;
		IsBiomesLoaded = AccessTools.TypeByName("Biomes.BiomesModSystem") != null;
	}

	private void InitializeRiversCompatibility(ICoreAPI api)
	{
		if (IsRiversLoaded)
		{
			if (RiversCompatibility.Initialize(harmony))
			{
				api.Logger.Event("WatershedsMod: Combining Rivers mod with Watersheds.");
				return;
			}
			IsRiversLoaded = false;
			api.Logger.Warning("WatershedsMod: Rivers mod detected but the compatability failed.");
		}
	}

	private void InitializeRealisticBiomeGenerationCompatibility(ICoreAPI api)
	{
		if (IsRealisticBiomeGenerationLoaded)
		{
			if (RealisticBiomeGenerationCompatibility.Initialize(harmony))
			{
				api.Logger.Event("WatershedsMod: Hooking Watersheds into Realistic Biome Generation.");
				return;
			}
			IsRealisticBiomeGenerationLoaded = false;
			api.Logger.Warning("WatershedsMod: Realistic Biome Generation detected but the compatability failed.");
		}
	}

	private static void RegisterWellPulleyAnimationChannel(IServerNetworkAPI network)
	{
		network.RegisterChannel("wellpulleyanim").RegisterMessageType<WellPulleyAnimPacket>();
	}

	public override void StartServerSide(ICoreServerAPI serverAPI)
	{
		this.serverAPI = serverAPI ?? throw new ArgumentNullException("serverAPI");
		PartiallyLitChunkFixPatch.Initialize(serverAPI);
		new WatershedsConfigAccess(api);
		watershedsGenMaps = serverAPI.ModLoader.GetModSystem<WatershedsGenMaps>() ?? throw new InvalidOperationException("Failed to get WatershedsGenMaps");
		watershedsGenTerra = serverAPI.ModLoader.GetModSystem<WatershedsGenTerra>() ?? throw new InvalidOperationException("Failed to get WatershedsGenTerra");
		serverAPI.Event.OnTrySpawnEntity += PreventNonFishStreamSpawnPatch.OnTrySpawnEntity;
		if (IsRiversLoaded)
		{
			RiversCompatibility.RegisterEvents(serverAPI);
		}
		if (IsBiomesLoaded && !BiomesCompatibility.Initialize(serverAPI))
		{
			IsBiomesLoaded = false;
		}
		watershedChunkDatabase = new WatershedChunkDatabase(api);
		if (!WorkUnitConfigLockIn.ApplyToWorld(serverAPI, watershedChunkDatabase.ValidateOrStoreWorkUnitConfig()))
		{
			serverAPI.Server.ShutDown();
			return;
		}
		MaxThreads = CalculateGenerationThreadBudget(serverAPI);
		ThreadLimiter = new SemaphoreSlim(MaxThreads, MaxThreads);
		MeanderingAlgorithm.NonFinitePointLogger = serverAPI.Logger.Warning;
		terrainSampler = new GenTerraSampler(serverAPI, watershedsGenTerra);
		startupToFirstChunkTimer = Stopwatch.StartNew();
		watershedGeneration = new WatershedGeneration(serverAPI, watershedsGenTerra, startupToFirstChunkTimer, watershedChunkDatabase, terrainSampler);
		WatershedsModCommands watershedsModCommands = new WatershedsModCommands(api, this);
		watershedsModCommands.RegisterCommands();
		if (WatershedsConfigAccess.GROUNDWATER_ENABLED)
		{
			RegisterGroundwaterDetection(serverAPI);
		}
	}

	private static int CalculateGenerationThreadBudget(ICoreServerAPI serverAPI)
	{
		if (!serverAPI.Server.Config.HostedMode)
		{
			return Math.Clamp(Environment.ProcessorCount - 2, 1, 10);
		}
		return Math.Min(Environment.ProcessorCount, 4);
	}

	public override void StartClientSide(ICoreClientAPI clientAPI)
	{
		this.clientAPI = clientAPI;
		new WatershedsConfigAccess(api);
		clientAPI.Network.RegisterChannel("wellpulleyanim").RegisterMessageType<WellPulleyAnimPacket>().SetMessageHandler((WellPulleyAnimPacket packet) =>
		{
			if (clientAPI.World.BlockAccessor.GetBlockEntity(packet.GetBlockPos()) is BlockEntityWellPulley blockEntityWellPulley)
			{
				blockEntityWellPulley.OnAnimationPacket(packet);
			}
		});
	}

	private void RegisterGroundwaterDetection(ICoreServerAPI api)
	{
		foreach (Block block in api.World.Blocks)
		{
			if (GroundwaterStructure.IsValidGroundwaterBlock(block))
			{
				BlockBehavior[] blockBehaviors = block.BlockBehaviors;
				int num = 0;
				BlockBehavior[] array = new BlockBehavior[1 + blockBehaviors.Length];
				ReadOnlySpan<BlockBehavior> readOnlySpan = new ReadOnlySpan<BlockBehavior>(blockBehaviors);
				readOnlySpan.CopyTo(new Span<BlockBehavior>(array).Slice(num, readOnlySpan.Length));
				num += readOnlySpan.Length;
				array[num] = new BlockBehaviorGroundwaterDetector(block);
				block.BlockBehaviors = array;
			}
		}
		api.Event.DidPlaceBlock += OnDidPlaceBlockForGroundwater;
		_didPlaceBlockHandlerRegistered = true;
	}

	private void OnDidPlaceBlockForGroundwater(IServerPlayer byPlayer, int oldBlockId, BlockSelection blockSel, ItemStack byItemStack)
	{
		ICoreServerAPI coreServerAPI = serverAPI;
		if (coreServerAPI == null || blockSel?.Position == null)
		{
			return;
		}
		BlockPos position = blockSel.Position;
		BlockPos[] adjacentPositions = GroundwaterStructure.GetAdjacentPositions(position);
		foreach (BlockPos position2 in adjacentPositions)
		{
			if (coreServerAPI.World.BlockAccessor.GetBlockEntity(position2) is BlockEntityGroundwater blockEntityGroundwater && TargetsPosition(blockEntityGroundwater, position))
			{
				blockEntityGroundwater.CleanupAndRemove();
			}
		}
	}

	private static bool TargetsPosition(BlockEntityGroundwater groundwaterEntity, BlockPos placedPos)
	{
		BlockPos targetWaterPos = groundwaterEntity.TargetWaterPos;
		if (targetWaterPos != null && targetWaterPos.X == placedPos.X && targetWaterPos.Y == placedPos.Y)
		{
			return targetWaterPos.Z == placedPos.Z;
		}
		return false;
	}

	public override void Dispose()
	{
		try
		{
			if (Instance == this)
			{
				Instance = null;
			}
			if (serverAPI?.Event != null)
			{
				serverAPI.Event.OnTrySpawnEntity -= PreventNonFishStreamSpawnPatch.OnTrySpawnEntity;
				if (_didPlaceBlockHandlerRegistered)
				{
					serverAPI.Event.DidPlaceBlock -= OnDidPlaceBlockForGroundwater;
					_didPlaceBlockHandlerRegistered = false;
				}
			}
			if (harmony != null)
			{
				harmony.UnpatchAll("WatershedsMod");
				harmony = null;
			}
			watershedChunkDatabase = null;
			if (watershedGeneration != null)
			{
				watershedGeneration.Dispose();
				watershedGeneration = null;
			}
			if (ThreadLimiter != null)
			{
				ThreadLimiter.Dispose();
				ThreadLimiter = null;
			}
			DisposeStaticStateSurvivingWorldTransitions();
			ResetHarmonyPatchGuards();
			SqliteConnection.ClearAllPools();
			ResetProfilingAccumulators();
			watershedsGenMaps = null;
			watershedsGenTerra = null;
			api = null;
			serverAPI = null;
			clientAPI = null;
			GC.SuppressFinalize(this);
			base.Dispose();
		}
		catch (Exception ex)
		{
			api?.Logger.Error("Error during WatershedsMod disposal: " + ex.Message);
			throw;
		}
	}

	private static void DisposeStaticStateSurvivingWorldTransitions()
	{
		WatershedsConfigAccess.Instance = null;
		WorkUnitConfigLockIn.Reset();
		WorkUnitConfigLock.Clear();
		Mapping.ThreadSafeRegionCache.Dispose();
		PartiallyLitChunkFixPatch.Dispose();
		TerrainGenerationLib.DisposeContextCache();
		WatershedsFairWarpNoise.ClearCache();
	}

	private static void ResetHarmonyPatchGuards()
	{
		NoiseLandformsLoadGuard.Reset();
		TerraPretyLoadLandformsGuard.Reset();
		TerraPretyConstructorGuard.Reset();
		TerraPretyThreadSafeState.Reset();
		TerraPretyCoastField.Reset();
		TerraPretyCoastMapBridge.Reset();
		RiversCompatibility.Reset();
		RealisticBiomeGenerationCompatibility.Reset();
		BiomesCompatibility.Reset();
	}

	private static void ResetProfilingAccumulators()
	{
		GlobalWorkCoordinatorProfiler.Reset();
		GlobalWorkUnitProfiler.Reset();
		GlobalTerrainSampleProfiler.Reset();
		GCAllocationProfiler.Reset();
	}
}
