using System;
using Watersheds.Config;

namespace Watersheds.WorldGen.Storage;

public static class MemoryHeadroom
{
	private const double MaxTightShareOfMachine = 0.15;

	private const double MaxCriticalShareOfMachine = 0.08;

	public static long TotalBytes => Read().TotalBytes;

	public static long FreeBytes => Read().FreeBytes;

	public static long TightFloorBytes => FloorBytes(WatershedsConfigAccess.MEMORY_TIGHT_HEADROOM_MB, 0.15);

	public static long CriticalFloorBytes => FloorBytes(WatershedsConfigAccess.MEMORY_CRITICAL_HEADROOM_MB, 0.08);

	public static MemoryHeadroomReading Read()
	{
		long num = 0L;
		long num2 = 0L;
		try
		{
			GCMemoryInfo gCMemoryInfo = GC.GetGCMemoryInfo();
			num = gCMemoryInfo.TotalAvailableMemoryBytes;
			num2 = gCMemoryInfo.MemoryLoadBytes;
		}
		catch
		{
		}
		long freeBytes = ((num > 0) ? Math.Max(0L, num - num2) : long.MaxValue);
		return new MemoryHeadroomReading
		{
			TotalBytes = num,
			FreeBytes = freeBytes,
			TightFloorBytes = FloorBytes(WatershedsConfigAccess.MEMORY_TIGHT_HEADROOM_MB, 0.15, num),
			CriticalFloorBytes = FloorBytes(WatershedsConfigAccess.MEMORY_CRITICAL_HEADROOM_MB, 0.08, num)
		};
	}

	private static long FloorBytes(int configuredMB, double maxShareOfMachine)
	{
		return FloorBytes(configuredMB, maxShareOfMachine, TotalOrZero());
	}

	private static long FloorBytes(int configuredMB, double maxShareOfMachine, long totalBytes)
	{
		long num = (long)Math.Max(0, configuredMB) * 1024L * 1024;
		if (totalBytes <= 0)
		{
			return num;
		}
		return Math.Min(num, (long)((double)totalBytes * maxShareOfMachine));
	}

	private static long TotalOrZero()
	{
		try
		{
			return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
		}
		catch
		{
			return 0L;
		}
	}
}
