using System;
using System.Diagnostics;
using Vintagestory.API.Server;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.Water;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkCoordinator;

namespace Watersheds.WorldGen;

public class WatershedGeneration : IDisposable
{
	public ICoreServerAPI api;

	public WatershedsGenTerra genTerra;

	public WatershedChunkStorage chunkStorage;

	private readonly GenTerraSampler terrainSampler;

	private readonly object workCoordinatorLock = new object();

	public static readonly int FIRST_FLOW_STAGE_INDEX = 2;

	private bool firstChunkProcessed;

	private bool firstChunkSeen;

	private readonly Stopwatch startupTimer;

	public CrossChunkWaterSpreadingSystem CrossChunkWaterSpreading { get; private set; }

	public StreamColumnHandoff StreamColumnHandoff { get; private set; }

	public WorkCoordinator WorkCoordinator => GetOrCreateWorkCoordinator();

	public WorkCoordinator WorkCoordinatorIfStarted { get; private set; }

	public WavefrontViabilityGate ViabilityGate { get; }

	public WatershedGeneration(ICoreServerAPI api, WatershedsGenTerra genTerra, Stopwatch startupTimer, WatershedChunkDatabase watershedChunkDatabase, GenTerraSampler terrainSampler)
	{
		this.api = api;
		this.genTerra = genTerra;
		this.startupTimer = startupTimer;
		this.terrainSampler = terrainSampler;
		chunkStorage = new WatershedChunkStorage(watershedChunkDatabase, this);
		CrossChunkWaterSpreading = new CrossChunkWaterSpreadingSystem(api);
		StreamColumnHandoff = new StreamColumnHandoff(api);
		ViabilityGate = new WavefrontViabilityGate(this);
		this.api.Event.ServerSuspend += OnServerSuspend;
		this.api.Event.ServerResume += OnServerResume;
	}

	public void AddWatershedChunkEvent(IChunkColumnGenerateRequest request)
	{
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(request.ChunkX, request.ChunkZ);
		if (!firstChunkSeen)
		{
			firstChunkSeen = true;
		}
		SmallWatershedChunk smallWatershedChunk = EnsureSmallChunkToCeiling(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		if (smallWatershedChunk != null && !firstChunkProcessed)
		{
			firstChunkProcessed = true;
			startupTimer.Stop();
			api.Logger.Notification($"Watersheds time between launch and first chunk generation: {startupTimer.ElapsedMilliseconds}ms");
		}
	}

	private bool IsChunkInWorldBounds(int chunkX, int chunkZ, ChunkScale scale)
	{
		int num = scale.SmallChunksPerAxis();
		int num2 = chunkX * num;
		int num3 = chunkZ * num;
		int num4 = num2 + num - 1;
		int num5 = num3 + num - 1;
		if (num2 >= 0 && num4 < api.WorldManager.MapSizeX / 32 && num3 >= 0)
		{
			return num5 < api.WorldManager.MapSizeZ / 32;
		}
		return false;
	}

	public TryFindChunkResult TryFindChunkWithCoordinates(SmallChunkMapCoordinate chunkMapCoordinate, out SmallWatershedChunk watershedChunk)
	{
		if (!IsChunkInWorldBounds(chunkMapCoordinate.X, chunkMapCoordinate.Z, ChunkScale.Small))
		{
			watershedChunk = null;
			return TryFindChunkResult.OutOfBounds;
		}
		SmallWatershedChunk small = chunkStorage.GetSmall((X: chunkMapCoordinate.X, Z: chunkMapCoordinate.Z));
		if (small == null)
		{
			watershedChunk = null;
			return TryFindChunkResult.NotYetCreated;
		}
		watershedChunk = small;
		if (chunkMapCoordinate != watershedChunk.Coordinate)
		{
			api.Logger.Debug($"Found chunk at X:{chunkMapCoordinate.X}, Z:{chunkMapCoordinate.Z}. Stored coordinates: X:{watershedChunk.Coordinate.X}, Z:{watershedChunk.Coordinate.Z}");
		}
		return TryFindChunkResult.Found;
	}

	private WorkCoordinator GetOrCreateWorkCoordinator()
	{
		if (WorkCoordinatorIfStarted != null)
		{
			return WorkCoordinatorIfStarted;
		}
		lock (workCoordinatorLock)
		{
			if (WorkCoordinatorIfStarted != null)
			{
				return WorkCoordinatorIfStarted;
			}
			WorkCoordinatorIfStarted = new WorkCoordinator(this, chunkStorage, api, genTerra.RegionSize, terrainSampler);
			return WorkCoordinator;
		}
	}

	public SmallWatershedChunk EnsureSmallChunkComplete(int chunkX, int chunkZ)
	{
		if (!IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Small))
		{
			return null;
		}
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		return orCreateWorkCoordinator.EnsureSmallChunkComplete(chunkX, chunkZ);
	}

