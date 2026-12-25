using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.Profiling;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.WorldGen.Storage;

public class WatershedChunkStorage
{
	public const int PROTOBUF_SCHEMA_VERSION = 11;

	private readonly ICoreServerAPI api;

	private WatershedChunkDatabase chunkDatabase;

	private StreamInfluenceDatabase streamInfluenceDatabase;

	private StreamMapDatabase streamMapDatabase;

	private ChunkMemoryCache<SmallWatershedChunk> smallChunkMemoryCache;

	private ChunkMemoryCache<LargeWatershedChunk> largeChunkMemoryCache;

	private ChunkMemoryCache<MassiveWatershedChunk> massiveChunkMemoryCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), ChunkType>> chunkTypeCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), object>> chunkNeighbourCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), bool>> drainAreaLargeEnoughChunkCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), bool>> isStreamPossibleChunkCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), byte[]>> reachableApronCache;

	private readonly ScaleIndexed<BoundedLruDictionary<(int X, int Z), StreamDrainInfo?>> streamDrainInfoCache;

	private BoundedLruDictionary<(int X, int Z), StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>> smallStreamInfluenceCache;

	private BoundedLruDictionary<(int X, int Z), StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>> largeStreamInfluenceCache;

	private StreamMapMemoryCache streamMapCache;

	private LargeStreamMapMemoryCache largeStreamMapCache;

	private MassiveStreamMapMemoryCache massiveStreamMapCache;

	private ManagedHeapPressureMonitor managedHeapPressureMonitor;

	private WavefrontRetirementMonitor wavefrontRetirementMonitor;

	private readonly MemoryGovernor memoryGovernor;

	private readonly ChunkResidencyPool chunkResidencyPool;

	private readonly MetadataCacheGroup metadataCaches;

	private readonly ConcurrentDictionary<(int X, int Z), object> smallStreamInfluenceLocks = new ConcurrentDictionary<(int, int), object>();

	private readonly ConcurrentDictionary<(int X, int Z), object> largeStreamInfluenceLocks = new ConcurrentDictionary<(int, int), object>();

	private readonly ConcurrentDictionary<(int X, int Z), object> massiveStreamInfluenceLocks = new ConcurrentDictionary<(int, int), object>();

	private long chunkCacheJanitorListenerId;

	private long cacheThrashListenerId;

	private const int CacheThrashCheckPeriodMs = 300000;

	private const int ChunkCacheJanitorPeriodMs = 300000;

	private static readonly TimeSpan StalePinAge = TimeSpan.FromMinutes(10L);

	private const int MetadataChunkTypeEntryBytes = 64;

	private const int MetadataFlagEntryBytes = 64;

	private const int MetadataNeighbourEntryBytes = 128;

	private const int MetadataStreamDrainEntryBytes = 128;

	private const int MetadataStreamInfluenceEntryBytes = 256;

	public StreamMapDatabase StreamMapDatabase => streamMapDatabase;

	public WatershedChunkStorage(WatershedChunkDatabase watershedChunkDatabase, WatershedGeneration watershedGeneration)
	{
		WatershedChunkStorage watershedChunkStorage = this;
		api = watershedGeneration.api;
		chunkDatabase = watershedChunkDatabase;
		streamInfluenceDatabase = new StreamInfluenceDatabase(watershedGeneration.api);
		CalculatedCacheSizes calculatedCacheSizes = WatershedsConfigAccess.Instance.CalculatedCacheSizes;
		memoryGovernor = new MemoryGovernor(calculatedCacheSizes);
		chunkResidencyPool = new ChunkResidencyPool(calculatedCacheSizes.ChunkPoolBudgetBytes);
		int floorEntries = Math.Max(1, WatershedsConfigAccess.STREAM_MAP_FLOOR_PER_SCALE);
		MemoryCacheOptions optionsAccessor = new MemoryCacheOptions
		{
			SizeLimit = calculatedCacheSizes.StreamMapBudgetBytesPerScale,
			CompactionPercentage = 0.25
		};
		MemoryCacheOptions optionsAccessor2 = new MemoryCacheOptions
		{
			SizeLimit = calculatedCacheSizes.StreamMapBudgetBytesPerScale,
			CompactionPercentage = 0.25
		};
		MemoryCacheOptions optionsAccessor3 = new MemoryCacheOptions
		{
			SizeLimit = calculatedCacheSizes.StreamMapBudgetBytesPerScale,
			CompactionPercentage = 0.25
		};
		smallChunkMemoryCache = new ChunkMemoryCache<SmallWatershedChunk>(chunkResidencyPool, ChunkScale.Small, ((int X, int Z) coordinate) => watershedChunkStorage.chunkDatabase.RetrieveChunkData(coordinate), (IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)> rows) =>
		{
			watershedChunkStorage.chunkDatabase.StoreChunkDataBatch(ChunkScale.Small, rows);
		}, ((int X, int Z) coordinate, byte[] data) =>
		{
			watershedChunkStorage.chunkDatabase.StoreChunkData(coordinate, data);
		}, (SmallWatershedChunk chunk) =>
		{
			chunk.SetWatershedChunkStorage(watershedChunkStorage);
		}, ((int X, int Z) coordinate) =>
		{
			watershedChunkStorage.smallStreamInfluenceLocks.TryRemove(coordinate, out var _);
		}, chunkDatabase.RetrieveAverageChunkSizeBytes(ChunkScale.Small));
		largeChunkMemoryCache = new ChunkMemoryCache<LargeWatershedChunk>(chunkResidencyPool, ChunkScale.Large, ((int X, int Z) coordinate) => watershedChunkStorage.chunkDatabase.RetrieveLargeChunkData(coordinate), (IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)> rows) =>
		{
			watershedChunkStorage.chunkDatabase.StoreChunkDataBatch(ChunkScale.Large, rows);
		}, ((int X, int Z) coordinate, byte[] data) =>
		{
			watershedChunkStorage.chunkDatabase.StoreLargeChunkData(coordinate, data);
		}, (LargeWatershedChunk chunk) =>
		{
			chunk.SetWatershedChunkStorage(watershedChunkStorage);
		}, ((int X, int Z) coordinate) =>
		{
			watershedChunkStorage.largeStreamInfluenceLocks.TryRemove(coordinate, out var _);
		}, chunkDatabase.RetrieveAverageChunkSizeBytes(ChunkScale.Large));
		massiveChunkMemoryCache = new ChunkMemoryCache<MassiveWatershedChunk>(chunkResidencyPool, ChunkScale.Massive, ((int X, int Z) coordinate) => watershedChunkStorage.chunkDatabase.RetrieveMassiveChunkData(coordinate), (IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)> rows) =>
		{
			watershedChunkStorage.chunkDatabase.StoreChunkDataBatch(ChunkScale.Massive, rows);
		}, ((int X, int Z) coordinate, byte[] data) =>
		{
			watershedChunkStorage.chunkDatabase.StoreMassiveChunkData(coordinate, data);
		}, (MassiveWatershedChunk chunk) =>
		{
			chunk.SetWatershedChunkStorage(watershedChunkStorage);
		}, ((int X, int Z) coordinate) =>
		{
			watershedChunkStorage.massiveStreamInfluenceLocks.TryRemove(coordinate, out var _);
		}, chunkDatabase.RetrieveAverageChunkSizeBytes(ChunkScale.Massive));
		chunkTypeCache = new ScaleIndexed<BoundedLruDictionary<(int, int), ChunkType>>((ChunkScale _) => new BoundedLruDictionary<(int, int), ChunkType>(WatershedsConfigAccess.CHUNK_TYPE_CACHE_SIZE_LIMIT));
		chunkNeighbourCache = new ScaleIndexed<BoundedLruDictionary<(int, int), object>>((ChunkScale _) => new BoundedLruDictionary<(int, int), object>(WatershedsConfigAccess.CHUNK_NEIGHBOUR_CACHE_SIZE_LIMIT));
		drainAreaLargeEnoughChunkCache = new ScaleIndexed<BoundedLruDictionary<(int, int), bool>>((ChunkScale _) => new BoundedLruDictionary<(int, int), bool>(WatershedsConfigAccess.DRAIN_AREA_CACHE_SIZE_LIMIT));
		isStreamPossibleChunkCache = new ScaleIndexed<BoundedLruDictionary<(int, int), bool>>((ChunkScale _) => new BoundedLruDictionary<(int, int), bool>(WatershedsConfigAccess.DRAIN_AREA_CACHE_SIZE_LIMIT));
		reachableApronCache = new ScaleIndexed<BoundedLruDictionary<(int, int), byte[]>>((ChunkScale _) => new BoundedLruDictionary<(int, int), byte[]>(WatershedsConfigAccess.APRON_CACHE_SIZE_LIMIT));
		streamDrainInfoCache = new ScaleIndexed<BoundedLruDictionary<(int, int), StreamDrainInfo?>>((ChunkScale _) => new BoundedLruDictionary<(int, int), StreamDrainInfo?>(WatershedsConfigAccess.STREAM_DRAIN_INFO_CACHE_SIZE_LIMIT));
		smallStreamInfluenceCache = new BoundedLruDictionary<(int, int), StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>>(WatershedsConfigAccess.STREAM_INFLUENCE_CACHE_SIZE_LIMIT);
		largeStreamInfluenceCache = new BoundedLruDictionary<(int, int), StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>>(WatershedsConfigAccess.STREAM_INFLUENCE_CACHE_SIZE_LIMIT);
		metadataCaches = BuildMetadataCacheGroup(calculatedCacheSizes);
		try
		{
			streamMapDatabase = new StreamMapDatabase(api);
		}
		catch (Exception ex)
		{
			api?.Logger?.Warning("WatershedsMod: failed to open StreamMaps.db ({0}). We wont store stream maps in the database this session.", ex.Message);
			streamMapDatabase = null;
		}
		streamMapCache = new StreamMapMemoryCache(optionsAccessor, this, calculatedCacheSizes.EstimatedStreamMapBytes, floorEntries);
		largeStreamMapCache = new LargeStreamMapMemoryCache(optionsAccessor2, this, calculatedCacheSizes.EstimatedStreamMapBytes, floorEntries);
		massiveStreamMapCache = new MassiveStreamMapMemoryCache(optionsAccessor3, this, calculatedCacheSizes.EstimatedStreamMapBytes, floorEntries);
		memoryGovernor.Register(metadataCaches);
		memoryGovernor.Register(streamMapCache);
		memoryGovernor.Register(smallChunkMemoryCache);
		memoryGovernor.Register(largeChunkMemoryCache);
		memoryGovernor.Register(massiveChunkMemoryCache);
		memoryGovernor.Register(largeStreamMapCache);
		memoryGovernor.Register(massiveStreamMapCache);
		managedHeapPressureMonitor = new ManagedHeapPressureMonitor(memoryGovernor, api?.Logger);
		managedHeapPressureMonitor.Start();
		wavefrontRetirementMonitor = new WavefrontRetirementMonitor(api, () => watershedGeneration.WorkCoordinatorIfStarted, new IRetirableChunkCache[3] { smallChunkMemoryCache, largeChunkMemoryCache, massiveChunkMemoryCache }, new IRetirableStreamMapCache[3] { streamMapCache, largeStreamMapCache, massiveStreamMapCache });
		wavefrontRetirementMonitor.Start();
		api.Event.ChunkColumnUnloaded += OnChunkColumnUnloaded;
		chunkCacheJanitorListenerId = api.Event.RegisterGameTickListener(CheckChunkCaches, 300000, 300000);
		cacheThrashListenerId = api.Event.RegisterGameTickListener(CheckForCacheThrash, 300000, 300000);
	}

	private void CheckChunkCaches(float dt)
	{
		ReportChunkCacheState(smallChunkMemoryCache, ChunkScale.Small);
		ReportChunkCacheState(largeChunkMemoryCache, ChunkScale.Large);
		ReportChunkCacheState(massiveChunkMemoryCache, ChunkScale.Massive);
		StoreMeasuredChunkSizes();
	}

	private void ReportChunkCacheState<TChunk>(ChunkMemoryCache<TChunk> cache, ChunkScale scale) where TChunk : WatershedChunk
	{
		if (cache != null)
		{
			GlobalMemoryCacheProfiler.RecordChunkCacheOverCapacity(scale, (int)(cache.OverBudgetBytes / 1024));
			string text = cache.DescribeStalePins(StalePinAge);
			if (text != null)
			{
				api?.Logger?.Warning("[Watersheds] " + text + " - nothing can write them out and free them while they are in use");
			}
		}
	}

	private void StoreMeasuredChunkSizes()
	{
		try
		{
			chunkDatabase?.StoreAverageChunkSizeBytes(ChunkScale.Small, smallChunkMemoryCache?.AverageSerializedBytes ?? 0);
			chunkDatabase?.StoreAverageChunkSizeBytes(ChunkScale.Large, largeChunkMemoryCache?.AverageSerializedBytes ?? 0);
			chunkDatabase?.StoreAverageChunkSizeBytes(ChunkScale.Massive, massiveChunkMemoryCache?.AverageSerializedBytes ?? 0);
		}
		catch
		{
		}
	}

	private MetadataCacheGroup BuildMetadataCacheGroup(CalculatedCacheSizes budget)
	{
		MetadataCacheGroup metadataCacheGroup = new MetadataCacheGroup(budget.MetadataPoolBudgetBytes);
		for (int i = 0; i < 3; i++)
		{
			ChunkScale scale = (ChunkScale)i;
			string text = scale.DbName();
			metadataCacheGroup.Add(text + " chunk type", chunkTypeCache[scale], 64);
			metadataCacheGroup.Add(text + " neighbours", chunkNeighbourCache[scale], 128);
			metadataCacheGroup.Add(text + " drain area", drainAreaLargeEnoughChunkCache[scale], 64);
			metadataCacheGroup.Add(text + " stream possible", isStreamPossibleChunkCache[scale], 64);
			metadataCacheGroup.Add(text + " apron masks", reachableApronCache[scale], budget.ApronEntryBytes);
			metadataCacheGroup.Add(text + " stream drains", streamDrainInfoCache[scale], 128);
		}
		metadataCacheGroup.Add("small stream influence", smallStreamInfluenceCache, 256);
		metadataCacheGroup.Add("large stream influence", largeStreamInfluenceCache, 256);
		return metadataCacheGroup;
	}

	[Conditional("DEBUG")]
	private void LogMemoryBudgetAtStartup(CalculatedCacheSizes budget)
	{
		try
		{
			api?.Logger?.Notification("[Watersheds] Cached watershed data may use up to {0:N0} MB ({1}). Chunks measured {2:N0}/{3:N0}/{4:N0} KB each (small/large/massive) last time this world was open; stream maps are priced at {5:N0} MB each and never drop below {6} of each size.", budget.MemoryBudgetBytes / 1048576, (WatershedsConfigAccess.MEMORY_BUDGET_MB > 0) ? "set in the config" : $"a tenth of the {budget.AvailableMemoryMB:N0} MB available", (smallChunkMemoryCache?.AverageSerializedBytes ?? 0) / 1024, (largeChunkMemoryCache?.AverageSerializedBytes ?? 0) / 1024, (massiveChunkMemoryCache?.AverageSerializedBytes ?? 0) / 1024, budget.EstimatedStreamMapBytes / 1048576, WatershedsConfigAccess.STREAM_MAP_FLOOR_PER_SCALE);
			string[] array = budget.DescribeBreakdown();
			foreach (string message in array)
			{
				api?.Logger?.Notification(message);
			}
		}
		catch
		{
		}
	}

	private void CheckForCacheThrash(float dt)
	{
		string text = GlobalMemoryCacheProfiler.TryBuildThrashWarning();
		if (text != null)
		{
			api?.Logger?.Warning(text);
		}
	}

	private void OnChunkColumnUnloaded(Vec3i chunkCoordinate)
	{
		try
		{
			smallChunkMemoryCache?.FlushAndRemove((X: chunkCoordinate.X, Z: chunkCoordinate.Z));
		}
		catch
		{
		}
	}

	public ChunkCacheFillReport GetChunkCacheFill()
	{
		long num = chunkResidencyPool?.BudgetBytes ?? 0;
		long num2 = chunkResidencyPool?.OverBudgetBytes ?? 0;
		return new ChunkCacheFillReport
		{
			AnyOverCapacity = (num2 > 0),
			WorstOverCapacityRatio = ((num > 0) ? ((double)num2 / (double)num) : 0.0)
		};
	}

	public long MeasuredChunkBytes(ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => ScaledChunkBytes(smallChunkMemoryCache), 
			ChunkScale.Large => ScaledChunkBytes(largeChunkMemoryCache), 
			ChunkScale.Massive => ScaledChunkBytes(massiveChunkMemoryCache), 
			_ => 0L, 
		};
	}

	private static long ScaledChunkBytes<TChunk>(ChunkMemoryCache<TChunk> cache) where TChunk : WatershedChunk
	{
		if (cache != null)
		{
			return (long)((double)cache.AverageSerializedBytes * cache.InflationRatio);
		}
		return 0L;
	}

	public CacheSizesReport GetCacheSizesReport()
	{
		return new CacheSizesReport
		{
			Governor = memoryGovernor,
			MetadataCaches = metadataCaches,
			ChunkPoolBudgetBytes = (chunkResidencyPool?.BudgetBytes ?? 0),
			ChunkPoolHeldBytes = (chunkResidencyPool?.TotalBytes ?? 0),
			SmallStreamInfluenceLockCount = smallStreamInfluenceLocks.Count,
			LargeStreamInfluenceLockCount = largeStreamInfluenceLocks.Count,
			MassiveStreamInfluenceLockCount = massiveStreamInfluenceLocks.Count,
			PressureTriggerCount = (managedHeapPressureMonitor?.TriggerCount ?? 0),
			PressureBytesShed = (managedHeapPressureMonitor?.BytesShed ?? 0),
			PressureLastLoadRatio = (managedHeapPressureMonitor?.LastLoadRatio ?? 0.0),
			PressureLastTriggerUtc = (managedHeapPressureMonitor?.LastTriggerUtc ?? DateTime.MinValue)
		};
	}

	public SmallWatershedChunk GetSmall((int X, int Z) chunkCoordinate)
	{
		return smallChunkMemoryCache?.GetOrLoad(chunkCoordinate);
	}

	public LargeWatershedChunk GetLarge((int X, int Z) chunkCoordinate)
	{
		return largeChunkMemoryCache?.GetOrLoad(chunkCoordinate);
	}

	public void UpdateSmallChunkInCache((int X, int Z) chunkCoordinate, SmallWatershedChunk watershedChunk)
	{
		watershedChunk.SetWatershedChunkStorage(this);
		smallChunkMemoryCache?.Put(chunkCoordinate, watershedChunk);
	}

	public void SetSmallChunkToDB((int X, int Z) chunkCoordinate, SmallWatershedChunk watershedChunk)
	{
		smallChunkMemoryCache?.Persist(chunkCoordinate, watershedChunk);
	}

	public void UpdateLargeChunkInCache((int X, int Z) chunkCoordinate, LargeWatershedChunk watershedChunk)
	{
		watershedChunk.SetWatershedChunkStorage(this);
		largeChunkMemoryCache?.Put(chunkCoordinate, watershedChunk);
	}

	public void SetLargeChunkToDB((int X, int Z) chunkCoordinate, LargeWatershedChunk watershedChunk)
	{
		largeChunkMemoryCache?.Persist(chunkCoordinate, watershedChunk);
	}

	public MassiveWatershedChunk GetMassive((int X, int Z) chunkCoordinate)
	{
		return massiveChunkMemoryCache?.GetOrLoad(chunkCoordinate);
	}

	public void UpdateMassiveChunkInCache((int X, int Z) chunkCoordinate, MassiveWatershedChunk watershedChunk)
	{
		watershedChunk.SetWatershedChunkStorage(this);
		massiveChunkMemoryCache?.Put(chunkCoordinate, watershedChunk);
	}

	public void SetMassiveChunkToDB((int X, int Z) chunkCoordinate, MassiveWatershedChunk watershedChunk)
	{
		massiveChunkMemoryCache?.Persist(chunkCoordinate, watershedChunk);
	}

	public bool TryPinChunk((int X, int Z) chunkCoordinate, ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => smallChunkMemoryCache?.PinResident(chunkCoordinate) ?? false, 
			ChunkScale.Large => largeChunkMemoryCache?.PinResident(chunkCoordinate) ?? false, 
			ChunkScale.Massive => massiveChunkMemoryCache?.PinResident(chunkCoordinate) ?? false, 
			_ => false, 
		};
	}

	public void UnpinChunk((int X, int Z) chunkCoordinate, ChunkScale scale)
	{
		switch (scale)
		{
		case ChunkScale.Small:
			smallChunkMemoryCache?.Unpin(chunkCoordinate);
			break;
		case ChunkScale.Large:
			largeChunkMemoryCache?.Unpin(chunkCoordinate);
			break;
		case ChunkScale.Massive:
			massiveChunkMemoryCache?.Unpin(chunkCoordinate);
			break;
		}
	}

	public ChunkType GetCachedChunkType((int X, int Z) chunkCoordinate, ChunkScale scale, WatershedGeneration watershedGeneration)
	{
		BoundedLruDictionary<(int, int), ChunkType> boundedLruDictionary = chunkTypeCache[scale];
		if (boundedLruDictionary.TryGetValue(chunkCoordinate, out var value))
		{
			return value;
		}
		if (IsChunkOutOfBounds(chunkCoordinate, scale, watershedGeneration))
		{
			return ChunkType.OUT_OF_BOUNDS;
		}
		switch (scale)
		{
		case ChunkScale.Small:
		{
			SmallWatershedChunk smallWatershedChunk = watershedGeneration.EnsureSmallChunkAtStage(chunkCoordinate.X, chunkCoordinate.Z, GenerationStage.SmallSlopeSample);
			if (smallWatershedChunk == null)
			{
				return FallbackTypeForUnavailableChunk();
			}
			boundedLruDictionary.Set(chunkCoordinate, smallWatershedChunk.Type);
			return smallWatershedChunk.Type;
		}
		case ChunkScale.Large:
		{
			LargeWatershedChunk largeWatershedChunk = watershedGeneration.EnsureLargeChunkAtStage(chunkCoordinate.X, chunkCoordinate.Z, GenerationStage.LargeSlopeSample);
			if (largeWatershedChunk == null)
			{
				return FallbackTypeForUnavailableChunk();
			}
			boundedLruDictionary.Set(chunkCoordinate, largeWatershedChunk.Type);
			return largeWatershedChunk.Type;
		}
		case ChunkScale.Massive:
		{
			MassiveWatershedChunk massiveWatershedChunk = watershedGeneration.EnsureMassiveChunkAtStage(chunkCoordinate.X, chunkCoordinate.Z, GenerationStage.MassiveSlopeSample);
			if (massiveWatershedChunk == null)
			{
				return FallbackTypeForUnavailableChunk();
			}
			boundedLruDictionary.Set(chunkCoordinate, massiveWatershedChunk.Type);
			return massiveWatershedChunk.Type;
		}
		default:
			throw new Exception("Unimplemented scale given.");
		}
	}

	private static ChunkType FallbackTypeForUnavailableChunk()
	{
		if (!WorldgenPauseCoordination.ShouldBailForPause)
		{
			return ChunkType.OUT_OF_BOUNDS;
		}
		throw new InvalidOperationException("Watershed chunk unavailable during worldgen pause");
	}

	public bool TryGetCachedChunkType((int X, int Z) chunkCoordinate, ChunkScale scale, out ChunkType chunkType)
	{
		BoundedLruDictionary<(int, int), ChunkType> boundedLruDictionary = chunkTypeCache[scale];
		if (boundedLruDictionary != null && boundedLruDictionary.TryGetValue(chunkCoordinate, out chunkType))
		{
			return true;
		}
		chunkType = ChunkType.PRE_GENERATION;
		return false;
	}

	public void SetCachedChunkType((int X, int Z) chunkCoordinate, ChunkType chunkType, ChunkScale scale)
	{
		BoundedLruDictionary<(int, int), ChunkType> boundedLruDictionary = chunkTypeCache[scale];
		boundedLruDictionary.Set(chunkCoordinate, chunkType);
	}

	public bool TryGetChunkType((int X, int Z) chunkCoordinate, ChunkScale scale, out ChunkType chunkType)
	{
		if (TryGetCachedChunkType(chunkCoordinate, scale, out chunkType))
		{
			return true;
		}
		WatershedChunk watershedChunk = scale switch
		{
			ChunkScale.Small => (WatershedChunk)GetSmall(chunkCoordinate), 
			ChunkScale.Large => GetLarge(chunkCoordinate), 
			ChunkScale.Massive => GetMassive(chunkCoordinate), 
			_ => null, 
		};
		if (watershedChunk == null)
		{
			return false;
		}
		chunkType = watershedChunk.GetChunkType();
		SetCachedChunkType(chunkCoordinate, chunkType, scale);
		return true;
	}

	public T GetCachedNeighbours<T>((int X, int Z) chunkCoordinate, ChunkScale scale) where T : class
	{
		BoundedLruDictionary<(int, int), object> boundedLruDictionary = chunkNeighbourCache[scale];
		if (!boundedLruDictionary.TryGetValue(chunkCoordinate, out var value))
		{
			return null;
		}
		return value as T;
	}

	public void SetCachedNeighbours<T>((int X, int Z) chunkCoordinate, T chunkNeighbours, ChunkScale scale) where T : class
	{
		BoundedLruDictionary<(int, int), object> boundedLruDictionary = chunkNeighbourCache[scale];
		boundedLruDictionary.Set(chunkCoordinate, chunkNeighbours);
	}

	public bool? GetCachedIsDrainAreaLargeEnough((int X, int Z) chunkCoordinate, ChunkScale scale)
	{
		BoundedLruDictionary<(int, int), bool> boundedLruDictionary = drainAreaLargeEnoughChunkCache[scale];
		if (boundedLruDictionary.TryGetValue(chunkCoordinate, out var value))
		{
			return value;
		}
		return null;
	}

	public void SetCachedIsDrainAreaLargeEnough((int X, int Z) chunkCoordinate, bool isDrainAreaLargeEnough, ChunkScale scale)
	{
		BoundedLruDictionary<(int, int), bool> boundedLruDictionary = drainAreaLargeEnoughChunkCache[scale];
		boundedLruDictionary.Set(chunkCoordinate, isDrainAreaLargeEnough);
	}

	public bool? GetCachedIsStreamPossible((int X, int Z) chunkCoordinate, ChunkScale scale)
	{
		BoundedLruDictionary<(int, int), bool> boundedLruDictionary = isStreamPossibleChunkCache[scale];
		if (boundedLruDictionary != null && boundedLruDictionary.TryGetValue(chunkCoordinate, out var value))
		{
			return value;
		}
		return null;
	}

	public void SetCachedIsStreamPossible((int X, int Z) chunkCoordinate, bool isStreamPossible, ChunkScale scale)
	{
		isStreamPossibleChunkCache[scale]?.Set(chunkCoordinate, isStreamPossible);
	}

	public byte[] GetCachedReachableApron((int X, int Z) chunkCoordinate, ChunkScale scale)
	{
		BoundedLruDictionary<(int, int), byte[]> boundedLruDictionary = reachableApronCache[scale];
		if (boundedLruDictionary != null && boundedLruDictionary.TryGetValue(chunkCoordinate, out var value))
		{
			return value;
		}
		return null;
	}

	public void SetCachedReachableApron((int X, int Z) chunkCoordinate, byte[] mask, ChunkScale scale)
	{
		reachableApronCache[scale]?.Set(chunkCoordinate, mask);
	}

	public bool TryGetCachedStreamDrainInfo((int X, int Z) chunkCoordinate, ChunkScale scale, out StreamDrainInfo? info)
	{
		BoundedLruDictionary<(int, int), StreamDrainInfo?> boundedLruDictionary = streamDrainInfoCache[scale];
		if (boundedLruDictionary != null && boundedLruDictionary.TryGetValue(chunkCoordinate, out info))
		{
			return true;
		}
		info = null;
		return false;
	}

	public void SetCachedStreamDrainInfo((int X, int Z) chunkCoordinate, ChunkScale scale, StreamDrainInfo? info)
	{
		streamDrainInfoCache[scale]?.Set(chunkCoordinate, info);
	}

	private static bool IsChunkOutOfBounds((int X, int Z) coordinate, ChunkScale scale, WatershedGeneration watershedGeneration)
	{
		int num = watershedGeneration.api.WorldManager.MapSizeX / 32;
		int num2 = watershedGeneration.api.WorldManager.MapSizeZ / 32;
		int num3 = scale.SmallChunksPerAxis();
		int num4 = coordinate.X * num3;
		int num5 = coordinate.Z * num3;
		if (num4 >= 0 && num4 + num3 - 1 < num && num5 >= 0)
		{
			return num5 + num3 - 1 >= num2;
		}
		return true;
	}

	private bool TryGetFromCacheOnly((int X, int Z) coordinate, out SmallStreamMap streamMap)
	{
		return streamMapCache.TryGetValue<SmallStreamMap>(coordinate, out streamMap);
	}

	public bool TryGetLargeFromCacheOnly((int X, int Z) coordinate, out LargeStreamMap streamMap)
	{
		return largeStreamMapCache.TryGetValue<LargeStreamMap>(coordinate, out streamMap);
	}

	public bool TryGetMassiveFromCacheOnly((int X, int Z) coordinate, out MassiveStreamMap streamMap)
	{
		return massiveStreamMapCache.TryGetValue<MassiveStreamMap>(coordinate, out streamMap);
	}

	public SmallStreamMap TryGetCachedStreamMap((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		return streamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate)?.GetAwaiter().GetResult();
	}

	public LargeStreamMap TryGetCachedLargeStreamMap((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetLargeFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		return largeStreamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate)?.GetAwaiter().GetResult();
	}

	public MassiveStreamMap TryGetCachedMassiveStreamMap((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetMassiveFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		return massiveStreamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate)?.GetAwaiter().GetResult();
	}

	public async Task<SmallStreamMap> GetCachedStreamMapAsync((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		Task<SmallStreamMap> fromCacheOrChunkStorageAsync = streamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate);
		if (fromCacheOrChunkStorageAsync != null)
		{
			SmallStreamMap smallStreamMap = await fromCacheOrChunkStorageAsync;
			if (smallStreamMap != null)
			{
				return smallStreamMap;
			}
		}
		return null;
	}

	public void SetCachedStreamMap((int X, int Z) chunkCoordinate, SmallStreamMap streamMap)
	{
		streamMapCache.Store(chunkCoordinate, streamMap);
	}

	public async Task<LargeStreamMap> GetCachedLargeStreamMapAsync((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetLargeFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		Task<LargeStreamMap> fromCacheOrChunkStorageAsync = largeStreamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate);
		if (fromCacheOrChunkStorageAsync != null)
		{
			LargeStreamMap largeStreamMap = await fromCacheOrChunkStorageAsync;
			if (largeStreamMap != null)
			{
				return largeStreamMap;
			}
		}
		return null;
	}

	public void SetCachedLargeStreamMap((int X, int Z) chunkCoordinate, LargeStreamMap streamMap)
	{
		largeStreamMapCache.Store(chunkCoordinate, streamMap);
	}

	public async Task<MassiveStreamMap> GetCachedMassiveStreamMapAsync((int X, int Z) streamMapDrainChunkCoordinate)
	{
		if (TryGetMassiveFromCacheOnly(streamMapDrainChunkCoordinate, out var streamMap))
		{
			return streamMap;
		}
		Task<MassiveStreamMap> fromCacheOrChunkStorageAsync = massiveStreamMapCache.GetFromCacheOrChunkStorageAsync(streamMapDrainChunkCoordinate);
		if (fromCacheOrChunkStorageAsync != null)
		{
			MassiveStreamMap massiveStreamMap = await fromCacheOrChunkStorageAsync;
			if (massiveStreamMap != null)
			{
				return massiveStreamMap;
			}
		}
		return null;
	}

	public void SetCachedMassiveStreamMap((int X, int Z) chunkCoordinate, MassiveStreamMap streamMap)
	{
		massiveStreamMapCache.Store(chunkCoordinate, streamMap);
	}

	public void HoldTerrainPassStreamMaps(Dictionary<(int X, int Z), SmallStreamMap> smallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> largeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> massiveStreamMaps)
	{
		if (smallStreamMaps != null)
		{
			foreach (KeyValuePair<(int, int), SmallStreamMap> smallStreamMap in smallStreamMaps)
			{
				streamMapCache?.Pin(smallStreamMap.Key, smallStreamMap.Value);
			}
		}
		if (largeStreamMaps != null)
		{
			foreach (KeyValuePair<(int, int), LargeStreamMap> largeStreamMap in largeStreamMaps)
			{
				largeStreamMapCache?.Pin(largeStreamMap.Key, largeStreamMap.Value);
			}
		}
		if (massiveStreamMaps == null)
		{
			return;
		}
		foreach (KeyValuePair<(int, int), MassiveStreamMap> massiveStreamMap in massiveStreamMaps)
		{
			massiveStreamMapCache?.Pin(massiveStreamMap.Key, massiveStreamMap.Value);
		}
	}

	public void ReleaseTerrainPassStreamMaps(Dictionary<(int X, int Z), SmallStreamMap> smallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> largeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> massiveStreamMaps)
	{
		if (smallStreamMaps != null)
		{
			foreach (var key in smallStreamMaps.Keys)
			{
				streamMapCache?.Unpin(key);
			}
		}
		if (largeStreamMaps != null)
		{
			foreach (var key2 in largeStreamMaps.Keys)
			{
				largeStreamMapCache?.Unpin(key2);
			}
		}
		if (massiveStreamMaps == null)
		{
			return;
		}
		foreach (var key3 in massiveStreamMaps.Keys)
		{
			massiveStreamMapCache?.Unpin(key3);
		}
	}

	public StreamSystem<SmallChunkMapCoordinate> GetDrainChunksStream((int X, int Z) drainChunkCoordinate)
	{
		return GetSmall(drainChunkCoordinate)?.MainStreamPathingData?.DrainChunkStream;
	}

	public StreamSystem<LargeChunkMapCoordinate> GetLargeStreamSystem((int X, int Z) drainChunkCoordinate)
	{
		return GetLarge(drainChunkCoordinate)?.LargeMainStreamPathingData?.DrainChunkStream;
	}

	public StreamSystem<LargeChunkMapCoordinate> GetLargeStreamSystem(LargeChunkMapCoordinate drainChunkCoordinate)
	{
		return GetLargeStreamSystem((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z));
	}

	public StreamSystem<MassiveChunkMapCoordinate> GetMassiveStreamSystem((int X, int Z) drainChunkCoordinate)
	{
		return GetMassive(drainChunkCoordinate)?.MassiveMainStreamPathingData?.DrainChunkStream;
	}

	public StreamSystem<MassiveChunkMapCoordinate> GetMassiveStreamSystem(MassiveChunkMapCoordinate drainChunkCoordinate)
	{
		return GetMassiveStreamSystem((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z));
	}

	public (int X, int Z) ResolveStreamTypeSourceDrain(int drainX, int drainZ, ChunkScale scale)
	{
		int num = drainX;
		int num2 = drainZ;
		ParentStreamConnection parentStreamConnection = ParentConnectionForDrain(num, num2, scale);
		int num3 = 0;
		while (parentStreamConnection != null && num3 < 8)
		{
			num = parentStreamConnection.ParentDrainX;
			num2 = parentStreamConnection.ParentDrainZ;
			parentStreamConnection = ParentConnectionForDrain(num, num2, parentStreamConnection.ParentScale);
			num3++;
		}
		return (X: num, Z: num2);
	}

	private ParentStreamConnection ParentConnectionForDrain(int drainX, int drainZ, ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => GetDrainChunksStream((X: drainX, Z: drainZ))?.ParentConnection, 
			ChunkScale.Large => GetLargeStreamSystem((X: drainX, Z: drainZ))?.ParentConnection, 
			ChunkScale.Massive => GetMassiveStreamSystem((X: drainX, Z: drainZ))?.ParentConnection, 
			_ => null, 
		};
	}

	public StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> GetSmallStreamInfluence((int X, int Z) chunkCoordinate)
	{
		if (smallStreamInfluenceCache.TryGetValue(chunkCoordinate, out var value))
		{
			return value;
		}
		object orAdd = smallStreamInfluenceLocks.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			if (smallStreamInfluenceCache.TryGetValue(chunkCoordinate, out value))
			{
				return value;
			}
			byte[] array = streamInfluenceDatabase.RetrieveStreamInfluence(chunkCoordinate);
			if (array == null)
			{
				StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> streamsDrainCoordinatesContainer = new StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>();
				smallStreamInfluenceCache.Set(chunkCoordinate, streamsDrainCoordinatesContainer);
				return streamsDrainCoordinatesContainer;
			}
			StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> streamsDrainCoordinatesContainer2 = SerializerUtil.Deserialize<StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>>(array);
			smallStreamInfluenceCache.Set(chunkCoordinate, streamsDrainCoordinatesContainer2);
			return streamsDrainCoordinatesContainer2;
		}
	}

	public bool AddSmallStreamInfluence((int X, int Z) chunkCoordinate, SmallChunkMapCoordinate streamDrainCoordinate)
	{
		object orAdd = smallStreamInfluenceLocks.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> smallStreamInfluence = GetSmallStreamInfluence(chunkCoordinate);
			bool flag = smallStreamInfluence.Value.TryAdd(streamDrainCoordinate);
			if (flag)
			{
				byte[] data = SerializerUtil.Serialize(smallStreamInfluence);
				streamInfluenceDatabase.StoreStreamInfluence(chunkCoordinate, data);
				smallStreamInfluenceCache.Set(chunkCoordinate, smallStreamInfluence);
			}
			return flag;
		}
	}

	public bool RemoveSmallStreamInfluence((int X, int Z) chunkCoordinate, SmallChunkMapCoordinate streamDrainCoordinate)
	{
		object orAdd = smallStreamInfluenceLocks.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> smallStreamInfluence = GetSmallStreamInfluence(chunkCoordinate);
			bool flag = smallStreamInfluence.Value.Remove(streamDrainCoordinate);
			if (flag)
			{
				byte[] data = SerializerUtil.Serialize(smallStreamInfluence);
				streamInfluenceDatabase.StoreStreamInfluence(chunkCoordinate, data);
				smallStreamInfluenceCache.Set(chunkCoordinate, smallStreamInfluence);
			}
			return flag;
		}
	}

	public bool AddLargeStreamInfluence((int X, int Z) chunkCoordinate, LargeChunkMapCoordinate streamDrainCoordinate)
	{
		return MutateStreamInfluence(chunkCoordinate, largeStreamInfluenceLocks, largeChunkMemoryCache, (LargeWatershedChunk chunk) => chunk.LargeStreamsInfluencingThisChunk.Value.TryAdd(streamDrainCoordinate));
	}

	public bool RemoveLargeStreamInfluence((int X, int Z) chunkCoordinate, LargeChunkMapCoordinate streamDrainCoordinate)
	{
		return MutateStreamInfluence(chunkCoordinate, largeStreamInfluenceLocks, largeChunkMemoryCache, (LargeWatershedChunk chunk) => chunk.LargeStreamsInfluencingThisChunk.Value.Remove(streamDrainCoordinate));
	}

	public bool AddMassiveStreamInfluence((int X, int Z) chunkCoordinate, MassiveChunkMapCoordinate streamDrainCoordinate)
	{
		return MutateStreamInfluence(chunkCoordinate, massiveStreamInfluenceLocks, massiveChunkMemoryCache, (MassiveWatershedChunk chunk) => chunk.MassiveStreamsInfluencingThisChunk.Value.TryAdd(streamDrainCoordinate));
	}

	public bool RemoveMassiveStreamInfluence((int X, int Z) chunkCoordinate, MassiveChunkMapCoordinate streamDrainCoordinate)
	{
		return MutateStreamInfluence(chunkCoordinate, massiveStreamInfluenceLocks, massiveChunkMemoryCache, (MassiveWatershedChunk chunk) => chunk.MassiveStreamsInfluencingThisChunk.Value.Remove(streamDrainCoordinate));
	}

	private bool MutateStreamInfluence<TChunk>((int X, int Z) chunkCoordinate, ConcurrentDictionary<(int X, int Z), object> streamInfluenceLocks, ChunkMemoryCache<TChunk> chunkCache, Func<TChunk, bool> changeInfluences) where TChunk : WatershedChunk
	{
		if (chunkCache == null)
		{
			return false;
		}
		object orAdd = streamInfluenceLocks.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			if (!chunkCache.PinResident(chunkCoordinate))
			{
				return false;
			}
			try
			{
				TChunk orLoad = chunkCache.GetOrLoad(chunkCoordinate);
				if (orLoad == null || !changeInfluences(orLoad))
				{
					return false;
				}
				chunkCache.Persist(chunkCoordinate, orLoad);
				chunkCache.Put(chunkCoordinate, orLoad);
				return true;
			}
			finally
			{
				chunkCache.Unpin(chunkCoordinate);
			}
		}
	}

	public void ClearStreamMapCache()
	{
		streamMapCache?.ClearCache();
		largeStreamMapCache?.ClearCache();
		massiveStreamMapCache?.ClearCache();
		streamMapDatabase?.ClearAll();
		smallStreamInfluenceCache?.Clear();
		largeStreamInfluenceCache?.Clear();
		api.Logger.Notification("WatershedsMod: Stream map caches and streammap db cleared");
	}

	private static void ClearScaleIndexed<TKey, TValue>(ScaleIndexed<BoundedLruDictionary<TKey, TValue>> caches) where TKey : IEquatable<TKey>
	{
		foreach (BoundedLruDictionary<TKey, TValue> item in caches.All)
		{
			item?.Clear();
		}
	}

	public void Dispose()
	{
		if (api?.Event != null)
		{
			api.Event.ChunkColumnUnloaded -= OnChunkColumnUnloaded;
			if (chunkCacheJanitorListenerId != 0L)
			{
				api.Event.UnregisterGameTickListener(chunkCacheJanitorListenerId);
				chunkCacheJanitorListenerId = 0L;
			}
			if (cacheThrashListenerId != 0L)
			{
				api.Event.UnregisterGameTickListener(cacheThrashListenerId);
				cacheThrashListenerId = 0L;
			}
		}
		StoreMeasuredChunkSizes();
		managedHeapPressureMonitor?.Dispose();
		wavefrontRetirementMonitor?.Dispose();
		wavefrontRetirementMonitor = null;
		smallChunkMemoryCache?.Clear();
		largeChunkMemoryCache?.Clear();
		massiveChunkMemoryCache?.Clear();
		ClearScaleIndexed(chunkTypeCache);
		ClearScaleIndexed(chunkNeighbourCache);
		ClearScaleIndexed(drainAreaLargeEnoughChunkCache);
		ClearScaleIndexed(isStreamPossibleChunkCache);
		ClearScaleIndexed(reachableApronCache);
		ClearScaleIndexed(streamDrainInfoCache);
		smallStreamInfluenceCache?.Clear();
		largeStreamInfluenceCache?.Clear();
		streamMapCache?.Dispose();
		largeStreamMapCache?.Dispose();
		massiveStreamMapCache?.Dispose();
		smallStreamInfluenceLocks?.Clear();
		largeStreamInfluenceLocks?.Clear();
		massiveStreamInfluenceLocks?.Clear();
		chunkDatabase?.Dispose();
		streamMapDatabase?.Dispose();
		smallChunkMemoryCache = null;
		largeChunkMemoryCache = null;
		massiveChunkMemoryCache = null;
		smallStreamInfluenceCache = null;
		largeStreamInfluenceCache = null;
		streamMapCache = null;
		largeStreamMapCache = null;
		massiveStreamMapCache = null;
		chunkDatabase = null;
		streamInfluenceDatabase = null;
		streamMapDatabase = null;
	}
}
