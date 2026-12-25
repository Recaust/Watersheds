using System;
using System.Collections.Generic;

namespace Watersheds.Profiling;

public static class ThreadStaticLists<T>
{
	private const int MaxSlots = 4;

	[ThreadStatic]
	private static List<T>[] _lists;

	public static List<T> GetCleared(int slot)
	{
		if (_lists == null)
		{
			_lists = new List<T>[4];
		}
		List<T>[] lists = _lists;
		if (lists[slot] == null)
		{
			lists[slot] = new List<T>(16);
		}
		_lists[slot].Clear();
		return _lists[slot];
	}
}
