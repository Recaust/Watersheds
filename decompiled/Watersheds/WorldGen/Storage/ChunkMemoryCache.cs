using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vintagestory.API.Util;
using Watersheds.Profiling;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Storage;

internal sealed class ChunkMemoryCache<TChunk> : IRetirableChunkCache, IMemoryGovernedCache where TChunk : WatershedChunk
{
	private sealed class Entry
	{
		public TChunk Chunk;

		public int PinCount;

		public int SerializedBytes;

		public bool Evicting;

		public DateTime PinnedSinceUtc;

		public LinkedListNode<(int X, int Z)> RecencyNode;
	}

	private sealed class Shard
	{
		public readonly Dictionary<(int X, int Z), Entry> Map = new Dictionary<(int, int), Entry>();

		public readonly LinkedList<(int X, int Z)> Recency = new LinkedList<(int, int)>();

		public readonly object Gate = new object();
	}

	private const int FlushBatchSize = 256;

	private const int EntryCountSanityCeiling = 500000;

	private const int SeedSerializedBytes = 30000;

	private const double SeedInflationRatio = 2.5;

	private const int InflationSampleInterval = 64;

	private readonly Shard[] shards;

	private readonly int shardMask;

	private readonly ChunkScale scale;

	private readonly ChunkResidencyPool pool;

	private readonly Func<(int X, int Z), byte[]> retrieveChunkData;

