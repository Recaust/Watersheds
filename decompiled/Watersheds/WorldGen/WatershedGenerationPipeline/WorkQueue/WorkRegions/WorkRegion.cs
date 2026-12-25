using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkRegions;

public class WorkRegion
{
	public const int REGION_SIZE = 24;

	public readonly int RegionX;

	public readonly int RegionZ;

	private readonly LinkedList<WorkItem>[] _workLists;

	private readonly Dictionary<WorkItem, LinkedListNode<WorkItem>>[] _nodeTrackers;

	private readonly object[] _listLocks;

	private int _approximateCount;

	private int _activeThreadCount;

	public const int MaxThreadsPerRegion = 3;

	private int _earliestWorkUnit = int.MaxValue;

	private const int EARLIEST_UNKNOWN = int.MaxValue;

	private readonly ConcurrentDictionary<WorkItemKey, WaitingItemInfo> _waitingItems = new ConcurrentDictionary<WorkItemKey, WaitingItemInfo>();

	private readonly ConcurrentDictionary<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> _dependencyWaiters = new ConcurrentDictionary<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>>();

	private int _emergencySlotAllowance;

	private static readonly Func<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> CreateWaiterDictionary = ((int, int, int) _) => new ConcurrentDictionary<WorkItemKey, WorkRegion>(1, 4);

	public int ActiveThreadCount => Volatile.Read(in _activeThreadCount);

	public int ApproximateCount => Volatile.Read(in _approximateCount);

	public int EarliestWorkUnit
	{
		get
		{
			int num = Volatile.Read(in _earliestWorkUnit);
			if (num != int.MaxValue)
			{
				return num;
			}
			int orFindEarliestWorkUnit = GetOrFindEarliestWorkUnit();
			if (orFindEarliestWorkUnit >= 0)
			{
				return orFindEarliestWorkUnit;
			}
			return int.MaxValue;
		}
	}

	public int EmergencySlotAllowance => Volatile.Read(in _emergencySlotAllowance);

	public int WaitingItemCount => _waitingItems.Count;

	public int DependencyWaiterCount
	{
		get
		{
			int num = 0;
			foreach (KeyValuePair<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> dependencyWaiter in _dependencyWaiters)
			{
				if (!dependencyWaiter.Value.IsEmpty)
				{
					num++;
				}
			}
			return num;
		}
	}

	public static Action<string> DiagnosticLog { get; set; }

	public WorkRegion(int regionX, int regionZ)
	{
		RegionX = regionX;
		RegionZ = regionZ;
		int tOTAL_WORK_UNITS_COUNT = WorkUnitDefinitions.TOTAL_WORK_UNITS_COUNT;
		_workLists = new LinkedList<WorkItem>[tOTAL_WORK_UNITS_COUNT];
		_nodeTrackers = new Dictionary<WorkItem, LinkedListNode<WorkItem>>[tOTAL_WORK_UNITS_COUNT];
		_listLocks = new object[tOTAL_WORK_UNITS_COUNT];
		for (int i = 0; i < tOTAL_WORK_UNITS_COUNT; i++)
		{
			_workLists[i] = new LinkedList<WorkItem>();
			_nodeTrackers[i] = new Dictionary<WorkItem, LinkedListNode<WorkItem>>();
			_listLocks[i] = new object();
		}
	}

	public override string ToString()
	{
		return $"WorkRegion[{RegionX},{RegionZ}] (Count={ApproximateCount}, Earliest={EarliestWorkUnit})";
	}

	public bool TryClaimThreadSlot()
	{
		int num = Volatile.Read(in _activeThreadCount);
		while (num < 3)
		{
			int num2 = Interlocked.CompareExchange(ref _activeThreadCount, num + 1, num);
			if (num2 == num)
			{
				return true;
			}
			num = num2;
		}
		if (TryConsumeEmergencySlotAllowance())
		{
			Interlocked.Increment(ref _activeThreadCount);
			return true;
		}
		return false;
	}

