using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Watersheds.Profiling;

namespace Watersheds.WorldGen.Storage;

public abstract class StreamMapMemoryCacheBase<TStreamMap> : MemoryCache, IRetirableStreamMapCache, IMemoryGovernedCache where TStreamMap : class
{
	private sealed class PinnedMap
	{
		public TStreamMap Map;

		public int Count;

		public bool EvictedWhilePinned;
	}

	private sealed class GenerationInfo
	{
		private int generationStarted;

		public TaskCompletionSource<TStreamMap> CompletionSource { get; } = new TaskCompletionSource<TStreamMap>(TaskCreationOptions.RunContinuationsAsynchronously);

		public bool TryClaimGeneration()
		{
			return Interlocked.CompareExchange(ref generationStarted, 1, 0) == 0;
		}
	}

	private readonly ConcurrentDictionary<(int X, int Z), GenerationInfo> pendingGenerations = new ConcurrentDictionary<(int, int), GenerationInfo>();

	private readonly ConcurrentDictionary<(int X, int Z), byte> residentKeys = new ConcurrentDictionary<(int, int), byte>();

	private readonly ConcurrentDictionary<(int X, int Z), PinnedMap> pinnedMaps = new ConcurrentDictionary<(int, int), PinnedMap>();

	private readonly long perMapBytes;

	private readonly int floorEntries;

	private readonly long budgetBytes;

	protected abstract string ScaleName { get; }

	protected abstract ChunkScale Scale { get; }

	ChunkScale IRetirableStreamMapCache.MapScale => Scale;

	public string Name => Scale.DbName() + " stream maps";

	public long MeasuredBytes => Count * perMapBytes;

	public long BudgetBytes => budgetBytes;

	public int EntryCount => Count;

	public int FloorEntries => floorEntries;

	public string ReportDetail => $"floor {floorEntries}, {pinnedMaps.Count:N0} pinned by terrain passes, ~{(double)perMapBytes / 1048576.0:F1} MiB each";

	protected StreamMapMemoryCacheBase(IOptions<MemoryCacheOptions> optionsAccessor, long perMapBytes, int floorEntries)
		: base(optionsAccessor)
	{
		this.perMapBytes = Math.Max(1L, perMapBytes);
		this.floorEntries = Math.Max(0, floorEntries);
		budgetBytes = (optionsAccessor?.Value?.SizeLimit).GetValueOrDefault();
	}

	protected abstract TStreamMap LoadFromDisk((int X, int Z) chunkCoordinate);

	protected abstract TStreamMap BuildFreshStreamMap((int X, int Z) chunkCoordinate);

	protected virtual void OnCapacityEviction()
	{
	}

