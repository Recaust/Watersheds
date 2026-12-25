using System;
using System.Diagnostics;

namespace Watersheds.Profiling;

public static class ThreadStaticStopwatches
{
	private const int MaxSlots = 8;

	[ThreadStatic]
	private static Stopwatch[] _stopwatches;

	public static Stopwatch GetStarted(int slot)
	{
		if (_stopwatches == null)
		{
			_stopwatches = new Stopwatch[8];
		}
		Stopwatch[] stopwatches = _stopwatches;
		if (stopwatches[slot] == null)
		{
			stopwatches[slot] = new Stopwatch();
		}
		return _stopwatches[slot];
	}

	[Conditional("DEBUG")]
	public static void Stop(int slot)
	{
		Stopwatch[] stopwatches = _stopwatches;
		if (stopwatches != null)
		{
			stopwatches[slot]?.Stop();
		}
	}

	[Conditional("DEBUG")]
	public static void Resume(int slot)
	{
		Stopwatch[] stopwatches = _stopwatches;
		if (stopwatches != null)
		{
			stopwatches[slot]?.Start();
		}
	}
}
