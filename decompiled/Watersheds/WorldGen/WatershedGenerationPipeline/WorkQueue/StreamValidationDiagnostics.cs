using System;
using System.Diagnostics;
using System.Threading;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

internal static class StreamValidationDiagnostics
{
	private static Action<string> _log;

	private static long _thrashTicks;

	private static long _validateEnters;

	private static long _reentrantSkips;

	private static long _restarts;

	private static int _deepestCascade;

	private static int _detailLogsThisWindow;

	private const int MaxDetailLogsPerWindow = 20;

	private static bool Active => Volatile.Read(in _thrashTicks) != 0;

	[Conditional("DEBUG")]
	public static void SetLog(Action<string> log)
	{
		_log = log;
	}

	[Conditional("DEBUG")]
	public static void MarkThrashDetected()
	{
		Interlocked.CompareExchange(ref _thrashTicks, DateTime.UtcNow.Ticks, 0L);
	}

	[Conditional("DEBUG")]
	public static void RecordValidateEnter(int cascadeDepth)
	{
		Interlocked.Increment(ref _validateEnters);
		int num;
		do
		{
			num = Volatile.Read(in _deepestCascade);
		}
		while (cascadeDepth > num && Interlocked.CompareExchange(ref _deepestCascade, cascadeDepth, num) != num);
	}

	[Conditional("DEBUG")]
	public static void RecordReentrantSkip()
	{
		Interlocked.Increment(ref _reentrantSkips);
	}

	[Conditional("DEBUG")]
	public static void RecordRestart()
	{
		Interlocked.Increment(ref _restarts);
	}

	[Conditional("DEBUG")]
	public static void LogDetail(string message)
	{
		if (Active && Interlocked.Increment(ref _detailLogsThisWindow) <= 20)
		{
			_log?.Invoke(message);
		}
	}

	[Conditional("DEBUG")]
	public static void LogWindowSnapshot()
	{
		if (Active)
		{
			long value = Interlocked.Exchange(ref _validateEnters, 0L);
			long value2 = Interlocked.Exchange(ref _reentrantSkips, 0L);
			long value3 = Interlocked.Exchange(ref _restarts, 0L);
			int value4 = Interlocked.Exchange(ref _deepestCascade, 0);
			Interlocked.Exchange(ref _detailLogsThisWindow, 0);
			_log?.Invoke($"[STREAM-VAL] window: ValidateMainStream ran={value}, reentrantSkips={value2}, restarts={value3}, deepestCascade={value4} (high ran/cascade = spinning in a wide/deep conflict cascade; ~0 = blocked elsewhere)");
		}
	}
}