	public Task<TStreamMap> GetFromCacheOrChunkStorageAsync((int X, int Z) chunkCoordinate, CancellationToken cancellationToken = default(CancellationToken))
	{
		if (this.TryGetValue<TStreamMap>(chunkCoordinate, out TStreamMap value))
		{
			return Task.FromResult(value);
		}
		GenerationInfo orAdd = pendingGenerations.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new GenerationInfo());
		if (orAdd.TryClaimGeneration())
		{
			GenerateStreamMap(chunkCoordinate, orAdd);
		}
		return orAdd.CompletionSource.Task;
	}

	private void GenerateStreamMap((int X, int Z) chunkCoordinate, GenerationInfo genInfo)
	{
		try
		{
			TStreamMap val = LoadFromDisk(chunkCoordinate);
			if (val != null)
			{
				GlobalMemoryCacheProfiler.RecordStreamMapDiskLoad(Scale);
				genInfo.CompletionSource.TrySetResult(val);
				CacheStreamMap(chunkCoordinate, val);
				return;
			}
			long timestamp = Stopwatch.GetTimestamp();
			TStreamMap val2 = BuildFreshStreamMap(chunkCoordinate);
			if (val2 == null)
			{
				genInfo.CompletionSource.TrySetResult(null);
				return;
			}
			GlobalMemoryCacheProfiler.RecordStreamMapRebuild(Scale, (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency);
			genInfo.CompletionSource.TrySetResult(val2);
			CacheStreamMap(chunkCoordinate, val2);
		}
		catch (Exception ex)
		{
			try
			{
				WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] Failed to build {0} stream map for chunk ({1}, {2}); falling back to no influence. {3}", ScaleName, chunkCoordinate.X, chunkCoordinate.Z, ex);
			}
			catch
			{
			}
			genInfo.CompletionSource.TrySetResult(null);
		}
		finally
		{
			pendingGenerations.TryRemove(chunkCoordinate, out var _);
		}
	}

	public void Store((int X, int Z) chunkCoordinate, TStreamMap streamMap)
	{
		CacheStreamMap(chunkCoordinate, streamMap);
	}

	public void Pin((int X, int Z) chunkCoordinate, TStreamMap streamMap)
	{
		if (streamMap == null)
		{
			return;
		}
		PinnedMap orAdd = pinnedMaps.GetOrAdd(chunkCoordinate, ((int X, int Z) _) => new PinnedMap());
		lock (orAdd)
		{
			PinnedMap pinnedMap = orAdd;
			if (pinnedMap.Map == null)
			{
				pinnedMap.Map = streamMap;
			}
			orAdd.Count++;
		}
	}

	public void Unpin((int X, int Z) chunkCoordinate)
	{
		if (!pinnedMaps.TryGetValue(chunkCoordinate, out var value))
		{
			return;
		}
		TStreamMap val = null;
		lock (value)
		{
			value.Count--;
			if (value.Count > 0)
			{
				return;
			}
			pinnedMaps.TryRemove(chunkCoordinate, out var _);
			if (value.EvictedWhilePinned)
			{
				val = value.Map;
			}
		}
		if (val != null && !TryGetValue(chunkCoordinate, out object _))
		{
			CacheStreamMap(chunkCoordinate, val);
		}
	}

	public int RetireWhere(Func<(int X, int Z), bool> shouldRetire, int maxToRetire)
	{
		if (maxToRetire <= 0)
		{
			return 0;
		}
		List<(int, int)> list = null;
		foreach (var key in residentKeys.Keys)
		{
			if (!TryGetValue(key, out object _))
			{
				residentKeys.TryRemove(key, out var _);
			}
			else if (!pendingGenerations.ContainsKey(key) && !pinnedMaps.ContainsKey(key) && (shouldRetire == null || shouldRetire(key)))
			{
				if (list == null)
				{
					list = new List<(int, int)>(Math.Min(maxToRetire, 64));
				}
				list.Add(key);
				if (list.Count >= maxToRetire)
				{
					break;
				}
			}
		}
		if (list == null)
		{
			return 0;
		}
		foreach (var item in list)
		{
			Remove(item);
		}
		return list.Count;
	}

	public long ShedTo(long targetBytes)
	{
		int count = Count;
		int num = count - floorEntries;
		if (num <= 0)
		{
			return 0L;
		}
		long num2 = MeasuredBytes - Math.Max(0L, targetBytes);
		if (num2 <= 0)
		{
			return 0L;
		}
		long num3 = Math.Min(num, (num2 + perMapBytes - 1) / perMapBytes);
		if (num3 <= 0)
		{
			return 0L;
		}
		Compact(Math.Min(1.0, (double)num3 / (double)count));
		int num4 = Math.Max(0, count - Count);
		return num4 * perMapBytes;
	}

	public void ClearCache()
	{
		pendingGenerations.Clear();
		Compact(1.0);
		residentKeys.Clear();
	}

	private void CacheStreamMap((int X, int Z) chunkCoordinate, TStreamMap streamMap)
	{
		try
		{
			MemoryCacheEntryOptions options = new MemoryCacheEntryOptions
			{
				Size = perMapBytes
			};
			options.RegisterPostEvictionCallback((object key, object? value, EvictionReason reason, object? state) =>
			{
				if (reason == EvictionReason.Capacity)
				{
					GlobalMemoryCacheProfiler.RecordStreamMapCapacityDrop(Scale);
					OnCapacityEviction();
				}
				if (reason != EvictionReason.Replaced && key is ValueTuple<int, int> key2)
				{
					residentKeys.TryRemove(key2, out var _);
					if (pinnedMaps.TryGetValue(key2, out var value3))
					{
						lock (value3)
						{
							if (value3.Count > 0)
							{
								value3.EvictedWhilePinned = true;
								return;
							}
						}
					}
				}
				(value as IDisposable)?.Dispose();
			});
			this.Set(chunkCoordinate, streamMap, options);
			residentKeys[chunkCoordinate] = 0;
		}
		catch (Exception)
		{
		}
	}
}
