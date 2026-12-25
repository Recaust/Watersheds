using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkRegions;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public class WorkRegionManager
{
	private readonly ConcurrentDictionary<(int, int), WorkRegion> _regions = new ConcurrentDictionary<(int, int), WorkRegion>();

	private readonly ConcurrentDictionary<(int, int), WorkRegion> _activeRegions = new ConcurrentDictionary<(int, int), WorkRegion>();

	private volatile Action _onWorkAdded;

	public void SetWorkAddedCallback(Action callback)
	{
		_onWorkAdded = callback;
	}

	public WorkRegion GetOrCreateRegion(int regionX, int regionZ)
	{
		return _regions.GetOrAdd((regionX, regionZ), ((int, int) key) => new WorkRegion(key.Item1, key.Item2));
	}

	public WorkRegion TryGetRegion(int regionX, int regionZ)
	{
		if (!_regions.TryGetValue((regionX, regionZ), out var value))
		{
			return null;
		}
		return value;
	}

	public void Push(WorkItem item)
	{
		(int regionX, int regionZ) regionForWorkItem = WorkRegion.GetRegionForWorkItem(item);
		int item2 = regionForWorkItem.regionX;
		int item3 = regionForWorkItem.regionZ;
		WorkRegion orCreateRegion = GetOrCreateRegion(item2, item3);
		if (orCreateRegion.TryPush(item))
		{
			_activeRegions.TryAdd((item2, item3), orCreateRegion);
			try
			{
				_onWorkAdded?.Invoke();
			}
			catch (ObjectDisposedException)
			{
			}
		}
	}

	public void PushToBack(WorkItem item)
	{
		(int regionX, int regionZ) regionForWorkItem = WorkRegion.GetRegionForWorkItem(item);
		int item2 = regionForWorkItem.regionX;
		int item3 = regionForWorkItem.regionZ;
		WorkRegion orCreateRegion = GetOrCreateRegion(item2, item3);
		if (orCreateRegion.TryPushToBack(item))
		{
			_activeRegions.TryAdd((item2, item3), orCreateRegion);
		}
	}

	public IEnumerable<WorkRegion> GetAllRegions()
	{
		return _regions.Values;
	}

	public int GetTotalApproximateCount()
	{
		int num = 0;
		foreach (WorkRegion value in _regions.Values)
		{
			num += value.ApproximateCount;
		}
		return num;
	}

	public bool IsRegionDemandActive(int regionX, int regionZ)
	{
		if (_activeRegions.TryGetValue((regionX, regionZ), out var value) && (value.ApproximateCount > 0 || value.ActiveThreadCount > 0))
		{
			return true;
		}
		if (_regions.TryGetValue((regionX, regionZ), out var value2))
		{
			return value2.ActiveThreadCount > 0;
		}
		return false;
	}

	public bool HasAnyWork()
	{
		foreach (WorkRegion value in _activeRegions.Values)
		{
			if (value.ApproximateCount > 0)
			{
				return true;
			}
		}
		return false;
	}

	public bool ContainsWorkItem(WorkItem item)
	{
		var (regionX, regionZ) = WorkRegion.GetRegionForWorkItem(item);
		return TryGetRegion(regionX, regionZ)?.Contains(item) ?? false;
	}

	public WorkRegion FindActiveRegionWithWorkDistributed()
	{
		int num = 0;
		int num2 = 0;
		int num3 = Environment.CurrentManagedThreadId % 4;
		int num4 = 0;
		foreach (WorkRegion value in _activeRegions.Values)
		{
			num++;
			if (value.ApproximateCount > 0)
			{
				if (num4 < num3)
				{
					num4++;
				}
				else if (value.TryClaimThreadSlot())
				{
					RecordRegionScanCounters(num, num2);
					return value;
				}
			}
			else if (TryRetireEmptyRegion(value))
			{
				num2++;
			}
		}
		if (num3 > 0)
		{
			foreach (WorkRegion value2 in _activeRegions.Values)
			{
				num++;
				if (value2.ApproximateCount > 0 && value2.TryClaimThreadSlot())
				{
					RecordRegionScanCounters(num, num2);
					return value2;
				}
			}
		}
		RecordRegionScanCounters(num, num2);
		RecordWhyNoRegionWasFound();
		return null;
	}

	private static void RecordRegionScanCounters(int regionsScanned, int regionsCleanedUp)
	{
		_ = 0;
	}

	private bool TryRetireEmptyRegion(WorkRegion region)
	{
		if (region.ApproximateCount != 0)
		{
			return false;
		}
		if (!_activeRegions.TryRemove((region.RegionX, region.RegionZ), out var _))
		{
			return false;
		}
		if (region.ApproximateCount > 0)
		{
			_activeRegions.TryAdd((region.RegionX, region.RegionZ), region);
			return false;
		}
		return true;
	}

	private void RecordWhyNoRegionWasFound()
	{
		if (_activeRegions.IsEmpty)
		{
			return;
		}
		bool flag = false;
		bool flag2 = false;
		foreach (WorkRegion value in _activeRegions.Values)
		{
			if (value.ApproximateCount > 0)
			{
				flag = true;
				if (value.ActiveThreadCount < 3)
				{
					flag2 = true;
					break;
				}
			}
		}
		if (!flag)
		{
		}
	}

	public void Clear()
	{
		_activeRegions.Clear();
		_regions.Clear();
	}
}
