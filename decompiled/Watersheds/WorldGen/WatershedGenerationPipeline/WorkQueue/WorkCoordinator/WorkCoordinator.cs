using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.Profiling;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkRegions;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkCoordinator;

public class WorkCoordinator(WatershedGeneration watershedGeneration, WatershedChunkStorage chunkStorage, ICoreServerAPI api, int regionSize, GenTerraSampler terrainSampler) : IWorkCoordinatorContext, IDisposable, IWavefrontBand
{
	private readonly struct InFlightInfo(long registeredTicks, int threadId)
	{
		public readonly long RegisteredTicks = registeredTicks;

		public readonly int ThreadId = threadId;

		public static InFlightInfo ForCurrentThread()
		{
			return new InFlightInfo(DateTime.UtcNow.Ticks, Environment.CurrentManagedThreadId);
		}
	}

	private readonly struct CompletionCacheEntry(int completedWorkUnit, long publishedTicks) : IEquatable<CompletionCacheEntry>
	{
		public readonly int CompletedWorkUnit = completedWorkUnit;

		public readonly long PublishedTicks = publishedTicks;

		public bool Equals(CompletionCacheEntry other)
		{
			if (CompletedWorkUnit == other.CompletedWorkUnit)
			{
				return PublishedTicks == other.PublishedTicks;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is CompletionCacheEntry other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(CompletedWorkUnit, PublishedTicks);
		}
	}

	internal readonly struct EnsuringInfo(int chunkX, int chunkZ, ChunkScale scale, int targetWorkUnit, int targetRegionX, int targetRegionZ, int nestingDepth, long startTicks)
	{
		public readonly int ChunkX = chunkX;

		public readonly int ChunkZ = chunkZ;

		public readonly ChunkScale Scale = scale;

		public readonly int TargetWorkUnit = targetWorkUnit;

		public readonly int TargetRegionX = targetRegionX;

		public readonly int TargetRegionZ = targetRegionZ;

		public readonly int NestingDepth = nestingDepth;

		public readonly long StartTicks = startTicks;
	}

	private struct RecoveryCounts
	{
		public int RenotifiedComplete;

		public int PermanentlyFailed;

		public int OutOfBounds;

		public int PushedSlopeSample;

		public int PushedNextWorkUnit;

		public int ForcePushedNoDeps;

		public int StaleDepNotified;

		public int CyclesBroken;

		public readonly int Total => RenotifiedComplete + PermanentlyFailed + OutOfBounds + PushedSlopeSample + PushedNextWorkUnit + ForcePushedNoDeps + StaleDepNotified + CyclesBroken;

		public readonly string Describe()
		{
			return $"renotify={RenotifiedComplete}, permFailed={PermanentlyFailed}, oob={OutOfBounds}, pushSlope={PushedSlopeSample}, pushNext={PushedNextWorkUnit}, forcePush={ForcePushedNoDeps}, staleDep={StaleDepNotified}, cycles={CyclesBroken}";
		}
	}

	private readonly struct DriftBias(bool active, float dirX, float dirZ, float minAlignment)
	{
		public readonly bool Active = active;

		public readonly float DirX = dirX;

		public readonly float DirZ = dirZ;

		public readonly float MinAlignment = minAlignment;

		public static readonly DriftBias None = new DriftBias(active: false, 0f, 0f, 0f);
	}

	private readonly GenerationPressureMonitor pressure = BuildPressureMonitor(chunkStorage, api);

	private const double WorkingSetSafetyFactor = 1.5;

	private int _workersTakingNewWork;

	private const int HeldBackWorkerWaitMs = 25;

	private const int PrefetchSoftCap = 4096;

	private const int EmptyBatchesBeforeIdleWait = 5;

	private const int IdleWaiterWaitMilliseconds = 8;

	private readonly WorkRegionManager workRegionManager = new WorkRegionManager();

	private readonly ExecutorFactory executorFactory = new ExecutorFactory(api, regionSize, terrainSampler);

	private bool disposed;

	private readonly List<Thread> _workerThreads = new List<Thread>();

	private volatile bool _shutdownRequested;

	private volatile bool _workersStarted;

	private readonly object _startupLock = new object();

	private readonly AutoResetEvent _workAvailableSignal = new AutoResetEvent(initialState: false);

	private readonly ConcurrentDictionary<(int X, int Z, ChunkScale Scale), ChunkCompletionWaiter> _completionWaiters = new ConcurrentDictionary<(int, int, ChunkScale), ChunkCompletionWaiter>();

	private int _activeWorkerCount;

	private readonly ConcurrentDictionary<int, byte> _usedWorkerIds = new ConcurrentDictionary<int, byte>();

	private readonly ConcurrentDictionary<WorkItemKey, int> _retryCount = new ConcurrentDictionary<WorkItemKey, int>();

	private readonly ConcurrentDictionary<WorkItemKey, InFlightInfo> _inFlightItems = new ConcurrentDictionary<WorkItemKey, InFlightInfo>();

	private readonly ConcurrentDictionary<(int x, int z, ChunkScale scale), CompletionCacheEntry> _chunkCompletionCache = new ConcurrentDictionary<(int, int, ChunkScale), CompletionCacheEntry>();

	private readonly int _completionCacheTrimTrigger = Math.Clamp((int)(WatershedsConfigAccess.Instance.CalculatedCacheSizes.MemoryBudgetBytes / 16384), 65536, 1000000);

	private static readonly long CompletionCacheEvictionHorizonTicks = TimeSpan.FromSeconds(60L).Ticks;

	private static readonly long CompletionCacheTrimThrottleTicks = TimeSpan.FromSeconds(30L).Ticks;

	private long _lastCompletionCacheTrimTicks;

	private int _completionCacheTrimRunning;

	private readonly ConcurrentDictionary<int, EnsuringInfo> _threadsCurrentlyEnsuring = new ConcurrentDictionary<int, EnsuringInfo>();

	[ThreadStatic]
	private static int _ensureNestingDepth;

	private const int MaxRetries = 3;

	private const int MaxBatchSize = 50;

	[ThreadStatic]
	private static long _lastCapacityCheckTicks;

	private const long CapacityCheckIntervalTicks = 5000000L;

	private static readonly (int dx, int dz)[] CardinalOffsets = new (int, int)[4]
	{
		(0, -1),
		(1, 0),
		(0, 1),
		(-1, 0)
	};

	private const int MaxDetailedExamples = 5;

	internal static bool VerboseHangDiagnostics = false;

	private long _lastHangRecoveryTicks;

	private const int HangRecoveryCooldownMs = 1000;

	private readonly ConcurrentDictionary<(int X, int Z, ChunkScale Scale), int> _permanentlyFailedChunks = new ConcurrentDictionary<(int, int, ChunkScale), int>();

	private readonly SpeculativeWorkList _speculativeWorkList = new SpeculativeWorkList();

	[ThreadStatic]
	private static long _lastSpeculativeProduceTicks;

	[ThreadStatic]
	private static HashSet<(int cellX, int cellZ)> _produceVisitedScratch;

	[ThreadStatic]
	private static HashSet<(int cellX, int cellZ)> _produceAnchorsScratch;

	private readonly ConcurrentDictionary<(int cellX, int cellZ), byte> _fullyCreatedCells = new ConcurrentDictionary<(int, int), byte>();

	private int _fullyCreatedApproxCount;

	private const int FullyCreatedCellCap = 131072;

	private const int SpeculativePopAttempts = 8;

	private const int LargeChunksPerMassiveAxis = 2;

	private const int SmallChunksPerMassiveAxis = 4;

	private const int MaxAnchorsPerScan = 6;

	private const int SpeculativeInnerMinMassiveCells = 2;

	private const int SpeculativeMaxCellsScannedPerProduce = 1024;

	private const int MinAnchorsPerDriftHalf = 2;

	private const float MinDriftMagnitudeMassiveCells = 0.75f;

	private readonly ConcurrentDictionary<(int cellX, int cellZ), long> _recentAnchorCells = new ConcurrentDictionary<(int, int), long>();

	private static readonly long RecentAnchorTtlTicks = 30000000L;

	private long _lastAnchorRecordedTicks;

	private const int WorkerIdleExitThresholdMs = 5000;

	private const int MaxSpinBeforeSleep = 100;

	private const int MaxSleepBeforeWait = 10;

	private static int MinimumWorkersTakingNewWork
	{
		get
		{
			int mIN_WORKERS_WHEN_MEMORY_IS_CRITICAL = WatershedsConfigAccess.MIN_WORKERS_WHEN_MEMORY_IS_CRITICAL;
			int num = 4;
			if (mIN_WORKERS_WHEN_MEMORY_IS_CRITICAL <= 0)
			{
				return num;
			}
			return Math.Max(mIN_WORKERS_WHEN_MEMORY_IS_CRITICAL, num);
		}
	}

	private Action<WorkItem> PushDelegate => workRegionManager.Push;

	public bool HasLiveAnchors => HasRecentAnchors();

	public long MillisecondsSinceLastRequest
	{
		get
		{
			long num = Volatile.Read(in _lastAnchorRecordedTicks);
			if (num != 0L)
			{
				return (DateTime.UtcNow.Ticks - num) / 10000;
			}
			return -1L;
		}
	}

	private static int SpeculativeTargetsPerScan => Math.Max(1, WatershedsConfigAccess.SPECULATIVE_TARGETS_PER_PRODUCE);

	private static int TargetWorkerCount => Math.Max(1, Environment.ProcessorCount - 2);

	private static GenerationPressureMonitor BuildPressureMonitor(WatershedChunkStorage storage, ICoreServerAPI api)
	{
		ILogger logger = api?.Logger;
		GenerationPressureMonitor generationPressureMonitor = new GenerationPressureMonitor(() => storage?.GetChunkCacheFill() ?? default(ChunkCacheFillReport), logger);
		WarnIfWorkingSetDoesNotFit(generationPressureMonitor, storage);
		return generationPressureMonitor;
	}

	private static void WarnIfWorkingSetDoesNotFit(GenerationPressureMonitor monitor, WatershedChunkStorage storage)
	{
		var (scale, num) = LargestCone();
		if (num <= 0)
		{
			return;
		}
		long num2 = storage?.MeasuredChunkBytes(scale) ?? 0;
		if (num2 > 0)
		{
			long num3 = (long)((double)num * (double)num2 * 1.5);
			long chunkPoolBudgetBytes = WatershedsConfigAccess.Instance.CalculatedCacheSizes.ChunkPoolBudgetBytes;
			if (num3 > chunkPoolBudgetBytes)
			{
				string value = (WatershedsConfigAccess.SLOW_GENERATION_WHEN_MEMORY_IS_TIGHT ? "Generation will run slower on purpose - no prewarming ahead of you, and only a few threads picking up new work - so it keeps moving instead of writing chunks out and reading them straight back in." : "Slowing generation down when memory is tight is switched off, so expect long stalls while chunks are written out and read straight back in.");
				monitor.ReportWorkingSetDoesNotFit($"[Watersheds] Generating one chunk here can need about {num:N0} chunks of watershed data in memory at once (~{num3 / 1048576:N0} MB), and there is only room for about {chunkPoolBudgetBytes / 1048576:N0} MB. {value} This world is locked to MaxStreamLength {WatershedsConfigAccess.MAX_STREAM_LENGTH} and cannot be changed; new worlds made with a smaller value " + "need much less memory.");
			}
		}
	}

	private static (ChunkScale Scale, long ChunkCount) LargestCone()
	{
		ChunkScale item = ChunkScale.Small;
		long num = 0L;
		for (int i = 0; i < 3; i++)
		{
			ChunkScale chunkScale = (ChunkScale)i;
			if (!WorkUnitDefinitions.Layout(chunkScale).IsEmpty)
			{
				long num2 = DiamondChunkCount(ConeReachInScaleChunks(chunkScale));
				if (num2 > num)
				{
					num = num2;
					item = chunkScale;
				}
			}
		}
		return (Scale: item, ChunkCount: num);
	}

	private static long DiamondChunkCount(int radius)
	{
		if (radius <= 0)
		{
			return (radius == 0) ? 1 : 0;
		}
		long num = radius;
		return 2 * num * num + 2 * num + 1;
	}

	private bool TryStartTakingNewWork()
	{
		int num = WorkersAllowedToTakeNewWork();
		int num2;
		do
		{
			num2 = Volatile.Read(in _workersTakingNewWork);
			if (num2 >= num)
			{
				return false;
			}
		}
		while (Interlocked.CompareExchange(ref _workersTakingNewWork, num2 + 1, num2) != num2);
		return true;
	}

	private void FinishTakingNewWork()
	{
		Interlocked.Decrement(ref _workersTakingNewWork);
	}

	private static void WaitBeforeTakingNewWork()
	{
		Thread.Sleep(25);
	}

	private int WorkersAllowedToTakeNewWork()
	{
		if (!pressure.LimitWorkersTakingNewWork)
		{
			return int.MaxValue;
		}
		return MinimumWorkersTakingNewWork;
	}

	public SmallWatershedChunk TryGetSmallChunk(int x, int z)
	{
		return chunkStorage.GetSmall((X: x, Z: z));
	}

	public LargeWatershedChunk TryGetLargeChunk(int x, int z)
	{
		return chunkStorage.GetLarge((X: x, Z: z));
	}

	public MassiveWatershedChunk TryGetMassiveChunk(int x, int z)
	{
		return chunkStorage.GetMassive((X: x, Z: z));
	}

	private int GetEffectiveNextWorkUnit(WatershedChunk chunk, ChunkScale scale)
	{
		int num = chunk?.CompletedWorkUnit ?? (-1);
		ScaleWorkUnitLayout scaleWorkUnitLayout = WorkUnitDefinitions.Layout(scale);
		if (num < scaleWorkUnitLayout.First)
		{
			return scaleWorkUnitLayout.First;
		}
		ChunkScale? chunkScale = scale.ParentScale();
		if (chunkScale.HasValue)
		{
			ChunkScale valueOrDefault = chunkScale.GetValueOrDefault();
			(int X, int Z) coordinate = chunk.GetCoordinate();
			int item = coordinate.X;
			int item2 = coordinate.Z;
			(int x, int z) tuple = WorkItem.AncestorCoordinate(item, item2, 1);
			int item3 = tuple.x;
			int item4 = tuple.z;
			ScaleWorkUnitLayout scaleWorkUnitLayout2 = WorkUnitDefinitions.Layout(valueOrDefault);
			CrossScaleGate[] array = CrossScaleGates.For(scale);
			for (int i = 0; i < array.Length; i++)
			{
				CrossScaleGate crossScaleGate = array[i];
				if (num >= crossScaleGate.LocalPrerequisite && num < crossScaleGate.LocalGatedUnit)
				{
					int num2 = GetChunk(item3, item4, valueOrDefault)?.CompletedWorkUnit ?? scaleWorkUnitLayout2.First;
					if (num2 < crossScaleGate.ParentRequiredUnit)
					{
						return num2 + 1;
					}
				}
			}
		}
		return num + 1;
	}

	private IEnumerable<WorkItem> BuildWorkUnitDependencies(WorkItem item, int effectiveNextNeeded)
	{
		ChunkScale scale = item.Scale;
		ChunkScale nextScale = WorkUnitDefinitions.GetScaleForWorkUnit(effectiveNextNeeded);
		if (nextScale == scale.ParentScale())
		{
			yield return WorkItem.ForParentScale(item.ChunkX, item.ChunkZ, effectiveNextNeeded);
		}
		else if (nextScale == scale.ChildScale())
		{
			int childBaseX = item.ChunkX * 2;
			int childBaseZ = item.ChunkZ * 2;
			int childLast = WorkUnitDefinitions.Layout(nextScale).Last;
			for (int dx = 0; dx <= 1; dx++)
			{
				for (int dz = 0; dz <= 1; dz++)
				{
					int chunkX = childBaseX + dx;
					int chunkZ = childBaseZ + dz;
					WatershedChunk chunk = GetChunk(chunkX, chunkZ, nextScale);
					int num = ((chunk == null) ? WorkUnitDefinitions.SlopeSampleWorkUnit(nextScale) : GetEffectiveNextWorkUnit(chunk, nextScale));
					if (num <= childLast)
					{
						yield return new WorkItem(chunkX, chunkZ, num);
					}
				}
			}
		}
		else
		{
			yield return new WorkItem(item.ChunkX, item.ChunkZ, effectiveNextNeeded);
		}
	}

	public void PushIfReady(int chunkX, int chunkZ, int targetWorkUnit)
	{
		ChunkScale scaleForWorkUnit = WorkUnitDefinitions.GetScaleForWorkUnit(targetWorkUnit);
		int num = scaleForWorkUnit.SmallChunksPerAxis();
		int num2 = chunkX * num;
		int num3 = chunkZ * num;
		if (IsSmallChunkInBounds(num2, num3) && IsSmallChunkInBounds(num2 + num - 1, num3 + num - 1))
		{
			RecordSpeculativeAnchor(chunkX, chunkZ, scaleForWorkUnit);
			WorkItem item = new WorkItem(chunkX, chunkZ, targetWorkUnit);
			WatershedChunk chunk = GetChunk(chunkX, chunkZ, scaleForWorkUnit);
			if ((chunk == null || chunk.CompletedWorkUnit < targetWorkUnit) && !IsChunkPermanentlyFailed(chunkX, chunkZ, scaleForWorkUnit, targetWorkUnit))
			{
				workRegionManager.Push(item);
			}
		}
	}

	public void TryPushIfReadyUnderCap(int chunkX, int chunkZ, int targetWorkUnit)
	{
		if (workRegionManager.GetTotalApproximateCount() < 4096)
		{
			PushIfReady(chunkX, chunkZ, targetWorkUnit);
		}
	}

	public WatershedGeneration GetWatershedGeneration()
	{
		return watershedGeneration;
	}

	public SmallWatershedChunk EnsureSmallChunkAtWorkUnit(int x, int z, int targetWorkUnit)
	{
		return EnsureChunkAtWorkUnitInternal(x, z, targetWorkUnit, ChunkScale.Small, TryGetSmallChunk, IsSmallChunkInBounds);
	}

	public LargeWatershedChunk EnsureLargeChunkAtWorkUnit(int x, int z, int targetWorkUnit)
	{
		return EnsureChunkAtWorkUnitInternal(x, z, targetWorkUnit, ChunkScale.Large, TryGetLargeChunk, IsLargeChunkInBounds);
	}

	public MassiveWatershedChunk EnsureMassiveChunkAtWorkUnit(int x, int z, int targetWorkUnit)
	{
		return EnsureChunkAtWorkUnitInternal(x, z, targetWorkUnit, ChunkScale.Massive, TryGetMassiveChunk, IsMassiveChunkInBounds);
	}

	public SmallWatershedChunk EnsureSmallChunkAtStage(int x, int z, GenerationStage stage)
	{
		int lastWorkUnitForStage = WorkUnitDefinitions.GetLastWorkUnitForStage(stage);
		return EnsureSmallChunkAtWorkUnit(x, z, lastWorkUnitForStage);
	}

	public LargeWatershedChunk EnsureLargeChunkAtStage(int x, int z, GenerationStage stage)
	{
		int lastWorkUnitForStage = WorkUnitDefinitions.GetLastWorkUnitForStage(stage);
		return EnsureLargeChunkAtWorkUnit(x, z, lastWorkUnitForStage);
	}

	public MassiveWatershedChunk EnsureMassiveChunkAtStage(int x, int z, GenerationStage stage)
	{
		int lastWorkUnitForStage = WorkUnitDefinitions.GetLastWorkUnitForStage(stage);
		return EnsureMassiveChunkAtWorkUnit(x, z, lastWorkUnitForStage);
	}

	private TChunk EnsureChunkAtWorkUnitInternal<TChunk>(int x, int z, int targetWorkUnit, ChunkScale scale, System.Func<int, int, TChunk> tryGetChunk, System.Func<int, int, bool> isInBounds) where TChunk : WatershedChunk
	{
		if (_shutdownRequested)
		{
			return null;
		}
		if (!isInBounds(x, z))
		{
			return null;
		}
		RecordSpeculativeAnchor(x, z, scale);
		TChunk val = tryGetChunk(x, z);
		if (val != null && val.CompletedWorkUnit >= targetWorkUnit)
		{
			return val;
		}
		if (IsChunkPermanentlyFailed(x, z, scale, targetWorkUnit))
		{
			return null;
		}
		if (_shutdownRequested)
		{
			return null;
		}
		EnsureWorkersStarted();
		(int, int, ChunkScale) key = (x, z, scale);
		ChunkCompletionWaiter chunkCompletionWaiter;
		while (true)
		{
			ChunkCompletionWaiter created = null;
			ChunkCompletionWaiter orAdd = _completionWaiters.GetOrAdd(key, ((int X, int Z, ChunkScale Scale) _) => created = new ChunkCompletionWaiter(targetWorkUnit));
			if (orAdd == created)
			{
				chunkCompletionWaiter = orAdd;
				break;
			}
			created?.Dispose();
			if (orAdd.TryAddRef())
			{
				chunkCompletionWaiter = orAdd;
				break;
			}
			((ICollection<KeyValuePair<(int, int, ChunkScale), ChunkCompletionWaiter>>)_completionWaiters).Remove(new KeyValuePair<(int, int, ChunkScale), ChunkCompletionWaiter>(key, orAdd));
		}
		chunkCompletionWaiter.UpdateTarget(targetWorkUnit);
		int currentManagedThreadId = Environment.CurrentManagedThreadId;
		(int regionX, int regionZ) regionForChunk = WorkRegion.GetRegionForChunk(x, z, scale);
		int item = regionForChunk.regionX;
		int item2 = regionForChunk.regionZ;
		bool flag = _threadsCurrentlyEnsuring.TryGetValue(currentManagedThreadId, out var value);
		_ensureNestingDepth++;
		_threadsCurrentlyEnsuring[currentManagedThreadId] = new EnsuringInfo(x, z, scale, targetWorkUnit, item, item2, _ensureNestingDepth, DateTime.UtcNow.Ticks);
		try
		{
			workRegionManager.Push(new WorkItem(x, z, targetWorkUnit));
			int num = 0;
			while (true)
			{
				RecordSpeculativeAnchor(x, z, scale);
				if (_shutdownRequested)
				{
					return null;
				}
				if (WorldgenPauseCoordination.ShouldBailForPause)
				{
					return tryGetChunk(x, z);
				}
				if (IsChunkPermanentlyFailed(x, z, scale, targetWorkUnit))
				{
					return null;
				}
				val = tryGetChunk(x, z);
				if (val != null && val.CompletedWorkUnit >= targetWorkUnit)
				{
					return val;
				}
				if (chunkCompletionWaiter.IsSet)
				{
					val = tryGetChunk(x, z);
					if (val != null && val.CompletedWorkUnit >= targetWorkUnit)
					{
						return val;
					}
					chunkCompletionWaiter.Reset();
				}
				if (TryProcessRegionBatch())
				{
					num = 0;
					TrySignalCompletions();
					TryEnsureWorkerCapacity();
				}
				else if (++num > 5)
				{
					num = 0;
					val = WaitForCompletionAndRecoverLostWork(x, z, targetWorkUnit, chunkCompletionWaiter, tryGetChunk);
					if (val != null)
					{
						break;
					}
				}
				else
				{
					Thread.SpinWait(3);
				}
			}
			return val;
		}
		finally
		{
			_ensureNestingDepth--;
			if (flag)
			{
				_threadsCurrentlyEnsuring[currentManagedThreadId] = value;
			}
			else
			{
				_threadsCurrentlyEnsuring.TryRemove(currentManagedThreadId, out var _);
			}
			if (chunkCompletionWaiter.DecrementRef())
			{
				((ICollection<KeyValuePair<(int, int, ChunkScale), ChunkCompletionWaiter>>)_completionWaiters).Remove(new KeyValuePair<(int, int, ChunkScale), ChunkCompletionWaiter>(key, chunkCompletionWaiter));
				chunkCompletionWaiter.Dispose();
			}
		}
	}

	private TChunk WaitForCompletionAndRecoverLostWork<TChunk>(int x, int z, int targetWorkUnit, ChunkCompletionWaiter waiter, System.Func<int, int, TChunk> tryGetChunk) where TChunk : WatershedChunk
	{
		waiter.Wait(8);
		EnsureWorkersStarted();
		TChunk val = tryGetChunk(x, z);
		if (val != null && val.CompletedWorkUnit >= targetWorkUnit)
		{
			return val;
		}
		WorkItem item = new WorkItem(x, z, targetWorkUnit);
		bool flag = _inFlightItems.ContainsKey(new WorkItemKey(item));
		bool flag2 = workRegionManager.ContainsWorkItem(item);
		bool flag3 = IsItemWaitingForDependencies(item);
		bool flag4 = !flag && !flag2 && !flag3;
		bool flag5 = val != null && !flag && !flag3 && !workRegionManager.HasAnyWork();
		if (flag4 | flag5)
		{
			workRegionManager.Push(item);
			EnsureWorkersStarted();
		}
		return null;
	}

	private void RegisterWithDependencies(WorkItem waiter, List<WorkItem> dependencies, WorkRegion waiterRegion)
	{
		if (dependencies == null || dependencies.Count == 0)
		{
			return;
		}
		HashSet<WorkItem> hashSet = new HashSet<WorkItem>();
		foreach (WorkItem dependency in dependencies)
		{
			hashSet.Add(dependency);
		}
		HashSet<WorkItem> hashSet2 = hashSet;
		if (hashSet2.Count != dependencies.Count)
		{
			dependencies = hashSet2.ToList();
		}
		WorkItemKey workItemKey = new WorkItemKey(waiter);
		if (waiterRegion.RegisterWaitingItem(waiter, dependencies.Count) == null)
		{
			return;
		}
		Stopwatch started = ThreadStaticStopwatches.GetStarted(6);
		int num = 0;
		foreach (WorkItem dependency2 in dependencies)
		{
			(int regionX, int regionZ) regionForWorkItem = WorkRegion.GetRegionForWorkItem(dependency2);
			int item = regionForWorkItem.regionX;
			int item2 = regionForWorkItem.regionZ;
			WorkRegion orCreateRegion = workRegionManager.GetOrCreateRegion(item, item2);
			orCreateRegion.RegisterDependencyWaiter(dependency2.ChunkX, dependency2.ChunkZ, dependency2.TargetWorkUnit, workItemKey, waiterRegion);
			num++;
		}
		started.Stop();
		Stopwatch started2 = ThreadStaticStopwatches.GetStarted(7);
		if (waiterRegion.IsWaitingForDependencies(workItemKey))
		{
			foreach (WorkItem dependency3 in dependencies)
			{
				if (IsChunkPermanentlyFailed(dependency3.ChunkX, dependency3.ChunkZ, dependency3.Scale, dependency3.TargetWorkUnit) || (_chunkCompletionCache.TryGetValue((dependency3.ChunkX, dependency3.ChunkZ, dependency3.Scale), out var value) && value.CompletedWorkUnit >= dependency3.TargetWorkUnit))
				{
					(int regionX, int regionZ) regionForWorkItem2 = WorkRegion.GetRegionForWorkItem(dependency3);
					int item3 = regionForWorkItem2.regionX;
					int item4 = regionForWorkItem2.regionZ;
					WorkRegion workRegion = workRegionManager.TryGetRegion(item3, item4);
					if (workRegion != null && workRegion.RemoveDependencyWaiter(dependency3.ChunkX, dependency3.ChunkZ, dependency3.TargetWorkUnit, workItemKey))
					{
						waiterRegion.TryDecrementWaitingItem(workItemKey, PushDelegate);
					}
				}
			}
		}
		started2.Stop();
	}

	private void NotifyDependencyComplete(int chunkX, int chunkZ, ChunkScale scale, int completedWorkUnit)
	{
		long nowTicks = DateTime.UtcNow.Ticks;
		_chunkCompletionCache.AddOrUpdate((chunkX, chunkZ, scale), new CompletionCacheEntry(completedWorkUnit, nowTicks), ((int x, int z, ChunkScale scale) _, CompletionCacheEntry existing) => new CompletionCacheEntry(Math.Max(existing.CompletedWorkUnit, completedWorkUnit), nowTicks));
		MaybeTrimCompletionCache();
		var (regionX, regionZ) = WorkRegion.GetRegionForChunk(chunkX, chunkZ, scale);
		workRegionManager.TryGetRegion(regionX, regionZ)?.NotifyDependencyComplete(chunkX, chunkZ, completedWorkUnit, PushDelegate);
	}

	private void MaybeTrimCompletionCache()
	{
		long ticks = DateTime.UtcNow.Ticks;
		long num = Volatile.Read(in _lastCompletionCacheTrimTicks);
		if (ticks - num < CompletionCacheTrimThrottleTicks || Interlocked.CompareExchange(ref _lastCompletionCacheTrimTicks, ticks, num) != num || _chunkCompletionCache.Count <= _completionCacheTrimTrigger || Interlocked.Exchange(ref _completionCacheTrimRunning, 1) == 1)
		{
			return;
		}
		Task.Run(() =>
		{
			try
			{
				TrimCompletionCache();
			}
			catch
			{
			}
			finally
			{
				Interlocked.Exchange(ref _completionCacheTrimRunning, 0);
			}
		});
	}

	private void TrimCompletionCache()
	{
		long num = DateTime.UtcNow.Ticks - CompletionCacheEvictionHorizonTicks;
		int num2 = 0;
		foreach (KeyValuePair<(int, int, ChunkScale), CompletionCacheEntry> item in _chunkCompletionCache)
		{
			if (item.Value.PublishedTicks < num && ((ICollection<KeyValuePair<(int, int, ChunkScale), CompletionCacheEntry>>)_chunkCompletionCache).Remove(item))
			{
				num2++;
			}
		}
	}

	private bool IsItemWaitingForDependencies(WorkItem item)
	{
		var (regionX, regionZ) = WorkRegion.GetRegionForWorkItem(item);
		return workRegionManager.TryGetRegion(regionX, regionZ)?.IsWaitingForDependencies(new WorkItemKey(item)) ?? false;
	}

	private bool IsSmallChunkInBounds(int x, int z)
	{
		return IsChunkCoordinateInBounds(x, z, ChunkScale.Small);
	}

	private bool IsLargeChunkInBounds(int x, int z)
	{
		return IsChunkCoordinateInBounds(x, z, ChunkScale.Large);
	}

	private bool IsMassiveChunkInBounds(int x, int z)
	{
		return IsChunkCoordinateInBounds(x, z, ChunkScale.Massive);
	}

	private bool IsChunkCoordinateInBounds(int x, int z, ChunkScale scale)
	{
		int num = api.WorldManager.MapSizeX / scale.BlockSize();
		int num2 = api.WorldManager.MapSizeZ / scale.BlockSize();
		if (x >= 0 && x < num && z >= 0)
		{
			return z < num2;
		}
		return false;
	}

	private void TrySignalCompletions()
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(4);
		foreach (KeyValuePair<(int, int, ChunkScale), ChunkCompletionWaiter> completionWaiter in _completionWaiters)
		{
			(int, int, ChunkScale) key = completionWaiter.Key;
			int item = key.Item1;
			int item2 = key.Item2;
			ChunkScale item3 = key.Item3;
			ChunkCompletionWaiter value = completionWaiter.Value;
			if (!value.IsSet)
			{
				WatershedChunk chunk = GetChunk(item, item2, item3);
				if (chunk != null && chunk.CompletedWorkUnit >= value.TargetWorkUnit)
				{
					value.Signal();
				}
			}
		}
		started.Stop();
	}