	public void ReleaseThreadSlot()
	{
		int num = Interlocked.Decrement(ref _activeThreadCount);
		if (num < 0)
		{
			Interlocked.CompareExchange(ref _activeThreadCount, 0, num);
		}
		if (num <= 0)
		{
			Interlocked.Exchange(ref _emergencySlotAllowance, 0);
		}
	}

	public void GrantEmergencySlot()
	{
		Interlocked.Increment(ref _emergencySlotAllowance);
	}

	private bool TryConsumeEmergencySlotAllowance()
	{
		int num = Volatile.Read(in _emergencySlotAllowance);
		while (num > 0)
		{
			int num2 = Interlocked.CompareExchange(ref _emergencySlotAllowance, num - 1, num);
			if (num2 == num)
			{
				return true;
			}
			num = num2;
		}
		return false;
	}

	[Conditional("DEBUG")]
	private static void TrackSlotHolder(WorkRegion region)
	{
	}

	[Conditional("DEBUG")]
	private static void UntrackSlotHolder(WorkRegion region)
	{
	}

	public static (int regionX, int regionZ) GetRegionForSmallChunk(int smallChunkX, int smallChunkZ)
	{
		int item = smallChunkX / 24;
		int item2 = smallChunkZ / 24;
		return (regionX: item, regionZ: item2);
	}

	public static (int regionX, int regionZ) GetRegionForLargeChunk(int largeChunkX, int largeChunkZ)
	{
		return GetRegionForChunk(largeChunkX, largeChunkZ, ChunkScale.Large);
	}

	public static (int regionX, int regionZ) GetRegionForChunk(int chunkX, int chunkZ, ChunkScale scale)
	{
		int num = scale.SmallChunksPerAxis();
		return GetRegionForSmallChunk(chunkX * num, chunkZ * num);
	}

	public static (int regionX, int regionZ) GetRegionForWorkItem(WorkItem item)
	{
		return GetRegionForChunk(item.ChunkX, item.ChunkZ, item.Scale);
	}

	public bool IsWaitingForDependencies(WorkItemKey key)
	{
		return _waitingItems.ContainsKey(key);
	}

	public WaitingItemInfo RegisterWaitingItem(WorkItem item, int dependencyCount)
	{
		WorkItemKey key = new WorkItemKey(item);
		WaitingItemInfo waitingItemInfo = new WaitingItemInfo(item, dependencyCount);
		if (_waitingItems.TryAdd(key, waitingItemInfo))
		{
			return waitingItemInfo;
		}
		return null;
	}

	public void RegisterDependencyWaiter(int dependencyChunkX, int dependencyChunkZ, int dependencyWorkUnit, WorkItemKey waiterKey, WorkRegion waiterRegion)
	{
		(int, int, int) key = (dependencyChunkX, dependencyChunkZ, dependencyWorkUnit);
		while (true)
		{
			ConcurrentDictionary<WorkItemKey, WorkRegion> orAdd = _dependencyWaiters.GetOrAdd(key, CreateWaiterDictionary);
			lock (orAdd)
			{
				if (_dependencyWaiters.TryGetValue(key, out var value) && value == orAdd)
				{
					orAdd.TryAdd(waiterKey, waiterRegion);
					break;
				}
			}
		}
	}

	public void NotifyDependencyComplete(int chunkX, int chunkZ, int completedWorkUnit, Action<WorkItem> pushAction)
	{
		(int, int, int) tuple = (chunkX, chunkZ, completedWorkUnit);
		if (!_dependencyWaiters.TryGetValue(tuple, out var value))
		{
			return;
		}
		foreach (KeyValuePair<WorkItemKey, WorkRegion> item in value)
		{
			WorkItemKey key = item.Key;
			WorkRegion value2 = item.Value;
			if (value.TryRemove(key, out var _) && value2._waitingItems.TryGetValue(key, out var value4) && Interlocked.Decrement(ref value4.RemainingDependencies) == 0 && value2._waitingItems.TryRemove(key, out var _))
			{
				pushAction(value4.Item);
			}
		}
		TryPruneEmptyWaiterEntry(tuple, value);
	}