	private readonly Action<IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)>> storeChunkBatch;

	private readonly Action<(int X, int Z), byte[]> storeChunkData;

	private readonly Action<TChunk> onChunkLoaded;

	private readonly Action<(int X, int Z)> onCoordinateRemoved;

	private readonly ConcurrentDictionary<(int X, int Z), object> instanceLocks = new ConcurrentDictionary<(int, int), object>();

	private int totalCount;

	private long residentSerializedBytes;

	private int drainRunning;

	private int drainPending;

	private volatile bool disposed;

	private int sanityCeilingWarned;

	private long serializedSampleCount;

	private long serializedSampleBytes;

	private long inflationSampleCount;

	private long inflationSampleSerializedBytes;

	private long inflationSampleManagedBytes;

	private int loadsSinceInflationSample;

	private const double MaxInflationRatio = 8.0;

	public int Count => Volatile.Read(in totalCount);

	int IMemoryGovernedCache.EntryCount => Count;

	public string Name => scale.DbName() + " chunks";

	public ChunkScale Scale => scale;

	public long MeasuredBytes => (long)((double)Math.Max(0L, Volatile.Read(in residentSerializedBytes)) * InflationRatio);

	public long BudgetBytes => pool.ShareOfBudget(MeasuredBytes);

	public long OverBudgetBytes => Math.Max(0L, MeasuredBytes - BudgetBytes);

	private long DrainTargetBytes => pool.TargetFor(MeasuredBytes);

	public int AverageSerializedBytes
	{
		get
		{
			long num = Volatile.Read(in serializedSampleCount);
			if (num > 0)
			{
				return (int)(Volatile.Read(in serializedSampleBytes) / num);
			}
			return 30000;
		}
	}

	public double InflationRatio
	{
		get
		{
			double sampledInflationRatio = SampledInflationRatio;
			if (!(sampledInflationRatio <= 0.0))
			{
				return Math.Clamp(sampledInflationRatio, 1.0, 8.0);
			}
			return 2.5;
		}
	}

	private double SampledInflationRatio
	{
		get
		{
			long num = Volatile.Read(in inflationSampleSerializedBytes);
			long num2 = Volatile.Read(in inflationSampleManagedBytes);
			if (Volatile.Read(in inflationSampleCount) <= 0 || num <= 0 || num2 <= 0)
			{
				return 0.0;
			}
			return (double)num2 / (double)num;
		}
	}

	public bool InflationRatioAtCap => SampledInflationRatio > 8.0;

	public string ReportDetail
	{
		get
		{
			(int Count, long SerializedBytes) tuple = CountPins();
			int item = tuple.Count;
			long item2 = tuple.SerializedBytes;
			int averageSerializedBytes = AverageSerializedBytes;
			string value = ((averageSerializedBytes >= 1024) ? $"{averageSerializedBytes / 1024:N0} KiB" : $"{averageSerializedBytes:N0} B");
			string value2 = (InflationRatioAtCap ? $"x{InflationRatio:F1} in memory (AT CAP, real cost is higher and unmeasured)" : $"x{InflationRatio:F1} in memory");
			return $"{item:N0} pinned (~{(double)item2 * InflationRatio / 1048576.0:F1} MiB), ~{value} each on disk {value2}, shared pool";
		}
	}

	public ChunkMemoryCache(ChunkResidencyPool pool, ChunkScale scale, Func<(int X, int Z), byte[]> retrieveChunkData, Action<IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)>> storeChunkBatch, Action<(int X, int Z), byte[]> storeChunkData, Action<TChunk> onChunkLoaded, Action<(int X, int Z)> onCoordinateRemoved = null, int seedSerializedBytes = 0, int shardCount = 32)
	{
		ArgumentNullException.ThrowIfNull(pool, "pool");
		if (shardCount <= 0 || (shardCount & (shardCount - 1)) != 0)
		{
			throw new ArgumentException("Shard count must be a positive power of two.", "shardCount");
		}
		shards = new Shard[shardCount];
		shardMask = shardCount - 1;
		this.scale = scale;
		this.pool = pool;
		this.retrieveChunkData = retrieveChunkData;
		this.storeChunkBatch = storeChunkBatch;
		this.storeChunkData = storeChunkData;
		this.onChunkLoaded = onChunkLoaded;
		this.onCoordinateRemoved = onCoordinateRemoved;
		if (seedSerializedBytes > 0)
		{
			serializedSampleCount = 1L;
			serializedSampleBytes = seedSerializedBytes;
		}
		for (int i = 0; i < shardCount; i++)
		{
			shards[i] = new Shard();
		}
		pool.AddContributor(() => MeasuredBytes);
	}

	long IMemoryGovernedCache.ShedTo(long targetBytes)
	{
		return EvictDownToBytes(targetBytes);
	}

	private Shard GetShard((int X, int Z) coordinate)
	{
		return shards[coordinate.GetHashCode() & shardMask];
	}

	public TChunk GetOrLoad((int X, int Z) coordinate)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(coordinate, out var value) && !value.Evicting)
			{
				TouchLocked(shard, value);
				return value.Chunk;
			}
		}
		object orAdd = instanceLocks.GetOrAdd(coordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			lock (shard.Gate)
			{
				if (shard.Map.TryGetValue(coordinate, out var value2))
				{
					value2.Evicting = false;
					TouchLocked(shard, value2);
					return value2.Chunk;
				}
			}
			byte[] array = retrieveChunkData(coordinate);
			if (array == null)
			{
				return null;
			}
			bool flag = ShouldSampleInflation();
			long num = (flag ? GC.GetAllocatedBytesForCurrentThread() : 0);
			TChunk val = SerializerUtil.Deserialize<TChunk>(array);
			if (flag)
			{
				long managedBytes = GC.GetAllocatedBytesForCurrentThread() - num;
				RecordInflationSample(array.Length, managedBytes);
			}
			GlobalMemoryCacheProfiler.RecordChunkDbReload(scale);
			onChunkLoaded?.Invoke(val);
			lock (shard.Gate)
			{
				if (shard.Map.TryGetValue(coordinate, out var value3))
				{
					value3.Evicting = false;
					TouchLocked(shard, value3);
					return value3.Chunk;
				}
				InsertLocked(shard, coordinate, val, array.Length);
			}
			RequestCapacityDrainIfOverfull();
			return val;
		}
	}

	public void Put((int X, int Z) coordinate, TChunk chunk)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(coordinate, out var value))
			{
				value.Chunk = chunk;
				value.Evicting = false;
				TouchLocked(shard, value);
			}
			else
			{
				InsertLocked(shard, coordinate, chunk, AverageSerializedBytes);
			}
		}
		RequestCapacityDrainIfOverfull();
	}

	public void Persist((int X, int Z) coordinate, TChunk chunk)
	{
		object orAdd = instanceLocks.GetOrAdd(coordinate, ((int X, int Z) _) => new object());
		byte[] array;
		lock (orAdd)
		{
			array = SerializerUtil.Serialize(chunk);
		}
		RecordSerializedSample(array.Length);
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(coordinate, out var value))
			{
				value.Evicting = false;
				CorrectEntrySizeLocked(value, array.Length);
			}
		}
		storeChunkData(coordinate, array);
	}

	private static void TouchLocked(Shard shard, Entry entry)
	{
		shard.Recency.Remove(entry.RecencyNode);
		shard.Recency.AddFirst(entry.RecencyNode);
	}

	private void InsertLocked(Shard shard, (int X, int Z) coordinate, TChunk chunk, int serializedBytes)
	{
		int num = ((serializedBytes > 0) ? serializedBytes : AverageSerializedBytes);
		Entry value = new Entry
		{
			Chunk = chunk,
			SerializedBytes = num,
			RecencyNode = shard.Recency.AddFirst(coordinate)
		};
		shard.Map[coordinate] = value;
		Interlocked.Increment(ref totalCount);
		AddResidentBytes(num);
	}

	private void RemoveLocked(Shard shard, (int X, int Z) coordinate, Entry entry)
	{
		shard.Recency.Remove(entry.RecencyNode);
		shard.Map.Remove(coordinate);
		Interlocked.Decrement(ref totalCount);
		AddResidentBytes(-entry.SerializedBytes);
	}

	private void CorrectEntrySizeLocked(Entry entry, int serializedBytes)
	{
		if (serializedBytes > 0 && serializedBytes != entry.SerializedBytes)
		{
			AddResidentBytes(serializedBytes - entry.SerializedBytes);
			entry.SerializedBytes = serializedBytes;
		}
	}

	private void AddResidentBytes(long deltaBytes)
	{
		if (deltaBytes != 0L)
		{
			Interlocked.Add(ref residentSerializedBytes, deltaBytes);
		}
	}

	private bool ShouldSampleInflation()
	{
		return Interlocked.Increment(ref loadsSinceInflationSample) % 64 == 0;
	}

	private void RecordInflationSample(int serializedBytes, long managedBytes)
	{
		if (serializedBytes > 0 && managedBytes > 0)
		{
			Interlocked.Increment(ref inflationSampleCount);
			Interlocked.Add(ref inflationSampleSerializedBytes, serializedBytes);
			Interlocked.Add(ref inflationSampleManagedBytes, managedBytes);
			RecordSerializedSample(serializedBytes);
		}
	}

	private void RecordSerializedSample(int serializedBytes)
	{
		if (serializedBytes > 0)
		{
			Interlocked.Increment(ref serializedSampleCount);
			Interlocked.Add(ref serializedSampleBytes, serializedBytes);
		}
	}

	private (int Count, long SerializedBytes) CountPins()
	{
		int num = 0;
		long num2 = 0L;
		for (int i = 0; i < shards.Length; i++)
		{
			Shard shard = shards[i];
			lock (shard.Gate)
			{
				foreach (KeyValuePair<(int, int), Entry> item in shard.Map)
				{
					if (item.Value.PinCount > 0)
					{
						num++;
						num2 += item.Value.SerializedBytes;
					}
				}
			}
		}
		return (Count: num, SerializedBytes: num2);
	}

	public bool TryPin((int X, int Z) coordinate)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (!shard.Map.TryGetValue(coordinate, out var value) || value.Evicting)
			{
				return false;
			}
			if (value.PinCount == 0)
			{
				value.PinnedSinceUtc = DateTime.UtcNow;
			}
			value.PinCount++;
			return true;
		}
	}

	public bool PinResident((int X, int Z) coordinate)
	{
		if (TryPin(coordinate))
		{
			return true;
		}
		if (GetOrLoad(coordinate) == null)
		{
			return false;
		}
		return TryPin(coordinate);
	}

	public void Unpin((int X, int Z) coordinate)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(coordinate, out var value) && value.PinCount > 0)
			{
				value.PinCount--;
			}
		}
	}

	public string DescribeStalePins(TimeSpan olderThan, int maxReported = 3)
	{
		DateTime dateTime = DateTime.UtcNow - olderThan;
		List<string> list = null;
		int num = 0;
		for (int i = 0; i < shards.Length; i++)
		{
			Shard shard = shards[i];
			lock (shard.Gate)
			{
				foreach (KeyValuePair<(int, int), Entry> item in shard.Map)
				{
					Entry value = item.Value;
					if (value.PinCount <= 0 || value.PinnedSinceUtc > dateTime)
					{
						continue;
					}
					num++;
					if (num <= maxReported)
					{
						if (list == null)
						{
							list = new List<string>();
						}
						list.Add($"({item.Key.Item1},{item.Key.Item2}) held by {value.PinCount} for {(DateTime.UtcNow - value.PinnedSinceUtc).TotalMinutes:F0} min");
					}
				}
			}
		}
		if (list == null)
		{
			return null;
		}
		string text = ((num > maxReported) ? $" and {num - maxReported} more" : "");
		return scale.DbName() + " chunks in use for a very long time: " + string.Join(", ", list) + text;
	}

	public long EvictDownToBytes(long targetBytes)
	{
		if (disposed)
		{
			return 0L;
		}
		double inflationRatio = InflationRatio;
		long num = (long)((double)(MeasuredBytes - Math.Max(0L, targetBytes)) / inflationRatio);
		if (num <= 0)
		{
			return 0L;
		}
		long num2 = 0L;
		List<((int, int), byte[])> list = new List<((int, int), byte[])>(256);
		List<Entry> list2 = new List<Entry>(256);
		for (int i = 0; i < shards.Length; i++)
		{
			if (disposed)
			{
				break;
			}
			if (num2 >= num)
			{
				break;
			}
			Shard shard = shards[i];
			int num3;
			lock (shard.Gate)
			{
				num3 = shard.Map.Count + 256;
			}
			while (num3-- > 0 && num2 < num)
			{
				(int, int) coordinate;
				Entry entry;
				lock (shard.Gate)
				{
					if (!TrySelectVictimLocked(shard, out coordinate, out entry))
					{
						break;
					}
					entry.Evicting = true;
					goto IL_00d1;
				}
				IL_00d1:
				byte[] array = TrySerializeVictim(coordinate, entry);
				if (array != null)
				{
					list.Add((coordinate, array));
					list2.Add(entry);
					num2 += array.Length;
					if (list.Count >= 256)
					{
						CommitEvictionBatch(list, list2, ChunkDropReason.Capacity);
					}
				}
			}
		}
		CommitEvictionBatch(list, list2, ChunkDropReason.Capacity);
		return (long)((double)num2 * inflationRatio);
	}

	public int RetireWhere(Func<(int X, int Z), bool> shouldRetire, int maxToRetire, ChunkDropReason reason)
	{
		if (disposed || maxToRetire <= 0)
		{
			return 0;
		}
		int num = 0;
		int num2 = 0;
		List<((int, int), byte[])> list = new List<((int, int), byte[])>(256);
		List<Entry> list2 = new List<Entry>(256);
		List<(int, int)> list3 = new List<(int, int)>();
		for (int i = 0; i < shards.Length; i++)
		{
			if (disposed)
			{
				break;
			}
			if (num2 >= maxToRetire)
			{
				break;
			}
			Shard shard = shards[i];
			list3.Clear();
			lock (shard.Gate)
			{
				foreach (KeyValuePair<(int, int), Entry> item in shard.Map)
				{
					if (!IsBusyLocked(item.Value))
					{
						list3.Add(item.Key);
					}
				}
			}
			foreach (var item2 in list3)
			{
				if (num2 >= maxToRetire || disposed)
				{
					break;
				}
				if (shouldRetire != null && !shouldRetire(item2))
				{
					continue;
				}
				Entry value;
				lock (shard.Gate)
				{
					if (!shard.Map.TryGetValue(item2, out value) || IsBusyLocked(value))
					{
						continue;
					}
					value.Evicting = true;
					goto IL_013f;
				}
				IL_013f:
				byte[] array = TrySerializeVictim(item2, value);
				if (array != null)
				{
					list.Add((item2, array));
					list2.Add(value);
					num2++;
					if (list.Count >= 256)
					{
						num += CommitEvictionBatch(list, list2, reason);
					}
				}
			}
		}
		return num + CommitEvictionBatch(list, list2, reason);
	}

	private static bool IsBusyLocked(Entry entry)
	{
		if (entry.PinCount <= 0 && !entry.Evicting)
		{
			return entry.Chunk.InProgressWorkUnit >= 0;
		}
		return true;
	}

	private static bool TrySelectVictimLocked(Shard shard, out (int X, int Z) coordinate, out Entry entry)
	{
		for (LinkedListNode<(int, int)> linkedListNode = shard.Recency.Last; linkedListNode != null; linkedListNode = linkedListNode.Previous)
		{
			if (shard.Map.TryGetValue(linkedListNode.Value, out var value) && !IsBusyLocked(value))
			{
				coordinate = linkedListNode.Value;
				entry = value;
				return true;
			}
		}
		coordinate = default;
		entry = null;
		return false;
	}

	private byte[] TrySerializeVictim((int X, int Z) coordinate, Entry victim)
	{
		object orAdd = instanceLocks.GetOrAdd(coordinate, ((int X, int Z) _) => new object());
		lock (orAdd)
		{
			Shard shard = GetShard(coordinate);
			TChunk chunk;
			lock (shard.Gate)
			{
				if (!shard.Map.TryGetValue(coordinate, out var value) || value != victim)
				{
					return null;
				}
				if (!victim.Evicting || victim.PinCount > 0 || victim.Chunk.InProgressWorkUnit >= 0)
				{
					victim.Evicting = false;
					return null;
				}
				chunk = victim.Chunk;
			}
			try
			{
				byte[] array = SerializerUtil.Serialize(chunk);
				RecordSerializedSample(array.Length);
				lock (shard.Gate)
				{
					if (shard.Map.TryGetValue(coordinate, out var value2) && value2 == victim)
					{
						CorrectEntrySizeLocked(victim, array.Length);
					}
				}
				return array;
			}
			catch
			{
				CancelEviction(coordinate, victim);
				return null;
			}
		}
	}

	private int CommitEvictionBatch(List<((int X, int Z) Coordinate, byte[] Data)> pendingRows, List<Entry> pendingEntries, ChunkDropReason reason)
	{
		if (pendingRows.Count == 0)
		{
			return 0;
		}
		int count = pendingRows.Count;
		try
		{
			storeChunkBatch(pendingRows);
		}
		catch
		{
			for (int i = 0; i < count; i++)
			{
				CancelEviction(pendingRows[i].Coordinate, pendingEntries[i]);
			}
			pendingRows.Clear();
			pendingEntries.Clear();
			return 0;
		}
		GlobalMemoryCacheProfiler.RecordChunkFlushBatch(count);
		int num = 0;
		for (int j = 0; j < count; j++)
		{
			if (TryDropEvictedEntry(pendingRows[j].Coordinate, pendingEntries[j], reason))
			{
				num++;
			}
			else
			{
				GlobalMemoryCacheProfiler.RecordChunkFlushRowStillResident();
			}
		}
		pendingRows.Clear();
		pendingEntries.Clear();
		return num;
	}

	private bool TryDropEvictedEntry((int X, int Z) coordinate, Entry victim, ChunkDropReason reason)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (!shard.Map.TryGetValue(coordinate, out var value) || value != victim)
			{
				return false;
			}
			if (!victim.Evicting || victim.PinCount > 0 || victim.Chunk.InProgressWorkUnit >= 0)
			{
				victim.Evicting = false;
				return false;
			}
			RemoveLocked(shard, coordinate, victim);
		}
		instanceLocks.TryRemove(coordinate, out var _);
		onCoordinateRemoved?.Invoke(coordinate);
		GlobalMemoryCacheProfiler.RecordChunkDrop(scale, reason);
		return true;
	}

	private void CancelEviction((int X, int Z) coordinate, Entry victim)
	{
		Shard shard = GetShard(coordinate);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(coordinate, out var value) && value == victim)
			{
				victim.Evicting = false;
			}
		}
	}

	public void FlushAndRemove((int X, int Z) coordinate)
	{
		Shard shard = GetShard(coordinate);
		Entry value;
		lock (shard.Gate)
		{
			if (!shard.Map.TryGetValue(coordinate, out value))
			{
				instanceLocks.TryRemove(coordinate, out var _);
				onCoordinateRemoved?.Invoke(coordinate);
				return;
			}
			if (IsBusyLocked(value))
			{
				return;
			}
			value.Evicting = true;
		}
		byte[] array = TrySerializeVictim(coordinate, value);
		if (array != null)
		{
			try
			{
				storeChunkData(coordinate, array);
			}
			catch
			{
				CancelEviction(coordinate, value);
				return;
			}
			TryDropEvictedEntry(coordinate, value, ChunkDropReason.Capacity);
		}
	}

	private void RequestCapacityDrainIfOverfull()
	{
		if (disposed)
		{
			return;
		}
		WarnIfEntryCeilingReached();
		if (!pool.IsOverBudget)
		{
			return;
		}
		Interlocked.Exchange(ref drainPending, 1);
		if (Interlocked.Exchange(ref drainRunning, 1) == 1)
		{
			return;
		}
		Task.Run(() =>
		{
			try
			{
				while (!disposed && Interlocked.Exchange(ref drainPending, 0) == 1)
				{
					EvictDownToBytes(DrainTargetBytes);
				}
			}
			catch
			{
			}
			finally
			{
				Interlocked.Exchange(ref drainRunning, 0);
			}
			if (!disposed && Volatile.Read(in drainPending) == 1)
			{
				RequestCapacityDrainIfOverfull();
			}
		});
	}

	private void WarnIfEntryCeilingReached()
	{
		if (Count < 500000 || Interlocked.Exchange(ref sanityCeilingWarned, 1) == 1)
		{
			return;
		}
		try
		{
			WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] The {0} chunk cache is holding {1:N0} chunks, which it should never reach - the byte budget is meant to stop it long before. Chunks are being priced at about {2:N0} bytes each, which must be far too low. Memory use will be higher than the settings ask for this session.", scale.DbName(), Count, AverageSerializedBytes);
		}
		catch
		{
		}
	}

	public void Clear()
	{
		disposed = true;
		for (int i = 0; i < shards.Length; i++)
		{
			Shard shard = shards[i];
			lock (shard.Gate)
			{
				shard.Map.Clear();
				shard.Recency.Clear();
			}
		}
		instanceLocks.Clear();
		Interlocked.Exchange(ref totalCount, 0);
		Interlocked.Exchange(ref residentSerializedBytes, 0L);
	}
}