	public SmallWatershedChunk EnsureSmallChunkToCeiling(int chunkX, int chunkZ)
	{
		if (!IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Small))
		{
			return null;
		}
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		int num = ViabilityGate.ComputeSmallCeiling(chunkX, chunkZ);
		if (num == WorkUnitDefinitions.SMALL_FINAL_PREPARATION)
		{
			ViabilityGate.EnsureReachableApronsForValidationSet(chunkX, chunkZ, ChunkScale.Small);
		}
		return orCreateWorkCoordinator.EnsureSmallChunkAtWorkUnit(chunkX, chunkZ, num);
	}

	public LargeWatershedChunk EnsureLargeChunkComplete(int chunkX, int chunkZ)
	{
		if (!IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Large))
		{
			return null;
		}
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		return orCreateWorkCoordinator.EnsureLargeChunkComplete(chunkX, chunkZ);
	}

	public LargeWatershedChunk EnsureLargeChunkToCeiling(int chunkX, int chunkZ)
	{
		if (!IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Large))
		{
			return null;
		}
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		int num = ViabilityGate.ComputeLargeCeiling(chunkX, chunkZ);
		if (num == WorkUnitDefinitions.LARGE_FINAL_PREPARATION)
		{
			ViabilityGate.EnsureReachableApronsForValidationSet(chunkX, chunkZ, ChunkScale.Large);
		}
		return orCreateWorkCoordinator.EnsureLargeChunkAtWorkUnit(chunkX, chunkZ, num);
	}

	public MassiveWatershedChunk EnsureMassiveChunkToCeiling(int chunkX, int chunkZ)
	{
		if (!IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Massive))
		{
			return null;
		}
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		int num = ViabilityGate.ComputeMassiveCeiling(chunkX, chunkZ);
		if (num == WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION)
		{
			ViabilityGate.EnsureReachableApronsForValidationSet(chunkX, chunkZ, ChunkScale.Massive);
		}
		return orCreateWorkCoordinator.EnsureMassiveChunkAtWorkUnit(chunkX, chunkZ, num);
	}

	public void TryQueuePrefetch(int chunkX, int chunkZ)
	{
		WorkCoordinator workCoordinatorIfStarted = WorkCoordinatorIfStarted;
		if (workCoordinatorIfStarted != null && IsChunkInWorldBounds(chunkX, chunkZ, ChunkScale.Small))
		{
			int targetWorkUnit = ViabilityGate.ComputeSmallPrefetchTarget(chunkX, chunkZ);
			workCoordinatorIfStarted.TryPushIfReadyUnderCap(chunkX, chunkZ, targetWorkUnit);
		}
	}

	public SmallWatershedChunk EnsureSmallChunkAtStage(int chunkX, int chunkZ, GenerationStage stage)
	{
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		return orCreateWorkCoordinator.EnsureSmallChunkAtStage(chunkX, chunkZ, stage);
	}

	public LargeWatershedChunk EnsureLargeChunkAtStage(int chunkX, int chunkZ, GenerationStage stage)
	{
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		return orCreateWorkCoordinator.EnsureLargeChunkAtStage(chunkX, chunkZ, stage);
	}

	public MassiveWatershedChunk EnsureMassiveChunkAtStage(int chunkX, int chunkZ, GenerationStage stage)
	{
		WorkCoordinator orCreateWorkCoordinator = GetOrCreateWorkCoordinator();
		if ((uint)(stage - 17) <= 1u)
		{
			ViabilityGate.EnsureReachableApronsForValidationSet(chunkX, chunkZ, ChunkScale.Massive);
		}
		return orCreateWorkCoordinator.EnsureMassiveChunkAtStage(chunkX, chunkZ, stage);
	}

	public TryFindChunkResult TryFindLargeChunkWithCoordinates(LargeChunkMapCoordinate chunkMapCoordinate, out LargeWatershedChunk largeChunk)
	{
		if (!IsChunkInWorldBounds(chunkMapCoordinate.X, chunkMapCoordinate.Z, ChunkScale.Large))
		{
			largeChunk = null;
			return TryFindChunkResult.OutOfBounds;
		}
		LargeWatershedChunk large = chunkStorage.GetLarge((X: chunkMapCoordinate.X, Z: chunkMapCoordinate.Z));
		if (large == null)
		{
			largeChunk = null;
			return TryFindChunkResult.NotYetCreated;
		}
		largeChunk = large;
		if (chunkMapCoordinate != largeChunk.Coordinate)
		{
			api.Logger.Debug($"Found large chunk at X:{chunkMapCoordinate.X}, Z:{chunkMapCoordinate.Z}. Stored coordinates: X:{largeChunk.Coordinate.X}, Z:{largeChunk.Coordinate.Z}");
		}
		return TryFindChunkResult.Found;
	}

	public TryFindChunkResult TryFindMassiveChunkWithCoordinates(MassiveChunkMapCoordinate chunkMapCoordinate, out MassiveWatershedChunk massiveChunk)
	{
		if (!IsChunkInWorldBounds(chunkMapCoordinate.X, chunkMapCoordinate.Z, ChunkScale.Massive))
		{
			massiveChunk = null;
			return TryFindChunkResult.OutOfBounds;
		}
		MassiveWatershedChunk massive = chunkStorage.GetMassive((X: chunkMapCoordinate.X, Z: chunkMapCoordinate.Z));
		if (massive == null)
		{
			massiveChunk = null;
			return TryFindChunkResult.NotYetCreated;
		}
		massiveChunk = massive;
		return TryFindChunkResult.Found;
	}

	private EnumSuspendState OnServerSuspend()
	{
		return EnumSuspendState.Ready;
	}

	private void OnServerResume()
	{
	}

	public void Dispose()
	{
		if (api?.Event != null)
		{
			api.Event.ServerSuspend -= OnServerSuspend;
			api.Event.ServerResume -= OnServerResume;
		}
		WorkCoordinatorIfStarted?.Dispose();
		WorkCoordinatorIfStarted = null;
		CrossChunkWaterSpreading?.Clear();
		CrossChunkWaterSpreading = null;
		StreamColumnHandoff?.Clear();
		StreamColumnHandoff = null;
		chunkStorage?.Dispose();
		chunkStorage = null;
		api = null;
		genTerra = null;
		GC.SuppressFinalize(this);
	}
}