	public bool RemoveDependencyWaiter(int dependencyChunkX, int dependencyChunkZ, int dependencyWorkUnit, WorkItemKey waiterKey)
	{
		(int, int, int) tuple = (dependencyChunkX, dependencyChunkZ, dependencyWorkUnit);
		if (!_dependencyWaiters.TryGetValue(tuple, out var value))
		{
			return false;
		}
		bool result = value.TryRemove(waiterKey, out var _);
		TryPruneEmptyWaiterEntry(tuple, value);
		return result;
	}

	public bool TryDecrementWaitingItem(WorkItemKey waiterKey, Action<WorkItem> pushAction)
	{
		if (!_waitingItems.TryGetValue(waiterKey, out var value))
		{
			return false;
		}
		if (Interlocked.Decrement(ref value.RemainingDependencies) == 0 && _waitingItems.TryRemove(waiterKey, out var _))
		{
			pushAction(value.Item);
		}
		return true;
	}

	public void ClearWaitingItems()
	{
		_waitingItems.Clear();
		_dependencyWaiters.Clear();
	}

	public void ForceRemoveWaitingItem(WorkItemKey key)
	{
		_waitingItems.TryRemove(key, out var _);
	}

	public void RemoveWaiterFromAllDependencies(WorkItemKey waiterKey)
	{
		foreach (KeyValuePair<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> dependencyWaiter in _dependencyWaiters)
		{
			if (dependencyWaiter.Value.TryRemove(waiterKey, out var _))
			{
				TryPruneEmptyWaiterEntry(dependencyWaiter.Key, dependencyWaiter.Value);
			}
		}
	}

	private void TryPruneEmptyWaiterEntry((int, int, int) depKey, ConcurrentDictionary<WorkItemKey, WorkRegion> waiters)
	{
		lock (waiters)
		{
			if (waiters.IsEmpty)
			{
				_dependencyWaiters.TryRemove(new KeyValuePair<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>>(depKey, waiters));
			}
		}
	}

	public IEnumerable<(WorkItemKey key, WaitingItemInfo info)> GetWaitingItems()
	{
		foreach (KeyValuePair<WorkItemKey, WaitingItemInfo> waitingItem in _waitingItems)
		{
			yield return (key: waitingItem.Key, info: waitingItem.Value);
		}
	}

	public IEnumerable<((int cx, int cz, int wu), int waiterCount)> GetDependencyWaiterSummary()
	{
		foreach (KeyValuePair<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> dependencyWaiter in _dependencyWaiters)
		{
			yield return (dependencyWaiter.Key, waiterCount: dependencyWaiter.Value.Count);
		}
	}

	public IEnumerable<((int cx, int cz, int wu) dep, IEnumerable<(WorkItemKey waiter, int waiterRegionX, int waiterRegionZ)> waiters)> GetDependencyWaiterDetails()
	{
		foreach (KeyValuePair<(int, int, int), ConcurrentDictionary<WorkItemKey, WorkRegion>> dependencyWaiter in _dependencyWaiters)
		{
			if (dependencyWaiter.Value.IsEmpty)
			{
				continue;
			}
			List<(WorkItemKey, int, int)> list = new List<(WorkItemKey, int, int)>();
			foreach (KeyValuePair<WorkItemKey, WorkRegion> item in dependencyWaiter.Value)
			{
				list.Add((item.Key, item.Value.RegionX, item.Value.RegionZ));
			}
			if (list.Count > 0)
			{
				yield return (dep: dependencyWaiter.Key, waiters: list);
			}
		}
	}

	public bool TryPush(WorkItem item)
	{
		return AddOrMoveItem(item, toFront: true);
	}

	public bool TryPushToBack(WorkItem item)
	{
		return AddOrMoveItem(item, toFront: false);
	}

