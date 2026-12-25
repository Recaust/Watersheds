using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.Storage;

internal sealed class BoundedLruDictionary<TKey, TValue> where TKey : IEquatable<TKey>
{
	private sealed class Shard(int capacity)
	{
		public readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> Map = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(capacity);

		public readonly LinkedList<KeyValuePair<TKey, TValue>> Recency = new LinkedList<KeyValuePair<TKey, TValue>>();

		public readonly object Gate = new object();
	}

	private readonly Shard[] shards;

	private readonly int shardMask;

	private readonly int shardCapacity;

	private readonly Action<TKey, TValue> onCapacityEviction;

	public int Count
	{
		get
		{
			int num = 0;
			for (int i = 0; i < shards.Length; i++)
			{
				Shard shard = shards[i];
				lock (shard.Gate)
				{
					num += shard.Map.Count;
				}
			}
			return num;
		}
	}

	public int Capacity => shardCapacity * shards.Length;

	public BoundedLruDictionary(int totalCapacity, int shardCount = 32, Action<TKey, TValue> onCapacityEviction = null)
	{
		if (totalCapacity <= 0)
		{
			throw new ArgumentOutOfRangeException("totalCapacity");
		}
		if (shardCount <= 0 || (shardCount & (shardCount - 1)) != 0)
		{
			throw new ArgumentException("Shard count must be a positive power of two.", "shardCount");
		}
		shards = new Shard[shardCount];
		shardMask = shardCount - 1;
		shardCapacity = Math.Max(1, totalCapacity / shardCount);
		this.onCapacityEviction = onCapacityEviction;
		int capacity = Math.Max(4, shardCapacity / 4);
		for (int i = 0; i < shardCount; i++)
		{
			shards[i] = new Shard(capacity);
		}
	}

	private Shard GetShard(TKey key)
	{
		return shards[key.GetHashCode() & shardMask];
	}

	public bool TryGetValue(TKey key, out TValue value)
	{
		Shard shard = GetShard(key);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(key, out var value2))
			{
				shard.Recency.Remove(value2);
				shard.Recency.AddFirst(value2);
				value = value2.Value.Value;
				return true;
			}
		}
		value = default;
		return false;
	}

	public void Set(TKey key, TValue value)
	{
		Shard shard = GetShard(key);
		lock (shard.Gate)
		{
			if (shard.Map.TryGetValue(key, out var value2))
			{
				value2.Value = new KeyValuePair<TKey, TValue>(key, value);
				shard.Recency.Remove(value2);
				shard.Recency.AddFirst(value2);
				return;
			}
			LinkedListNode<KeyValuePair<TKey, TValue>> linkedListNode = new LinkedListNode<KeyValuePair<TKey, TValue>>(new KeyValuePair<TKey, TValue>(key, value));
			shard.Recency.AddFirst(linkedListNode);
			shard.Map[key] = linkedListNode;
			while (shard.Map.Count > shardCapacity)
			{
				LinkedListNode<KeyValuePair<TKey, TValue>> last = shard.Recency.Last;
				shard.Recency.RemoveLast();
				shard.Map.Remove(last.Value.Key);
				onCapacityEviction?.Invoke(last.Value.Key, last.Value.Value);
			}
		}
	}

	public bool Remove(TKey key)
	{
		Shard shard = GetShard(key);
		lock (shard.Gate)
		{
			if (!shard.Map.TryGetValue(key, out var value))
			{
				return false;
			}
			shard.Recency.Remove(value);
			return shard.Map.Remove(key);
		}
	}

	public bool ContainsKey(TKey key)
	{
		Shard shard = GetShard(key);
		lock (shard.Gate)
		{
			return shard.Map.ContainsKey(key);
		}
	}

	public void Clear()
	{
		for (int i = 0; i < shards.Length; i++)
		{
			Shard shard = shards[i];
			lock (shard.Gate)
			{
				shard.Map.Clear();
				shard.Recency.Clear();
			}
		}
	}

	public int Shrink(int targetTotalCapacity)
	{
		int num = Math.Max(0, targetTotalCapacity / shards.Length);
		int num2 = 0;
		for (int i = 0; i < shards.Length; i++)
		{
			Shard shard = shards[i];
			lock (shard.Gate)
			{
				while (shard.Map.Count > num)
				{
					LinkedListNode<KeyValuePair<TKey, TValue>> last = shard.Recency.Last;
					if (last != null)
					{
						shard.Recency.RemoveLast();
						shard.Map.Remove(last.Value.Key);
						onCapacityEviction?.Invoke(last.Value.Key, last.Value.Value);
						num2++;
						continue;
					}
					break;
				}
			}
		}
		return num2;
	}
}