	private void TrySignalCompletion(int chunkX, int chunkZ, ChunkScale scale, int completedWorkUnit)
	{
		(int, int, ChunkScale) key = (chunkX, chunkZ, scale);
		if (_completionWaiters.TryGetValue(key, out var value) && completedWorkUnit >= value.TargetWorkUnit)
		{
			value.Signal();
		}
	}

	public void Dispose()
	{
		if (disposed)
		{
			return;
		}
		_shutdownRequested = true;
		workRegionManager.SetWorkAddedCallback(null);
		if (_workerThreads.Count > 0)
		{
			for (int i = 0; i < _workerThreads.Count; i++)
			{
				try
				{
					_workAvailableSignal.Set();
				}
				catch (ObjectDisposedException)
				{
					break;
				}
			}
			foreach (Thread workerThread in _workerThreads)
			{
				if (workerThread != null && workerThread.IsAlive && !workerThread.Join(1000))
				{
					api.Logger.Warning("[Watersheds] Worker thread " + workerThread.Name + " did not terminate gracefully");
				}
			}
			_workerThreads.Clear();
		}
		_workAvailableSignal?.Dispose();
		foreach (ChunkCompletionWaiter value in _completionWaiters.Values)
		{
			value.Dispose();
		}
		_completionWaiters.Clear();
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			allRegion.ClearWaitingItems();
		}
		workRegionManager.Clear();
		_inFlightItems.Clear();
		_threadsCurrentlyEnsuring.Clear();
		_permanentlyFailedChunks.Clear();
		_speculativeWorkList.Clear();
		_recentAnchorCells.Clear();
		Volatile.Write(ref _lastAnchorRecordedTicks, 0L);
		_retryCount.Clear();
		_chunkCompletionCache.Clear();
		disposed = true;
	}

	private List<WorkItem> GetQuickDependencyCheck(WorkItem item, WatershedChunk chunk)
	{
		int inProgressWorkUnit = chunk.InProgressWorkUnit;
		if (inProgressWorkUnit >= 0 && inProgressWorkUnit != item.TargetWorkUnit)
		{
			int num = 1;
			List<WorkItem> list = new List<WorkItem>(num);
			CollectionsMarshal.SetCount(list, num);
			CollectionsMarshal.AsSpan(list)[0] = new WorkItem(item.ChunkX, item.ChunkZ, inProgressWorkUnit);
			return list;
		}
		int effectiveNextWorkUnit = GetEffectiveNextWorkUnit(chunk, item.Scale);
		if (effectiveNextWorkUnit < item.TargetWorkUnit)
		{
			List<WorkItem> list2 = BuildWorkUnitDependencies(item, effectiveNextWorkUnit).ToList();
			if (list2.Count <= 0)
			{
				return null;
			}
			return list2;
		}
		IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
		int requiredNeighborWorkUnit = executor.GetRequiredNeighborWorkUnit(item.TargetWorkUnit);
		if (requiredNeighborWorkUnit >= 0 && !executor.ConeTerminatesAtDrains)
		{
			ChunkScale scaleForWorkUnit = WorkUnitDefinitions.GetScaleForWorkUnit(requiredNeighborWorkUnit);
			List<WorkItem> list3 = null;
			(int, int)[] cardinalOffsets = CardinalOffsets;
			for (int i = 0; i < cardinalOffsets.Length; i++)
			{
				var (dx, dz) = cardinalOffsets[i];
				var (chunkX, chunkZ) = NeighbourCoordinateAtScale(item, dx, dz, scaleForWorkUnit);
				if (!IsChunkInBounds(chunkX, chunkZ, scaleForWorkUnit))
				{
					continue;
				}
				WatershedChunk chunk2 = GetChunk(chunkX, chunkZ, scaleForWorkUnit);
				if (chunk2 == null || chunk2.CompletedWorkUnit < requiredNeighborWorkUnit)
				{
					if (list3 == null)
					{
						list3 = new List<WorkItem>();
					}
					list3.Add(new WorkItem(chunkX, chunkZ, requiredNeighborWorkUnit));
				}
			}
			if (list3 != null && list3.Count > 0)
			{
				return list3;
			}
		}
		return null;
	}

	private static (int checkX, int checkZ) NeighbourCoordinateAtScale(WorkItem item, int dx, int dz, ChunkScale requiredScale)
	{
		ChunkScale scale = item.Scale;
		if (requiredScale == scale.ParentScale())
		{
			return (checkX: (item.ChunkX + dx) / 2, checkZ: (item.ChunkZ + dz) / 2);
		}
		if (requiredScale == scale.ChildScale())
		{
			return (checkX: item.ChunkX * 2 + ((dx > 0) ? 1 : 0) + dx, checkZ: item.ChunkZ * 2 + ((dz > 0) ? 1 : 0) + dz);
		}
		return (checkX: item.ChunkX + dx, checkZ: item.ChunkZ + dz);
	}

	private IEnumerable<WorkItem> GetMissingNeighborDependencies(WorkItem item)
	{
		IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
		int requiredNeighborUnit = executor.GetRequiredNeighborWorkUnit(item.TargetWorkUnit);
		if (requiredNeighborUnit < 0)
		{
			yield break;
		}
		ChunkScale requiredScale = WorkUnitDefinitions.GetScaleForWorkUnit(requiredNeighborUnit);
		ChunkScale itemScale = item.Scale;
		bool coneTerminatesAtDrains = executor.ConeTerminatesAtDrains;
		(int dx, int dz)[] cardinalOffsets = CardinalOffsets;
		for (int i = 0; i < cardinalOffsets.Length; i++)
		{
			(int dx, int dz) tuple = cardinalOffsets[i];
			int item2 = tuple.dx;
			int item3 = tuple.dz;
			int num = item.ChunkX + item2;
			int num2 = item.ChunkZ + item3;
			if (requiredScale == itemScale.ParentScale())
			{
				int chunkX = num / 2;
				int chunkZ = num2 / 2;
				if (IsChunkInBounds(chunkX, chunkZ, requiredScale))
				{
					WatershedChunk chunk = GetChunk(chunkX, chunkZ, requiredScale);
					if (chunk == null || chunk.CompletedWorkUnit < requiredNeighborUnit)
					{
						yield return new WorkItem(chunkX, chunkZ, requiredNeighborUnit);
					}
				}
			}
			else
			{
				if (!IsChunkInBounds(num, num2, itemScale))
				{
					continue;
				}
				if (coneTerminatesAtDrains)
				{
					if (!chunkStorage.TryGetChunkType((X: num, Z: num2), itemScale, out var chunkType))
					{
						yield return new WorkItem(num, num2, WorkUnitDefinitions.SlopeSampleWorkUnit(itemScale));
						continue;
					}
					if (chunkType.IsBlockingType())
					{
						continue;
					}
				}
				WatershedChunk chunk2 = GetChunk(num, num2, itemScale);
				if (chunk2 == null || chunk2.CompletedWorkUnit < requiredNeighborUnit)
				{
					yield return new WorkItem(num, num2, requiredNeighborUnit);
				}
			}
		}
	}

	private IEnumerable<WorkItem> GetMissingExtendedDependencies(WorkItem item)
	{
		IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
		foreach (ExtendedDependency extendedDependency in executor.GetExtendedDependencies(item.ChunkX, item.ChunkZ, item.TargetWorkUnit))
		{
			if (!IsChunkInBounds(extendedDependency.ChunkX, extendedDependency.ChunkZ, extendedDependency.Scale))
			{
				continue;
			}
			int num = GateLoweredRequiredWorkUnit(extendedDependency);
			(int, int, ChunkScale) key = (extendedDependency.ChunkX, extendedDependency.ChunkZ, extendedDependency.Scale);
			if (_chunkCompletionCache.TryGetValue(key, out var value))
			{
				if (value.CompletedWorkUnit < num)
				{
					yield return new WorkItem(extendedDependency.ChunkX, extendedDependency.ChunkZ, num);
				}
				continue;
			}
			WatershedChunk chunk = GetChunk(extendedDependency.ChunkX, extendedDependency.ChunkZ, extendedDependency.Scale);
			if (chunk == null)
			{
				yield return new WorkItem(extendedDependency.ChunkX, extendedDependency.ChunkZ, num);
				continue;
			}
			_chunkCompletionCache.TryAdd(key, new CompletionCacheEntry(chunk.CompletedWorkUnit, DateTime.UtcNow.Ticks));
			if (chunk.CompletedWorkUnit < num)
			{
				yield return new WorkItem(extendedDependency.ChunkX, extendedDependency.ChunkZ, num);
			}
		}
	}

	private int GateLoweredRequiredWorkUnit(ExtendedDependency dependency)
	{
		if (!WorkUnitDefinitions.IsPrunableUpperWorkUnit(dependency.RequiredWorkUnit))
		{
			return dependency.RequiredWorkUnit;
		}
		ChunkScale scale = dependency.Scale;
		bool? cachedIsStreamPossible = chunkStorage.GetCachedIsStreamPossible((X: dependency.ChunkX, Z: dependency.ChunkZ), scale);
		if (cachedIsStreamPossible == false)
		{
			int num = WorkUnitDefinitions.GateFloor(scale);
			if (num < dependency.RequiredWorkUnit)
			{
				return num;
			}
		}
		_ = cachedIsStreamPossible == true;
		return dependency.RequiredWorkUnit;
	}

	private void PushToAppropriateRegion(WorkItem dependency)
	{
		workRegionManager.Push(dependency);
	}

	private (bool pushedAny, (int x, int z)? targetRegionCoordinate) TryPushUncoveredDependencies(List<WorkItem> dependencies, WorkRegion currentRegion)
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(4);
		bool item = false;
		(int, int)? item2 = null;
		int num = 0;
		int num2 = 0;
		foreach (WorkItem dependency in dependencies)
		{
			num++;
			if (IsDependencyAlreadyCovered(dependency))
			{
				num2++;
				continue;
			}
			PushToAppropriateRegion(dependency);
			item = true;
			if (!item2.HasValue)
			{
				var (num3, num4) = WorkRegion.GetRegionForWorkItem(dependency);
				if (num3 != currentRegion.RegionX || num4 != currentRegion.RegionZ)
				{
					item2 = (num3, num4);
				}
			}
		}
		started.Stop();
		return (pushedAny: item, targetRegionCoordinate: item2);
	}

	private bool IsDependencyAlreadyCovered(WorkItem dependency)
	{
		if (_chunkCompletionCache.TryGetValue((dependency.ChunkX, dependency.ChunkZ, dependency.Scale), out var value) && value.CompletedWorkUnit >= dependency.TargetWorkUnit)
		{
			WatershedChunk chunk = GetChunk(dependency.ChunkX, dependency.ChunkZ, dependency.Scale);
			if (chunk != null && chunk.CompletedWorkUnit >= dependency.TargetWorkUnit)
			{
				return true;
			}
			_chunkCompletionCache.TryRemove((dependency.ChunkX, dependency.ChunkZ, dependency.Scale), out var _);
		}
		if (_inFlightItems.ContainsKey(new WorkItemKey(dependency)))
		{
			return true;
		}
		if (IsItemWaitingForDependencies(dependency))
		{
			return true;
		}
		if (workRegionManager.ContainsWorkItem(dependency))
		{
			return true;
		}
		return false;
	}

	private void RepushToBack(WorkItem item)
	{
		workRegionManager.PushToBack(item);
	}

	private bool IsChunkInBounds(int chunkX, int chunkZ, ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => IsSmallChunkInBounds(chunkX, chunkZ), 
			ChunkScale.Large => IsLargeChunkInBounds(chunkX, chunkZ), 
			ChunkScale.Massive => IsMassiveChunkInBounds(chunkX, chunkZ), 
			_ => throw new ArgumentOutOfRangeException("scale", scale, "Unmapped scale"), 
		};
	}

	public int GetApproximatePendingWorkCount()
	{
		return workRegionManager.GetTotalApproximateCount();
	}

	public bool HasPendingWork()
	{
		return workRegionManager.HasAnyWork();
	}

	public string GetRegionSummary()
	{
		IEnumerable<WorkRegion> allRegions = workRegionManager.GetAllRegions();
		int num = 0;
		int num2 = 0;
		foreach (WorkRegion item in allRegions)
		{
			if (item.ApproximateCount > 0)
			{
				num += item.ApproximateCount;
				num2++;
			}
		}
		return $"Active regions: {num2}, Total pending work: {num}";
	}

	public void UpdateCacheSizesForProfiler()
	{
		int count = _chunkCompletionCache.Count;
		int num = 0;
		int num2 = 0;
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			num2++;
			if (allRegion.ApproximateCount > 0)
			{
				num++;
			}
		}
	}

	public string GetQueueStatusSummary()
	{
		int totalApproximateCount = workRegionManager.GetTotalApproximateCount();
		int count = _inFlightItems.Count;
		int value = Volatile.Read(in _activeWorkerCount);
		int value2 = Math.Max(1, WatershedsMod.MaxThreads - 1);
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			num4++;
			int approximateCount = allRegion.ApproximateCount;
			int waitingItemCount = allRegion.WaitingItemCount;
			int dependencyWaiterCount = allRegion.DependencyWaiterCount;
			num5 += approximateCount;
			num += waitingItemCount;
			num2 += dependencyWaiterCount;
			if (approximateCount > 0 || waitingItemCount > 0)
			{
				num3++;
			}
		}
		int count2 = _chunkCompletionCache.Count;
		int count3 = _completionWaiters.Count;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("=== Work Unit Queue Status ===");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Queue Counts:");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  In queue:              ");
		handler.AppendFormatted(totalApproximateCount);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  In-flight:             ");
		handler.AppendFormatted(count);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Waiting for deps:      ");
		handler.AppendFormatted(num);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Dependency waiters:    ");
		handler.AppendFormatted(num2);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Workers:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(26, 2, stringBuilder2);
		handler.AppendLiteral("  Active:                ");
		handler.AppendFormatted(value);
		handler.AppendLiteral("/");
		handler.AppendFormatted(value2);
		stringBuilder7.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Regions:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Active:                ");
		handler.AppendFormatted(num3);
		stringBuilder8.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Total:                 ");
		handler.AppendFormatted(num4);
		stringBuilder9.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("Caches:");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Completion cache:      ");
		handler.AppendFormatted(count2);
		stringBuilder10.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder11 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
		handler.AppendLiteral("  Completion waiters:    ");
		handler.AppendFormatted(count3);
		stringBuilder11.AppendLine(ref handler);
		stringBuilder.AppendLine();
		if (totalApproximateCount == 0 && count == 0 && num == 0)
		{
			stringBuilder.AppendLine("Status: IDLE (no work pending)");
		}
		else if (totalApproximateCount == 0 && count == 0 && num > 0)
		{
			stringBuilder.AppendLine("Status: POTENTIAL HANG (waiting items but no work in queue or in-flight)");
		}
		else
		{
			stringBuilder.AppendLine("Status: PROCESSING");
		}
		return stringBuilder.ToString();
	}

	public SmallWatershedChunk EnsureSmallChunkComplete(int chunkX, int chunkZ)
	{
		return EnsureSmallChunkAtWorkUnit(chunkX, chunkZ, WorkUnitDefinitions.SMALL_FINAL_PREPARATION);
	}

	public LargeWatershedChunk EnsureLargeChunkComplete(int chunkX, int chunkZ)
	{
		return EnsureLargeChunkAtWorkUnit(chunkX, chunkZ, WorkUnitDefinitions.LARGE_FINAL_PREPARATION);
	}

	private bool HasWaitingItems()
	{
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			if (allRegion.WaitingItemCount > 0)
			{
				return true;
			}
		}
		return false;
	}

	private void CheckForHangCondition()
	{
		long ticks = DateTime.UtcNow.Ticks;
		long num = Interlocked.Read(in _lastHangRecoveryTicks);
		long num2 = (ticks - num) / 10000;
		if (num2 < 1000 || Interlocked.CompareExchange(ref _lastHangRecoveryTicks, ticks, num) != num || !_inFlightItems.IsEmpty || workRegionManager.HasAnyWork())
		{
			return;
		}
		int num3 = 0;
		int num4 = 0;
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			num3 += allRegion.WaitingItemCount;
			num4 += allRegion.DependencyWaiterCount;
		}
		if (num3 > 0 || num4 > 0)
		{
			RecoverMissingDependencies();
		}
	}

	private RecoveryCounts RecoverMissingDependencies()
	{
		RecoveryCounts counts = default;
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			foreach (var dependencyWaiterDetail in allRegion.GetDependencyWaiterDetails())
			{
				(int, int, int) item = dependencyWaiterDetail.dep;
				IEnumerable<(WorkItemKey, int, int)> item2 = dependencyWaiterDetail.waiters;
				ChunkScale scaleForWorkUnit = WorkUnitDefinitions.GetScaleForWorkUnit(item.Item3);
				WorkItem item3 = new WorkItem(item.Item1, item.Item2, item.Item3);
				WorkItemKey key = new WorkItemKey(item3);
				WatershedChunk chunk = GetChunk(item.Item1, item.Item2, scaleForWorkUnit);
				if (chunk != null && chunk.CompletedWorkUnit >= item.Item3)
				{
					NotifyDependencyComplete(item.Item1, item.Item2, scaleForWorkUnit, item.Item3);
					counts.RenotifiedComplete++;
				}
				else if (IsChunkPermanentlyFailed(item.Item1, item.Item2, scaleForWorkUnit, item.Item3))
				{
					allRegion.NotifyDependencyComplete(item.Item1, item.Item2, item.Item3, PushDelegate);
					counts.PermanentlyFailed++;
				}
				else
				{
					if (workRegionManager.ContainsWorkItem(item3) || _inFlightItems.ContainsKey(key) || IsItemWaitingForDependencies(item3))
					{
						continue;
					}
					if (!IsChunkInBounds(item.Item1, item.Item2, scaleForWorkUnit))
					{
						NotifyDependencyComplete(item.Item1, item.Item2, scaleForWorkUnit, item.Item3);
						counts.OutOfBounds++;
					}
					else if (chunk == null)
					{
						int targetWorkUnit = WorkUnitDefinitions.SlopeSampleWorkUnit(scaleForWorkUnit);
						WorkItem item4 = new WorkItem(item.Item1, item.Item2, targetWorkUnit);
						if (!workRegionManager.ContainsWorkItem(item4) && !_inFlightItems.ContainsKey(new WorkItemKey(item4)) && !IsItemWaitingForDependencies(item4))
						{
							workRegionManager.Push(item4);
							counts.PushedSlopeSample++;
						}
					}
					else
					{
						int targetWorkUnit2 = chunk.CompletedWorkUnit + 1;
						WorkItem item5 = new WorkItem(item.Item1, item.Item2, targetWorkUnit2);
						if (!workRegionManager.ContainsWorkItem(item5) && !_inFlightItems.ContainsKey(new WorkItemKey(item5)) && !IsItemWaitingForDependencies(item5))
						{
							workRegionManager.Push(item5);
							counts.PushedNextWorkUnit++;
						}
					}
				}
			}
		}
		TryBreakCircularWaits(ref counts);
		return counts;
	}

	private void TryBreakCircularWaits(ref RecoveryCounts counts)
	{
		Dictionary<WorkItemKey, List<(int, int, int)>> dictionary = new Dictionary<WorkItemKey, List<(int, int, int)>>();
		Dictionary<(int, int), List<WorkItemKey>> dictionary2 = new Dictionary<(int, int), List<WorkItemKey>>();
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			foreach (var waitingItem in allRegion.GetWaitingItems())
			{
				WorkItemKey item = waitingItem.key;
				WaitingItemInfo item2 = waitingItem.info;
				dictionary[item] = new List<(int, int, int)>();
				(int, int) key = (item.ChunkX, item.ChunkZ);
				if (!dictionary2.TryGetValue(key, out var value))
				{
					value = (dictionary2[key] = new List<WorkItemKey>());
				}
				value.Add(item);
			}
			foreach (var (item3, enumerable) in allRegion.GetDependencyWaiterDetails())
			{
				foreach (var item5 in enumerable)
				{
					WorkItemKey item4 = item5.Item1;
					if (dictionary.TryGetValue(item4, out var value2))
					{
						value2.Add(item3);
					}
				}
			}
		}
		HashSet<WorkItemKey> visited = new HashSet<WorkItemKey>();
		HashSet<WorkItemKey> hashSet = new HashSet<WorkItemKey>();
		foreach (WorkItemKey key2 in dictionary.Keys)
		{
			hashSet.Clear();
			TraceDependencyChain(key2, dictionary, dictionary2, visited, hashSet, ref counts);
		}
	}

	private int TraceDependencyChain(WorkItemKey item, Dictionary<WorkItemKey, List<(int cx, int cz, int wu)>> waitingDependencies, Dictionary<(int cx, int cz), List<WorkItemKey>> waitingByChunk, HashSet<WorkItemKey> visited, HashSet<WorkItemKey> itemsInCurrentPath, ref RecoveryCounts counts)
	{
		if (!visited.Add(item))
		{
			return 0;
		}
		itemsInCurrentPath.Add(item);
		if (!waitingDependencies.TryGetValue(item, out List<(int, int, int)> value) || value.Count == 0)
		{
			WorkItem item2 = new WorkItem(item.ChunkX, item.ChunkZ, item.TargetWorkUnit);
			ForceRemoveFromWaiting(item2);
			workRegionManager.Push(item2);
			itemsInCurrentPath.Remove(item);
			counts.ForcePushedNoDeps++;
			return 1;
		}
		foreach (var item7 in value)
		{
			int item3 = item7.Item1;
			int item4 = item7.Item2;
			int item5 = item7.Item3;
			ChunkScale scaleForWorkUnit = WorkUnitDefinitions.GetScaleForWorkUnit(item5);
			if (!IsChunkInBounds(item3, item4, scaleForWorkUnit))
			{
				NotifyDependencyComplete(item3, item4, scaleForWorkUnit, item5);
				itemsInCurrentPath.Remove(item);
				counts.OutOfBounds++;
				return 1;
			}
			WatershedChunk chunk = GetChunk(item3, item4, scaleForWorkUnit);
			if (chunk != null && chunk.CompletedWorkUnit >= item5)
			{
				NotifyDependencyComplete(item3, item4, scaleForWorkUnit, item5);
				itemsInCurrentPath.Remove(item);
				counts.StaleDepNotified++;
				return 1;
			}
			(int, int) key = (item3, item4);
			if (!waitingByChunk.TryGetValue(key, out var value2))
			{
				continue;
			}
			foreach (WorkItemKey item8 in value2)
			{
				if (itemsInCurrentPath.Contains(item8))
				{
					WorkItem item6 = new WorkItem(item8.ChunkX, item8.ChunkZ, item8.TargetWorkUnit);
					ForceRemoveFromWaiting(item6);
					workRegionManager.Push(item6);
					itemsInCurrentPath.Remove(item);
					counts.CyclesBroken++;
					return 1;
				}
				if (!visited.Contains(item8))
				{
					int num = TraceDependencyChain(item8, waitingDependencies, waitingByChunk, visited, itemsInCurrentPath, ref counts);
					if (num > 0)
					{
						itemsInCurrentPath.Remove(item);
						return num;
					}
				}
			}
		}
		itemsInCurrentPath.Remove(item);
		return 0;
	}

	private void ForceRemoveFromWaiting(WorkItem item)
	{
		(int regionX, int regionZ) regionForWorkItem = WorkRegion.GetRegionForWorkItem(item);
		int item2 = regionForWorkItem.regionX;
		int item3 = regionForWorkItem.regionZ;
		WorkRegion workRegion = workRegionManager.TryGetRegion(item2, item3);
		if (workRegion == null)
		{
			return;
		}
		WorkItemKey workItemKey = new WorkItemKey(item);
		workRegion.ForceRemoveWaitingItem(workItemKey);
		foreach (WorkRegion allRegion in workRegionManager.GetAllRegions())
		{
			allRegion.RemoveWaiterFromAllDependencies(workItemKey);
		}
	}

	private bool IsChunkPermanentlyFailed(int chunkX, int chunkZ, ChunkScale scale, int workUnit)
	{
		if (_permanentlyFailedChunks.TryGetValue((chunkX, chunkZ, scale), out var value))
		{
			return value <= workUnit;
		}
		return false;
	}

	private void MarkChunkPermanentlyFailed(int chunkX, int chunkZ, ChunkScale scale, int failedWorkUnit)
	{
		(int, int, ChunkScale) key = (chunkX, chunkZ, scale);
		bool flag = _permanentlyFailedChunks.TryAdd(key, failedWorkUnit);
		if (!flag)
		{
			int value;
			while (_permanentlyFailedChunks.TryGetValue(key, out value) && failedWorkUnit < value && !_permanentlyFailedChunks.TryUpdate(key, failedWorkUnit, value))
			{
			}
		}
		if (flag)
		{
			api.Logger.Warning($"WatershedsMod: WorkCoordinator: Chunk ({chunkX},{chunkZ}) scale={scale} permanently failed at work unit {failedWorkUnit}. It and its dependents will fall back to vanilla terrain.");
		}
		if (_completionWaiters.TryGetValue(key, out var value2))
		{
			value2.Signal();
		}
		(int regionX, int regionZ) regionForChunk = WorkRegion.GetRegionForChunk(chunkX, chunkZ, scale);
		int item = regionForChunk.regionX;
		int item2 = regionForChunk.regionZ;
		WorkRegion workRegion = workRegionManager.TryGetRegion(item, item2);
		if (workRegion != null)
		{
			ScaleWorkUnitLayout scaleWorkUnitLayout = WorkUnitDefinitions.Layout(scale);
			for (int i = Math.Max(failedWorkUnit, scaleWorkUnitLayout.First); i <= scaleWorkUnitLayout.Last; i++)
			{
				workRegion.NotifyDependencyComplete(chunkX, chunkZ, i, PushDelegate);
			}
		}
		SignalWorkAvailable();
	}

	private bool TryPropagatePermanentFailure(WorkItem item, List<WorkItem> dependencies)
	{
		if (dependencies == null || dependencies.Count == 0)
		{
			return false;
		}
		foreach (WorkItem dependency in dependencies)
		{
			if (IsChunkPermanentlyFailed(dependency.ChunkX, dependency.ChunkZ, dependency.Scale, dependency.TargetWorkUnit))
			{
				MarkChunkPermanentlyFailed(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
				return true;
			}
		}
		return false;
	}

	private void HandleWorkItemFailure(WorkItem item, Exception ex)
	{
		if (WorldgenPauseCoordination.PauseRequested || IsServerSuspended())
		{
			RepushToBack(item);
			return;
		}
		WorkItemKey key = new WorkItemKey(item);
		int num = _retryCount.AddOrUpdate(key, 1, (WorkItemKey _, int count) => count + 1);
		if (num <= 3)
		{
			RepushToBack(item);
			return;
		}
		api.Logger.Error($"WatershedsMod: WorkCoordinator: Work item {item} permanently failed after {3} attempts: {ex.Message}\n{ex.StackTrace}");
		_retryCount.TryRemove(key, out var _);
		MarkChunkPermanentlyFailed(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
	}

	public bool IsWithinRetentionBand(int chunkX, int chunkZ, ChunkScale scale, int extraRadiusInMassiveChunks = 0)
	{
		int diamondReachInMassiveCells = RetentionReachMassiveCells(scale) + Math.Max(0, extraRadiusInMassiveChunks);
		if (!IsWithinReachOfLiveAnchor(ToMassiveCoordinate(chunkX, chunkZ, scale), 0, diamondReachInMassiveCells, out var sawLiveAnchor))
		{
			return !sawLiveAnchor;
		}
		return true;
	}

	private static int RetentionReachMassiveCells(ChunkScale scale)
	{
		int num = ConeReachMassiveCells(scale);
		return num + Math.Max(0, WatershedsConfigAccess.SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS) + Math.Max(0, WatershedsConfigAccess.EXTRA_KEEP_RADIUS_IN_MASSIVE_CHUNKS);
	}

	private static int ConeReachMassiveCells(ChunkScale scale)
	{
		return ToMassiveCells(ConeReachInScaleChunks(scale), scale);
	}

	private static int ConeReachInScaleChunks(ChunkScale scale)
	{
		ScaleWorkUnitLayout scaleWorkUnitLayout = WorkUnitDefinitions.Layout(scale);
		int num = Math.Max(0, scaleWorkUnitLayout.Last - scaleWorkUnitLayout.First + 1);
		return num + WorkUnitDefinitions.ValidationDependencyRadius + WorkUnitDefinitions.DrainSearchRadius + WorkUnitDefinitions.FinalPrepRadius;
	}

	private static int ToMassiveCells(int distanceInScaleChunks, ChunkScale scale)
	{
		int num = distanceInScaleChunks * scale.SmallChunksPerAxis();
		return (num + 4 - 1) / 4;
	}

	private bool TryComputeAnchorDriftDirection(out float dirX, out float dirZ)
	{
		dirX = 0f;
		dirZ = 0f;
		long ticks = DateTime.UtcNow.Ticks;
		long num = ticks - RecentAnchorTtlTicks;
		long num2 = ticks - RecentAnchorTtlTicks / 2;
		double num3 = 0.0;
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		int num7 = 0;
		int num8 = 0;
		foreach (KeyValuePair<(int, int), long> recentAnchorCell in _recentAnchorCells)
		{
			if (recentAnchorCell.Value >= num)
			{
				if (recentAnchorCell.Value >= num2)
				{
					num3 += (double)recentAnchorCell.Key.Item1;
					num4 += (double)recentAnchorCell.Key.Item2;
					num7++;
				}
				else
				{
					num5 += (double)recentAnchorCell.Key.Item1;
					num6 += (double)recentAnchorCell.Key.Item2;
					num8++;
				}
			}
		}
		if (num7 < 2 || num8 < 2)
		{
			return false;
		}
		float num9 = (float)(num3 / (double)num7 - num5 / (double)num8);
		float num10 = (float)(num4 / (double)num7 - num6 / (double)num8);
		float num11 = MathF.Sqrt(num9 * num9 + num10 * num10);
		if (num11 < 0.75f)
		{
			return false;
		}
		dirX = num9 / num11;
		dirZ = num10 / num11;
		return true;
	}

	private DriftBias ResolveDriftBias()
	{
		if (!TryComputeAnchorDriftDirection(out var dirX, out var dirZ))
		{
			return DriftBias.None;
		}
		float num = Math.Clamp(WatershedsConfigAccess.SPECULATIVE_DRIFT_FORWARD_CONE_DEGREES, 1f, 180f);
		float minAlignment = MathF.Cos(num * ((float)Math.PI / 180f));
		return new DriftBias(active: true, dirX, dirZ, minAlignment);
	}

	private static bool PassesDriftGate(int offsetX, int offsetZ, in DriftBias drift)
	{
		if (!drift.Active)
		{
			return true;
		}
		long num = (long)offsetX * (long)offsetX + (long)offsetZ * (long)offsetZ;
		if (num <= 1)
		{
			return true;
		}
		float num2 = MathF.Sqrt(num);
		float num3 = ((float)offsetX * drift.DirX + (float)offsetZ * drift.DirZ) / num2;
		return num3 >= drift.MinAlignment;
	}

	private static int ConeInnerRadiusMassiveCells()
	{
		ScaleWorkUnitLayout scaleWorkUnitLayout = WorkUnitDefinitions.Layout(ChunkScale.Small);
		int num = scaleWorkUnitLayout.Last - scaleWorkUnitLayout.First + 1;
		int num2 = Math.Max(WorkUnitDefinitions.ValidationDependencyRadius, Math.Max(WorkUnitDefinitions.DrainSearchRadius, WorkUnitDefinitions.FinalPrepRadius));
		int num3 = num + num2;
		return (num3 + 4 - 1) / 4;
	}

	public void RecordSpeculativeAnchor(int chunkX, int chunkZ, ChunkScale scale)
	{
		long ticks = DateTime.UtcNow.Ticks;
		_recentAnchorCells[ToMassiveCoordinate(chunkX, chunkZ, scale)] = ticks;
		Volatile.Write(ref _lastAnchorRecordedTicks, ticks);
	}

	private bool HasRecentAnchors()
	{
		return DateTime.UtcNow.Ticks - Volatile.Read(in _lastAnchorRecordedTicks) <= RecentAnchorTtlTicks;
	}

	private bool ShouldSpeculate()
	{
		if (_shutdownRequested || WatershedsConfigAccess.SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS <= 0 || !HasRecentAnchors())
		{
			return false;
		}
		if (pressure.SkipPrewarming)
		{
			GlobalMemoryCacheProfiler.RecordPrewarmingSkippedUnderPressure();
			return false;
		}
		return true;
	}

	private bool TryProcessSpeculativeWork()
	{
		if (!ShouldSpeculate())
		{
			return false;
		}
		if (_speculativeWorkList.IsLow)
		{
			TryProduceSpeculativeTargets();
		}
		for (int i = 0; i < 8; i++)
		{
			if (!_speculativeWorkList.TryPop(out var item))
			{
				return false;
			}
			if (TryExecuteSpeculativeTarget(item))
			{
				return true;
			}
		}
		return false;
	}

	private bool TryExecuteSpeculativeTarget(WorkItem target)
	{
		if (!IsChunkInBounds(target.ChunkX, target.ChunkZ, target.Scale))
		{
			return false;
		}
		if (GetChunk(target.ChunkX, target.ChunkZ, target.Scale) != null)
		{
			return false;
		}
		if (IsChunkPermanentlyFailed(target.ChunkX, target.ChunkZ, target.Scale, target.TargetWorkUnit))
		{
			return false;
		}
		if (!IsInSpeculativeEnvelope(target.ChunkX, target.ChunkZ, target.Scale))
		{
			return false;
		}
		WorkItemKey key = new WorkItemKey(target);
		if (!_inFlightItems.TryAdd(key, InFlightInfo.ForCurrentThread()))
		{
			return false;
		}
		try
		{
			if (GetChunk(target.ChunkX, target.ChunkZ, target.Scale) != null)
			{
				return false;
			}
			using (IEnumerator<WorkItem> enumerator = GetMissingExtendedDependencies(target).GetEnumerator())
			{
				if (enumerator.MoveNext())
				{
					WorkItem current = enumerator.Current;
					return false;
				}
			}
			WatershedChunk watershedChunk = ExecuteSlopeSampleCreation(target);
			return watershedChunk != null;
		}
		catch (Exception)
		{
			return false;
		}
		finally
		{
			_inFlightItems.TryRemove(key, out var _);
		}
	}

	private void TryProduceSpeculativeTargets()
	{
		long ticks = DateTime.UtcNow.Ticks;
		long num = (long)Math.Max(1, WatershedsConfigAccess.SPECULATIVE_PRODUCE_INTERVAL_MS) * 10000L;
		if (ticks - _lastSpeculativeProduceTicks < num)
		{
			return;
		}
		_lastSpeculativeProduceTicks = ticks;
		int sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS = WatershedsConfigAccess.SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS;
		if (sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS <= 0)
		{
			return;
		}
		HashSet<(int, int)> hashSet = _produceAnchorsScratch ?? (_produceAnchorsScratch = new HashSet<(int, int)>());
		hashSet.Clear();
		CollectMassiveAnchors(hashSet);
		if (hashSet.Count == 0)
		{
			return;
		}
		int outerRadiusLimit = ConeInnerRadiusMassiveCells() + sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS;
		DriftBias drift = ResolveDriftBias();
		HashSet<(int, int)> hashSet2 = _produceVisitedScratch ?? (_produceVisitedScratch = new HashSet<(int, int)>());
		hashSet2.Clear();
		int produced = 0;
		int scanned = 0;
		int num2 = 0;
		foreach (var (anchorCellX, anchorCellZ) in hashSet)
		{
			if (produced >= SpeculativeTargetsPerScan || scanned >= 1024 || num2 >= 6)
			{
				break;
			}
			num2++;
			ScanAnchorRingsNearestFirst(anchorCellX, anchorCellZ, outerRadiusLimit, in drift, hashSet2, ref produced, ref scanned);
		}
		_ = 0;
	}

	private void ScanAnchorRingsNearestFirst(int anchorCellX, int anchorCellZ, int outerRadiusLimit, in DriftBias drift, HashSet<(int cellX, int cellZ)> visited, ref int produced, ref int scanned)
	{
		for (int i = 2; i <= outerRadiusLimit; i++)
		{
			if (produced >= SpeculativeTargetsPerScan)
			{
				break;
			}
			if (scanned >= 1024)
			{
				break;
			}
			if (!ScanRing(anchorCellX, anchorCellZ, i, in drift, visited, ref produced, ref scanned))
			{
				break;
			}
		}
	}

	private bool ScanRing(int anchorCellX, int anchorCellZ, int ringDistance, in DriftBias drift, HashSet<(int cellX, int cellZ)> visited, ref int produced, ref int scanned)
	{
		for (int i = -ringDistance; i <= ringDistance; i++)
		{
			if (!TryDriftGatedCell(anchorCellX, anchorCellZ, i, -ringDistance, in drift, visited, ref produced, ref scanned))
			{
				return false;
			}
			if (!TryDriftGatedCell(anchorCellX, anchorCellZ, i, ringDistance, in drift, visited, ref produced, ref scanned))
			{
				return false;
			}
		}
		for (int j = -ringDistance + 1; j <= ringDistance - 1; j++)
		{
			if (!TryDriftGatedCell(anchorCellX, anchorCellZ, -ringDistance, j, in drift, visited, ref produced, ref scanned))
			{
				return false;
			}
			if (!TryDriftGatedCell(anchorCellX, anchorCellZ, ringDistance, j, in drift, visited, ref produced, ref scanned))
			{
				return false;
			}
		}
		return true;
	}

	private bool TryDriftGatedCell(int anchorCellX, int anchorCellZ, int offsetX, int offsetZ, in DriftBias drift, HashSet<(int cellX, int cellZ)> visited, ref int produced, ref int scanned)
	{
		if (produced >= SpeculativeTargetsPerScan || scanned >= 1024)
		{
			return false;
		}
		if (!PassesDriftGate(offsetX, offsetZ, in drift))
		{
			return true;
		}
		return TrySpeculativeCell(anchorCellX + offsetX, anchorCellZ + offsetZ, visited, ref produced, ref scanned);
	}

	private bool TrySpeculativeCell(int cellX, int cellZ, HashSet<(int cellX, int cellZ)> visited, ref int produced, ref int scanned)
	{
		if (produced >= SpeculativeTargetsPerScan || scanned >= 1024)
		{
			return false;
		}
		if (!visited.Add((cellX, cellZ)))
		{
			return true;
		}
		if (_fullyCreatedCells.ContainsKey((cellX, cellZ)))
		{
			return true;
		}
		scanned++;
		produced += TryEnqueueMassiveCellTargets(cellX, cellZ, SpeculativeTargetsPerScan - produced, out var fullyCreated);
		if (fullyCreated)
		{
			RecordFullyCreatedCell(cellX, cellZ);
		}
		return true;
	}

	private void RecordFullyCreatedCell(int cellX, int cellZ)
	{
		if (_fullyCreatedCells.TryAdd((cellX, cellZ), 0) && Interlocked.Increment(ref _fullyCreatedApproxCount) >= 131072)
		{
			_fullyCreatedCells.Clear();
			Interlocked.Exchange(ref _fullyCreatedApproxCount, 0);
		}
	}

	private void CollectMassiveAnchors(HashSet<(int cellX, int cellZ)> anchors)
	{
		long num = DateTime.UtcNow.Ticks - RecentAnchorTtlTicks;
		foreach (KeyValuePair<(int, int), long> recentAnchorCell in _recentAnchorCells)
		{
			if (recentAnchorCell.Value >= num)
			{
				anchors.Add(recentAnchorCell.Key);
			}
			else
			{
				_recentAnchorCells.TryRemove(recentAnchorCell.Key, out var _);
			}
		}
	}

	private static (int cellX, int cellZ) ToMassiveCoordinate(int chunkX, int chunkZ, ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Massive => (cellX: chunkX, cellZ: chunkZ), 
			ChunkScale.Large => (cellX: chunkX / 2, cellZ: chunkZ / 2), 
			ChunkScale.Small => (cellX: chunkX / 4, cellZ: chunkZ / 4), 
			_ => (cellX: chunkX, cellZ: chunkZ), 
		};
	}

	private bool IsInSpeculativeEnvelope(int chunkX, int chunkZ, ChunkScale scale)
	{
		int sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS = WatershedsConfigAccess.SPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS;
		if (sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS <= 0)
		{
			return false;
		}
		bool sawLiveAnchor;
		return IsWithinReachOfLiveAnchor(ToMassiveCoordinate(chunkX, chunkZ, scale), ConeInnerRadiusMassiveCells() + sPECULATIVE_PREWARM_RADIUS_IN_MASSIVE_CHUNKS, 0, out sawLiveAnchor);
	}

	private bool IsWithinReachOfLiveAnchor((int cellX, int cellZ) cell, int squareReachInMassiveCells, int diamondReachInMassiveCells, out bool sawLiveAnchor)
	{
		long num = DateTime.UtcNow.Ticks - RecentAnchorTtlTicks;
		sawLiveAnchor = false;
		foreach (KeyValuePair<(int, int), long> recentAnchorCell in _recentAnchorCells)
		{
			if (recentAnchorCell.Value >= num)
			{
				sawLiveAnchor = true;
				int num2 = Math.Abs(cell.cellX - recentAnchorCell.Key.Item1);
				int num3 = Math.Abs(cell.cellZ - recentAnchorCell.Key.Item2);
				int num4 = Math.Max(0, num2 - squareReachInMassiveCells);
				int num5 = Math.Max(0, num3 - squareReachInMassiveCells);
				if (num4 + num5 <= diamondReachInMassiveCells)
				{
					return true;
				}
			}
		}
		return false;
	}

	private int TryEnqueueMassiveCellTargets(int cellX, int cellZ, int budget, out bool fullyCreated)
	{
		fullyCreated = false;
		if (budget <= 0)
		{
			return 0;
		}
		int enqueued = 0;
		bool allCreated = true;
		if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			if (TryEnqueueSlopeSampleTarget(cellX, cellZ, ChunkScale.Massive, out var created))
			{
				enqueued++;
				if (enqueued >= budget)
				{
					return enqueued;
				}
			}
			allCreated &= created;
		}
		if (!TryEnqueueChildScaleTargets(cellX, cellZ, ChunkScale.Large, 2, budget, ref enqueued, ref allCreated))
		{
			return enqueued;
		}
		if (!TryEnqueueChildScaleTargets(cellX, cellZ, ChunkScale.Small, 4, budget, ref enqueued, ref allCreated))
		{
			return enqueued;
		}
		fullyCreated = allCreated;
		return enqueued;
	}

	private bool TryEnqueueChildScaleTargets(int cellX, int cellZ, ChunkScale scale, int childrenPerAxis, int budget, ref int enqueued, ref bool allCreated)
	{
		int num = cellX * childrenPerAxis;
		int num2 = cellZ * childrenPerAxis;
		for (int i = 0; i < childrenPerAxis; i++)
		{
			for (int j = 0; j < childrenPerAxis; j++)
			{
				if (TryEnqueueSlopeSampleTarget(num + j, num2 + i, scale, out var created))
				{
					enqueued++;
					if (enqueued >= budget)
					{
						return false;
					}
				}
				allCreated &= created;
			}
		}
		return true;
	}

	private bool TryEnqueueSlopeSampleTarget(int chunkX, int chunkZ, ChunkScale scale, out bool created)
	{
		created = false;
		if (!IsChunkInBounds(chunkX, chunkZ, scale))
		{
			return false;
		}
		if (GetChunk(chunkX, chunkZ, scale) != null)
		{
			created = true;
			return false;
		}
		WorkItem item = new WorkItem(chunkX, chunkZ, WorkUnitDefinitions.SlopeSampleWorkUnit(scale));
		if (_inFlightItems.ContainsKey(new WorkItemKey(item)))
		{
			return false;
		}
		var (regionX, regionZ) = WorkRegion.GetRegionForChunk(chunkX, chunkZ, scale);
		if (workRegionManager.IsRegionDemandActive(regionX, regionZ))
		{
			return false;
		}
		if (!AreExtendedDependenciesCacheComplete(item))
		{
			return false;
		}
		return _speculativeWorkList.TryAdd(item);
	}

	private bool AreExtendedDependenciesCacheComplete(WorkItem item)
	{
		IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
		foreach (ExtendedDependency extendedDependency in executor.GetExtendedDependencies(item.ChunkX, item.ChunkZ, item.TargetWorkUnit))
		{
			if (IsChunkInBounds(extendedDependency.ChunkX, extendedDependency.ChunkZ, extendedDependency.Scale))
			{
				int num = GateLoweredRequiredWorkUnit(extendedDependency);
				if (!_chunkCompletionCache.TryGetValue((extendedDependency.ChunkX, extendedDependency.ChunkZ, extendedDependency.Scale), out var value) || value.CompletedWorkUnit < num)
				{
					return false;
				}
			}
		}
		return true;
	}

	private void EnsureWorkersStarted()
	{
		int targetWorkerCount = TargetWorkerCount;
		int num = Volatile.Read(in _activeWorkerCount);
		if (_workersStarted && num >= targetWorkerCount)
		{
			return;
		}
		lock (_startupLock)
		{
			if (!_workersStarted)
			{
				workRegionManager.SetWorkAddedCallback(SignalWorkAvailable);
				WorkRegion.DiagnosticLog = api.Logger.Warning;
				StartWorkers();
				_workersStarted = true;
			}
			else
			{
				StartAdditionalWorkersIfNeeded();
			}
		}
	}

	private void StartAdditionalWorkersIfNeeded()
	{
		int num = Volatile.Read(in _activeWorkerCount);
		int num2 = TargetWorkerCount - num;
		for (int i = 0; i < num2; i++)
		{
			StartWorkerThread();
		}
	}

	private void StartWorkers()
	{
		int targetWorkerCount = TargetWorkerCount;
		for (int i = 0; i < targetWorkerCount; i++)
		{
			StartWorkerThread();
		}
	}

	private void StartWorkerThread()
	{
		int workerId = GetNextWorkerId();
		Thread thread = new Thread(() =>
		{
			WorkerLoop(workerId);
		})
		{
			Name = $"WatershedWorker-{workerId}",
			IsBackground = true,
			Priority = ThreadPriority.BelowNormal
		};
		_workerThreads.Add(thread);
		thread.Start();
	}

	private int GetNextWorkerId()
	{
		int i;
		for (i = 1; !_usedWorkerIds.TryAdd(i, 0); i++)
		{
		}
		return i;
	}

	private void ReturnWorkerId(int workerId)
	{
		_usedWorkerIds.TryRemove(workerId, out var _);
	}

	private void TryEnsureWorkerCapacity()
	{
		long ticks = DateTime.UtcNow.Ticks;
		if (ticks - _lastCapacityCheckTicks >= 5000000)
		{
			_lastCapacityCheckTicks = ticks;
			EnsureWorkersStarted();
		}
	}

	private void WorkerLoop(int workerId)
	{
		Interlocked.Increment(ref _activeWorkerCount);
		try
		{
			int num = 0;
			int num2 = 0;
			Stopwatch sustainedIdleTimer = null;
			while (!_shutdownRequested)
			{
				if (IsServerSuspended() || WorldgenPauseCoordination.PauseRequested)
				{
					Thread.Sleep(50);
					continue;
				}
				bool flag = false;
				if (TryStartTakingNewWork())
				{
					try
					{
						flag = TryProcessRegionBatch();
					}
					catch (Exception ex)
					{
						api.Logger.Error("[Watersheds] Worker error (continuing): " + ex.Message + "\n" + ex.StackTrace);
						Thread.Sleep(10);
					}
					finally
					{
						FinishTakingNewWork();
					}
				}
				else if (workRegionManager.HasAnyWork())
				{
					GlobalMemoryCacheProfiler.RecordWorkStartHeldBack();
					WaitBeforeTakingNewWork();
					continue;
				}
				if (flag)
				{
					num = 0;
					num2 = 0;
					sustainedIdleTimer = null;
					TrySignalCompletions();
					continue;
				}
				if (TryProcessSpeculativeWork())
				{
					num = 0;
					num2 = 0;
					sustainedIdleTimer = null;
					continue;
				}
				num++;
				Stopwatch started = ThreadStaticStopwatches.GetStarted(0);
				if (num < 100)
				{
					Thread.SpinWait(10);
				}
				else if (num2 < 10)
				{
					num2++;
					Thread.Sleep(1);
				}
				else
				{
					if (!WaitForWorkOrDecideToExit(ref sustainedIdleTimer))
					{
						started.Stop();
						break;
					}
					num = 0;
					num2 = 0;
				}
				started.Stop();
			}
		}
		finally
		{
			Interlocked.Decrement(ref _activeWorkerCount);
			ReturnWorkerId(workerId);
		}
	}

	private bool WaitForWorkOrDecideToExit(ref Stopwatch sustainedIdleTimer)
	{
		bool flag = workRegionManager.HasAnyWork();
		bool flag2 = !_inFlightItems.IsEmpty;
		bool flag3 = HasWaitingItems();
		if (flag | flag2 | flag3)
		{
			sustainedIdleTimer = null;
			if (!flag)
			{
			}
			if (flag3 && !flag && !flag2)
			{
				CheckForHangCondition();
			}
			return TryWaitForWorkSignal(100);
		}
		if (sustainedIdleTimer == null)
		{
			sustainedIdleTimer = Stopwatch.StartNew();
		}
		if (sustainedIdleTimer.ElapsedMilliseconds >= 5000)
		{
			return false;
		}
		return TryWaitForWorkSignal(250);
	}

	private bool TryWaitForWorkSignal(int timeoutMilliseconds)
	{
		try
		{
			_workAvailableSignal.WaitOne(timeoutMilliseconds);
			return true;
		}
		catch (ObjectDisposedException)
		{
			return false;
		}
	}

	private void SignalWorkAvailable()
	{
		if (_shutdownRequested)
		{
			return;
		}
		try
		{
			_workAvailableSignal.Set();
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private bool IsServerSuspended()
	{
		EnumServerRunPhase currentRunPhase = api.Server.CurrentRunPhase;
		if (currentRunPhase != EnumServerRunPhase.RunGame)
		{
			return currentRunPhase != EnumServerRunPhase.WorldReady;
		}
		return false;
	}

	public bool TryProcessRegionBatch()
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(0);
		WorkRegion region = FindRegionWithWorkOutsideOverheadTiming();
		if (region == null)
		{
			started.Stop();
			return false;
		}
		int num = 0;
		try
		{
			while (num < 50)
			{
				if (!region.TryPop(out var item))
				{
					region.ReleaseThreadSlot();
					region = FindRegionWithWorkOutsideOverheadTiming();
					if (region == null)
					{
						break;
					}
					continue;
				}
				WorkItemKey key = new WorkItemKey(item);
				if (!_inFlightItems.TryAdd(key, InFlightInfo.ForCurrentThread()))
				{
					RepushToBack(item);
					continue;
				}
				InFlightInfo value;
				if (IsItemWaitingForDependencies(item))
				{
					_inFlightItems.TryRemove(key, out value);
					continue;
				}
				Exception ex = null;
				try
				{
					var (flag, tuple2) = ProcessWorkItem(item, region);
					if (flag)
					{
						num++;
					}
					if (tuple2.HasValue)
					{
						SwitchToDependencyRegionIfAvailable(ref region, tuple2.Value);
					}
				}
				catch (Exception ex2)
				{
					ex = ex2;
				}
				finally
				{
					_inFlightItems.TryRemove(key, out value);
					if (ex != null)
					{
						HandleWorkItemFailure(item, ex);
					}
				}
			}
		}
		finally
		{
			region?.ReleaseThreadSlot();
		}
		started.Stop();
		return num > 0;
	}

	private WorkRegion FindRegionWithWorkOutsideOverheadTiming()
	{
		return FindRegionWithWork();
	}

	private WorkRegion FindRegionWithWork()
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(1);
		WorkRegion result = workRegionManager.FindActiveRegionWithWorkDistributed();
		started.Stop();
		return result;
	}

	private void SwitchToDependencyRegionIfAvailable(ref WorkRegion region, (int x, int z) targetRegionCoordinate)
	{
		WorkRegion orCreateRegion = workRegionManager.GetOrCreateRegion(targetRegionCoordinate.x, targetRegionCoordinate.z);
		if (orCreateRegion.TryClaimThreadSlot())
		{
			region.ReleaseThreadSlot();
			region = orCreateRegion;
		}
	}

	private (bool processed, (int x, int z)? switchToRegionCoordinate) ProcessWorkItem(WorkItem item, WorkRegion sourceRegion)
	{
		if (IsChunkPermanentlyFailed(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit))
		{
			return (processed: true, switchToRegionCoordinate: null);
		}
		if (!WorkUnitDefinitions.IsSlopeSampleWorkUnit(item.TargetWorkUnit))
		{
			return ProcessNormalWorkItem(item, sourceRegion);
		}
		return ProcessChunkCreatingWorkItem(item, sourceRegion);
	}

	private (int x, int z)? PushUncoveredDependenciesCounted(List<WorkItem> dependencies, WorkRegion sourceRegion)
	{
		(bool pushedAny, (int x, int z)? targetRegionCoordinate) tuple = TryPushUncoveredDependencies(dependencies, sourceRegion);
		var (flag, _) = tuple;
		return tuple.targetRegionCoordinate;
	}

	private (bool processed, (int x, int z)? switchToRegionCoordinate) ProcessNormalWorkItem(WorkItem item, WorkRegion sourceRegion)
	{
		WatershedChunk chunk = GetChunk(item.ChunkX, item.ChunkZ, item.Scale);
		if (chunk == null)
		{
			int num = 1;
			List<WorkItem> list = new List<WorkItem>(num);
			CollectionsMarshal.SetCount(list, num);
			CollectionsMarshal.AsSpan(list)[0] = new WorkItem(item.ChunkX, item.ChunkZ, WorkUnitDefinitions.SlopeSampleWorkUnit(item.Scale));
			List<WorkItem> dependencies = list;
			if (TryPropagatePermanentFailure(item, dependencies))
			{
				return (processed: true, switchToRegionCoordinate: null);
			}
			(int, int)? item2 = TryPushUncoveredDependencies(dependencies, sourceRegion).targetRegionCoordinate;
			RegisterWithDependencies(item, dependencies, sourceRegion);
			return (processed: true, switchToRegionCoordinate: item2);
		}
		if (chunk.CompletedWorkUnit >= item.TargetWorkUnit)
		{
			NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
			return (processed: true, switchToRegionCoordinate: null);
		}
		List<WorkItem> quickDependencyCheck = GetQuickDependencyCheck(item, chunk);
		if (quickDependencyCheck != null && quickDependencyCheck.Count > 0)
		{
			if (TryPropagatePermanentFailure(item, quickDependencyCheck))
			{
				return (processed: true, switchToRegionCoordinate: null);
			}
			(int, int)? item3 = PushUncoveredDependenciesCounted(quickDependencyCheck, sourceRegion);
			RegisterWithDependencies(item, quickDependencyCheck, sourceRegion);
			return (processed: true, switchToRegionCoordinate: item3);
		}
		if (!chunk.TryClaimWorkUnit(item.TargetWorkUnit))
		{
			if (chunk.InProgressWorkUnit == item.TargetWorkUnit)
			{
				return (processed: true, switchToRegionCoordinate: null);
			}
			RepushToBack(item);
			return (processed: true, switchToRegionCoordinate: null);
		}
		try
		{
			if (chunk.CompletedWorkUnit >= item.TargetWorkUnit)
			{
				chunk.ReleaseWorkUnit(item.TargetWorkUnit);
				NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
				return (processed: true, switchToRegionCoordinate: null);
			}
			Stopwatch started = ThreadStaticStopwatches.GetStarted(2);
			PrepareWorkItem(item, out chunk, out var processThisLater, out var pushedDependencies);
			started.Stop();
			if (processThisLater)
			{
				if (pushedDependencies != null && pushedDependencies.Count > 0)
				{
					if (TryPropagatePermanentFailure(item, pushedDependencies))
					{
						chunk.ReleaseWorkUnit(item.TargetWorkUnit);
						return (processed: true, switchToRegionCoordinate: null);
					}
					(int, int)? item4 = PushUncoveredDependenciesCounted(pushedDependencies, sourceRegion);
					chunk.ReleaseWorkUnit(item.TargetWorkUnit);
					RegisterWithDependencies(item, pushedDependencies, sourceRegion);
					return (processed: true, switchToRegionCoordinate: item4);
				}
				chunk.ReleaseWorkUnit(item.TargetWorkUnit);
				return (processed: true, switchToRegionCoordinate: null);
			}
			int pinnedChunks = PinWorkUnitChunks(item);
			try
			{
				return ExecuteClaimedWorkUnit(item, chunk);
			}
			finally
			{
				UnpinWorkUnitChunks(item, pinnedChunks);
			}
		}
		catch
		{
			chunk.ReleaseWorkUnit(item.TargetWorkUnit);
			throw;
		}
	}

	private int PinWorkUnitChunks(WorkItem item)
	{
		if (chunkStorage == null)
		{
			return 0;
		}
		int num = (chunkStorage.TryPinChunk((X: item.ChunkX, Z: item.ChunkZ), item.Scale) ? 1 : 0);
		if (!TryGetNeighbourPinScale(item, out var neighbourScale))
		{
			return num;
		}
		for (int i = 0; i < CardinalOffsets.Length; i++)
		{
			var (dx, dz) = CardinalOffsets[i];
			var (num2, num3) = NeighbourCoordinateAtScale(item, dx, dz, neighbourScale);
			if (IsChunkInBounds(num2, num3, neighbourScale) && chunkStorage.TryPinChunk((X: num2, Z: num3), neighbourScale))
			{
				num |= 1 << i + 1;
			}
		}
		return num;
	}

	private void UnpinWorkUnitChunks(WorkItem item, int pinnedChunks)
	{
		if (chunkStorage == null || pinnedChunks == 0)
		{
			return;
		}
		if ((pinnedChunks & 1) != 0)
		{
			chunkStorage.UnpinChunk((X: item.ChunkX, Z: item.ChunkZ), item.Scale);
		}
		if (!TryGetNeighbourPinScale(item, out var neighbourScale))
		{
			return;
		}
		for (int i = 0; i < CardinalOffsets.Length; i++)
		{
			if ((pinnedChunks & (1 << i + 1)) != 0)
			{
				var (dx, dz) = CardinalOffsets[i];
				var (item2, item3) = NeighbourCoordinateAtScale(item, dx, dz, neighbourScale);
				chunkStorage.UnpinChunk((X: item2, Z: item3), neighbourScale);
			}
		}
	}

	private bool TryGetNeighbourPinScale(WorkItem item, out ChunkScale neighbourScale)
	{
		int requiredNeighborWorkUnit = executorFactory.GetExecutor(item.TargetWorkUnit).GetRequiredNeighborWorkUnit(item.TargetWorkUnit);
		if (requiredNeighborWorkUnit < 0)
		{
			neighbourScale = item.Scale;
			return false;
		}
		neighbourScale = WorkUnitDefinitions.GetScaleForWorkUnit(requiredNeighborWorkUnit);
		return true;
	}

	private (bool processed, (int x, int z)? switchToRegionCoordinate) ExecuteClaimedWorkUnit(WorkItem item, WatershedChunk chunk)
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(3);
		DateTime utcNow = DateTime.UtcNow;
		try
		{
			IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
			executor.Execute(chunk, item.TargetWorkUnit, this);
			started.Stop();
			int num = chunk.CompletedWorkUnit;
			if (num < item.TargetWorkUnit)
			{
				chunk.PublishCompletion(item.TargetWorkUnit, chunkStorage);
				num = item.TargetWorkUnit;
			}
			for (int i = item.TargetWorkUnit; i <= num; i++)
			{
				NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, i);
			}
			chunk.ReleaseWorkUnit(item.TargetWorkUnit);
			_retryCount.TryRemove(new WorkItemKey(item), out var _);
			for (int j = item.TargetWorkUnit; j <= num; j++)
			{
				TrySignalCompletion(item.ChunkX, item.ChunkZ, item.Scale, j);
			}
			return (processed: true, switchToRegionCoordinate: null);
		}
		catch (Exception ex)
		{
			started.Stop();
			chunk.ReleaseWorkUnit(item.TargetWorkUnit);
			HandleWorkItemFailure(item, ex);
			return (processed: true, switchToRegionCoordinate: null);
		}
	}

	private (bool processed, (int x, int z)? switchToRegionCoordinate) ProcessChunkCreatingWorkItem(WorkItem item, WorkRegion sourceRegion)
	{
		Stopwatch started = ThreadStaticStopwatches.GetStarted(2);
		PrepareWorkItem(item, out var chunk, out var processThisLater, out var pushedDependencies);
		started.Stop();
		if (processThisLater)
		{
			if (chunk != null && chunk.CompletedWorkUnit >= item.TargetWorkUnit)
			{
				NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
				return (processed: true, switchToRegionCoordinate: null);
			}
			if (pushedDependencies != null && pushedDependencies.Count > 0)
			{
				if (TryPropagatePermanentFailure(item, pushedDependencies))
				{
					return (processed: true, switchToRegionCoordinate: null);
				}
				(int, int)? item2 = PushUncoveredDependenciesCounted(pushedDependencies, sourceRegion);
				RegisterWithDependencies(item, pushedDependencies, sourceRegion);
				return (processed: true, switchToRegionCoordinate: item2);
			}
			return (processed: true, switchToRegionCoordinate: null);
		}
		if (chunk == null || chunk.CompletedWorkUnit < item.TargetWorkUnit)
		{
			ExecuteSlopeSampleCreation(item);
		}
		else
		{
			NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
		}
		return (processed: true, switchToRegionCoordinate: null);
	}

	private void PrepareWorkItem(WorkItem item, out WatershedChunk chunk, out bool processThisLater, out List<WorkItem> pushedDependencies)
	{
		List<WorkItem> list = new List<WorkItem>();
		processThisLater = false;
		pushedDependencies = null;
		Stopwatch started = ThreadStaticStopwatches.GetStarted(4);
		chunk = GetChunk(item.ChunkX, item.ChunkZ, item.Scale);
		started.Stop();
		if (chunk == null)
		{
			if (WorkUnitDefinitions.IsSlopeSampleWorkUnit(item.TargetWorkUnit))
			{
				Stopwatch started2 = ThreadStaticStopwatches.GetStarted(5);
				chunk = TryCreateSlopeSampledWatershedChunk(item, out var extendedDependencies);
				started2.Stop();
				if (chunk == null)
				{
					processThisLater = true;
					if (extendedDependencies != null && extendedDependencies.Count > 0)
					{
						pushedDependencies = extendedDependencies;
					}
				}
			}
			else
			{
				int num = 1;
				List<WorkItem> list2 = new List<WorkItem>(num);
				CollectionsMarshal.SetCount(list2, num);
				CollectionsMarshal.AsSpan(list2)[0] = new WorkItem(item.ChunkX, item.ChunkZ, WorkUnitDefinitions.SlopeSampleWorkUnit(item.Scale));
				pushedDependencies = list2;
				processThisLater = true;
			}
			return;
		}
		Stopwatch started3 = ThreadStaticStopwatches.GetStarted(5);
		int effectiveNextWorkUnit = GetEffectiveNextWorkUnit(chunk, item.Scale);
		if (effectiveNextWorkUnit < item.TargetWorkUnit)
		{
			foreach (WorkItem item2 in BuildWorkUnitDependencies(item, effectiveNextWorkUnit))
			{
				list.Add(item2);
			}
			started3.Stop();
		}
		else if (effectiveNextWorkUnit == item.TargetWorkUnit)
		{
			started3.Stop();
			Stopwatch started4 = ThreadStaticStopwatches.GetStarted(6);
			foreach (WorkItem missingNeighborDependency in GetMissingNeighborDependencies(item))
			{
				list.Add(missingNeighborDependency);
			}
			started4.Stop();
			Stopwatch started5 = ThreadStaticStopwatches.GetStarted(7);
			foreach (WorkItem missingExtendedDependency in GetMissingExtendedDependencies(item))
			{
				list.Add(missingExtendedDependency);
			}
			started5.Stop();
		}
		else
		{
			started3.Stop();
		}
		if (chunk.CompletedWorkUnit >= item.TargetWorkUnit)
		{
			processThisLater = true;
		}
		else if (list.Count > 0)
		{
			pushedDependencies = list;
			processThisLater = true;
		}
	}

	private WatershedChunk TryCreateSlopeSampledWatershedChunk(WorkItem item, out List<WorkItem> extendedDependencies)
	{
		extendedDependencies = null;
		List<WorkItem> list = GetMissingExtendedDependencies(item).ToList();
		if (list.Count > 0)
		{
			extendedDependencies = list;
			return null;
		}
		return ExecuteSlopeSampleCreation(item);
	}

	private WatershedChunk ExecuteSlopeSampleCreation(WorkItem item)
	{
		IWorkUnitExecutor executor = executorFactory.GetExecutor(item.TargetWorkUnit);
		Stopwatch started = ThreadStaticStopwatches.GetStarted(3);
		DateTime utcNow = DateTime.UtcNow;
		try
		{
			executor.Execute(null, item.TargetWorkUnit, this, item.ChunkX, item.ChunkZ, item.Scale);
			WatershedChunk chunk = GetChunk(item.ChunkX, item.ChunkZ, item.Scale);
			started.Stop();
			NotifyDependencyComplete(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
			TrySignalCompletion(item.ChunkX, item.ChunkZ, item.Scale, item.TargetWorkUnit);
			return chunk;
		}
		catch
		{
			started.Stop();
			WatershedChunk chunk2 = GetChunk(item.ChunkX, item.ChunkZ, item.Scale);
			throw;
		}
	}

	private WatershedChunk GetChunk(int chunkX, int chunkZ, ChunkScale scale)
	{
		return scale switch
		{
			ChunkScale.Small => (WatershedChunk)TryGetSmallChunk(chunkX, chunkZ), 
			ChunkScale.Large => TryGetLargeChunk(chunkX, chunkZ), 
			ChunkScale.Massive => TryGetMassiveChunk(chunkX, chunkZ), 
			_ => throw new ArgumentOutOfRangeException("scale", scale, "Unmapped scale"), 
		};
	}
}