	private bool AddOrMoveItem(WorkItem item, bool toFront)
	{
		int targetWorkUnit = item.TargetWorkUnit;
		bool flag;
		lock (_listLocks[targetWorkUnit])
		{
			LinkedList<WorkItem> linkedList = _workLists[targetWorkUnit];
			if (_nodeTrackers[targetWorkUnit].TryGetValue(item, out var value))
			{
				linkedList.Remove(value);
				if (toFront)
				{
					linkedList.AddFirst(value);
				}
				else
				{
					linkedList.AddLast(value);
				}
				flag = false;
			}
			else
			{
				LinkedListNode<WorkItem> value2 = (toFront ? linkedList.AddFirst(item) : linkedList.AddLast(item));
				_nodeTrackers[targetWorkUnit][item] = value2;
				flag = true;
			}
		}
		if (flag)
		{
			Interlocked.Increment(ref _approximateCount);
		}
		LowerEarliestWorkUnitTo(targetWorkUnit);
		return true;
	}

	private void LowerEarliestWorkUnitTo(int workUnit)
	{
		int num = Volatile.Read(in _earliestWorkUnit);
		while (workUnit < num)
		{
			int num2 = Interlocked.CompareExchange(ref _earliestWorkUnit, workUnit, num);
			if (num2 != num)
			{
				num = num2;
				continue;
			}
			break;
		}
	}

	public bool TryPeek(out WorkItem item)
	{
		int orFindEarliestWorkUnit = GetOrFindEarliestWorkUnit();
		if (orFindEarliestWorkUnit < 0)
		{
			item = default;
			return false;
		}
		lock (_listLocks[orFindEarliestWorkUnit])
		{
			LinkedListNode<WorkItem> first = _workLists[orFindEarliestWorkUnit].First;
			if (first == null)
			{
				item = default;
				Volatile.Write(ref _earliestWorkUnit, int.MaxValue);
				return false;
			}
			item = first.Value;
			return true;
		}
	}

	public bool TryPop(out WorkItem item)
	{
		int orFindEarliestWorkUnit = GetOrFindEarliestWorkUnit();
		if (orFindEarliestWorkUnit < 0)
		{
			item = default;
			return false;
		}
		lock (_listLocks[orFindEarliestWorkUnit])
		{
			LinkedListNode<WorkItem> first = _workLists[orFindEarliestWorkUnit].First;
			if (first == null)
			{
				item = default;
				Volatile.Write(ref _earliestWorkUnit, int.MaxValue);
				return false;
			}
			item = first.Value;
			_workLists[orFindEarliestWorkUnit].RemoveFirst();
			_nodeTrackers[orFindEarliestWorkUnit].Remove(item);
		}
		Interlocked.Decrement(ref _approximateCount);
		bool flag;
		lock (_listLocks[orFindEarliestWorkUnit])
		{
			flag = _workLists[orFindEarliestWorkUnit].Count == 0;
		}
		if (flag)
		{
			Interlocked.CompareExchange(ref _earliestWorkUnit, int.MaxValue, orFindEarliestWorkUnit);
		}
		return true;
	}

	private int GetOrFindEarliestWorkUnit()
	{
		int num = Volatile.Read(in _earliestWorkUnit);
		if (num >= 0 && num < WorkUnitDefinitions.TOTAL_WORK_UNITS_COUNT)
		{
			bool flag;
			lock (_listLocks[num])
			{
				flag = _workLists[num].Count > 0;
			}
			if (flag)
			{
				return num;
			}
			Volatile.Write(ref _earliestWorkUnit, int.MaxValue);
		}
		int num2 = 0;
		for (int i = 0; i < _workLists.Length; i++)
		{
			bool flag2;
			lock (_listLocks[i])
			{
				flag2 = _workLists[i].Count > 0;
			}
			num2++;
			if (flag2)
			{
				Interlocked.CompareExchange(ref _earliestWorkUnit, i, num);
				return i;
			}
		}
		Interlocked.CompareExchange(ref _earliestWorkUnit, int.MaxValue, num);
		return -1;
	}

	public bool Contains(WorkItem item)
	{
		int targetWorkUnit = item.TargetWorkUnit;
		lock (_listLocks[targetWorkUnit])
		{
			return _nodeTrackers[targetWorkUnit].ContainsKey(item);
		}
	}
}
