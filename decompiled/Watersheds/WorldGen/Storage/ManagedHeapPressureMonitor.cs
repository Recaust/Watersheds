using System;
using System.Runtime.ConstrainedExecution;
using System.Threading;
using System.Threading.Tasks;
using Vintagestory.API.Common;

namespace Watersheds.WorldGen.Storage;

public sealed class ManagedHeapPressureMonitor(MemoryGovernor governor, ILogger logger = null) : IDisposable
{
	private sealed class Gen2GcCallback : CriticalFinalizerObject
	{
		private readonly Func<bool> callback;

		private Gen2GcCallback(Func<bool> callback)
		{
			this.callback = callback;
		}

		public static void Register(Func<bool> callback)
		{
			new Gen2GcCallback(callback);
		}

		~Gen2GcCallback()
		{
			if (!Environment.HasShutdownStarted)
			{
				bool flag;
				try
				{
					flag = callback();
				}
				catch
				{
					flag = true;
				}
				if (flag)
				{
					GC.ReRegisterForFinalize(this);
				}
			}
		}
	}

	private const double ReliefFractionOfHeldBytes = 0.25;

	private static readonly long ReliefThrottleTicks = TimeSpan.FromSeconds(20L).Ticks;

	private volatile bool stopped;

	private long lastReliefTicks;

	private int reliefRunning;

	private long triggerCount;

	private long bytesShed;

	private long lastLoadRatioBits;

	private long lastTriggerTicks;

	public long TriggerCount => Interlocked.Read(in triggerCount);

	public long BytesShed => Interlocked.Read(in bytesShed);

	public double LastLoadRatio => BitConverter.Int64BitsToDouble(Interlocked.Read(in lastLoadRatioBits));

	public DateTime LastTriggerUtc
	{
		get
		{
			long num = Interlocked.Read(in lastTriggerTicks);
			if (num != 0L)
			{
				return new DateTime(num, DateTimeKind.Utc);
			}
			return DateTime.MinValue;
		}
	}

	private static bool IsMemoryNearlyFull(out MemoryHeadroomReading headroom)
	{
		headroom = MemoryHeadroom.Read();
		return headroom.IsCritical;
	}

	public void Start()
	{
		Gen2GcCallback.Register(OnGen2Collected);
	}

	public void Dispose()
	{
		stopped = true;
	}

	private bool OnGen2Collected()
	{
		if (stopped)
		{
			return false;
		}
		try
		{
			if (!IsMemoryNearlyFull(out var headroom))
			{
				Volatile.Write(ref lastLoadRatioBits, BitConverter.DoubleToInt64Bits(1.0 - headroom.FreeShareOfMachine));
				return true;
			}
			Volatile.Write(ref lastLoadRatioBits, BitConverter.DoubleToInt64Bits(1.0 - headroom.FreeShareOfMachine));
			Interlocked.Increment(ref triggerCount);
			Volatile.Write(ref lastTriggerTicks, DateTime.UtcNow.Ticks);
			TryShedOffThread(headroom);
		}
		catch
		{
		}
		return true;
	}

	private void TryShedOffThread(MemoryHeadroomReading headroom)
	{
		if (governor == null)
		{
			return;
		}
		long ticks = DateTime.UtcNow.Ticks;
		if (ticks - Interlocked.Read(in lastReliefTicks) < ReliefThrottleTicks || Interlocked.Exchange(ref reliefRunning, 1) == 1)
		{
			return;
		}
		Volatile.Write(ref lastReliefTicks, ticks);
		Task.Run(() =>
		{
			try
			{
				long bytesWanted = (long)((double)governor.MeasuredBytes * 0.25);
				long value = governor.TryShed(bytesWanted);
				Interlocked.Add(ref bytesShed, value);
				_ = 0;
			}
			catch
			{
			}
			finally
			{
				Interlocked.Exchange(ref reliefRunning, 0);
			}
		});
	}
}
