using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Watersheds.WorldGen.Storage;

public class ConcurrentHashSet<T> : IEnumerable<T>, IEnumerable
{
	private readonly ConcurrentDictionary<T, byte> _dictionary;

	public int Count => _dictionary.Count;

	public bool IsEmpty => _dictionary.IsEmpty;

	public ConcurrentHashSet()
	{
		_dictionary = new ConcurrentDictionary<T, byte>();
	}

	public ConcurrentHashSet(IEnumerable<T> collection)
	{
		_dictionary = new ConcurrentDictionary<T, byte>(collection.Select((T x) => new KeyValuePair<T, byte>(x, 0)));
	}

	public bool Remove(T item)
	{
		byte value;
		return _dictionary.TryRemove(item, out value);
	}

	public bool Contains(T item)
	{
		return _dictionary.ContainsKey(item);
	}

	public void Clear()
	{
		_dictionary.Clear();
	}

	public IEnumerator<T> GetEnumerator()
	{
		return _dictionary.Keys.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	public bool TryAdd(T item)
	{
		return _dictionary.TryAdd(item, 0);
	}

	public ICollection<T> ToList()
	{
		ICollection<T> keys = _dictionary.Keys;
		int count = keys.Count;
		List<T> list = new List<T>(count);
		CollectionsMarshal.SetCount(list, count);
		Span<T> span = CollectionsMarshal.AsSpan(list);
		int num = 0;
		foreach (T item in keys)
		{
			span[num] = item;
			num++;
		}
		return list;
	}
}
