using System;
using System.Threading;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkCoordinator;

internal class ChunkCompletionWaiter(int targetWorkUnit) : IDisposable
{
	private readonly ManualResetEventSlim _completionSignal = new ManualResetEventSlim(initialState: false);

	private int _refCount = 1;

	public int TargetWorkUnit => Volatile.Read(in targetWorkUnit);

	public bool IsSet => _completionSignal.IsSet;

	public void UpdateTarget(int newTarget)
	{
		int num;
		do
		{
			num = Volatile.Read(in targetWorkUnit);
		}
		while (newTarget > num && Interlocked.CompareExchange(ref targetWorkUnit, newTarget, num) != num);
	}

	public bool TryAddRef()
	{
		int num;
		do
		{
			num = Volatile.Read(in _refCount);
			if (num == 0)
			{
				return false;
			}
		}
		while (Interlocked.CompareExchange(ref _refCount, num + 1, num) != num);
		return true;
	}

	public bool DecrementRef()
	{
		return Interlocked.Decrement(ref _refCount) == 0;
	}

	public void Signal()
	{
		try
		{
			_completionSignal.Set();
		}
		catch (ObjectDisposedException)
		{
		}
	}

	public void Reset()
	{
		try
		{
			_completionSignal.Reset();
		}
		catch (ObjectDisposedException)
		{
		}
	}

	public bool Wait(int timeoutMs = -1)
	{
		try
		{
			return _completionSignal.Wait(timeoutMs);
		}
		catch (ObjectDisposedException)
		{
			return false;
		}
	}

	public void Dispose()
	{
		_completionSignal?.Dispose();
	}
}
