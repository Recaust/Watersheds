using System;
using System.Threading;
using Vintagestory.API.Common;
using Watersheds.Config;
using Watersheds.Profiling;

namespace Watersheds.WorldGen.Storage;

public sealed class GenerationPressureMonitor
{
	private static readonly long RefreshIntervalTicks = TimeSpan.FromSeconds(2L).Ticks;

	private const double CriticalOverCapacityRatio = 0.1;

	private readonly Func<ChunkCacheFillReport> readChunkCacheFill;

	private readonly ILogger logger;

	private long lastRefreshTicks;

	private int level;

	private long lastLoadRatioBits;

	private volatile bool workingSetDoesNotFit;

	public GenerationPressureLevel Level
	{
		get
		{
			RefreshIfDue();
			return (GenerationPressureLevel)Volatile.Read(in level);
		}
	}

	public bool SkipPrewarming
	{
		get
		{
			GenerationPressureLevel generationPressureLevel = Level;
			if (BackpressureOn)
			{
				if (!workingSetDoesNotFit)
				{
					return generationPressureLevel != GenerationPressureLevel.Comfortable;
				}
				return true;
			}
			return false;
		}
	}

	public bool LimitWorkersTakingNewWork
	{
		get
		{
			GenerationPressureLevel generationPressureLevel = Level;
			if (BackpressureOn)
			{
				if (!workingSetDoesNotFit)
				{
					return generationPressureLevel == GenerationPressureLevel.Critical;
				}
				return true;
			}
			return false;
		}
	}

	public bool WorkingSetDoesNotFit => workingSetDoesNotFit;

	public double LastLoadRatio => BitConverter.Int64BitsToDouble(Interlocked.Read(in lastLoadRatioBits));

	private static bool BackpressureOn => WatershedsConfigAccess.SLOW_GENERATION_WHEN_MEMORY_IS_TIGHT;

	public GenerationPressureMonitor(Func<ChunkCacheFillReport> readChunkCacheFill, ILogger logger)
	{
		this.readChunkCacheFill = readChunkCacheFill;
		this.logger = logger;
		lastRefreshTicks = DateTime.UtcNow.Ticks;
		level = (int)Measure();
		GlobalMemoryCacheProfiler.RecordPressureLevel((GenerationPressureLevel)level);
	}

	public void ReportWorkingSetDoesNotFit(string message)
	{
		if (!workingSetDoesNotFit)
		{
			workingSetDoesNotFit = true;
			GlobalMemoryCacheProfiler.RecordWorkingSetDoesNotFit();
		}
	}

	private void RefreshIfDue()
	{
		long ticks = DateTime.UtcNow.Ticks;
		long num = Volatile.Read(in lastRefreshTicks);
		if (ticks - num >= RefreshIntervalTicks && Interlocked.CompareExchange(ref lastRefreshTicks, ticks, num) == num)
		{
			GenerationPressureLevel generationPressureLevel = (GenerationPressureLevel)Volatile.Read(in level);
			GlobalMemoryCacheProfiler.RecordPressureWindow(generationPressureLevel, (ticks - num) / 10000);
			GenerationPressureLevel value = Measure();
			Interlocked.Exchange(ref level, (int)value);
			GlobalMemoryCacheProfiler.RecordPressureLevel(value);
		}
	}

	private GenerationPressureLevel Measure()
	{
		ChunkCacheFillReport chunkCacheFillReport = ReadCacheFill();
		MemoryHeadroomReading memoryHeadroomReading = MemoryHeadroom.Read();
		Interlocked.Exchange(ref lastLoadRatioBits, BitConverter.DoubleToInt64Bits(1.0 - memoryHeadroomReading.FreeShareOfMachine));
		if (memoryHeadroomReading.IsCritical || chunkCacheFillReport.WorstOverCapacityRatio > 0.1)
		{
			return GenerationPressureLevel.Critical;
		}
		if (memoryHeadroomReading.IsTight || chunkCacheFillReport.AnyOverCapacity)
		{
			return GenerationPressureLevel.Tight;
		}
		return GenerationPressureLevel.Comfortable;
	}

	private ChunkCacheFillReport ReadCacheFill()
	{
		try
		{
			return readChunkCacheFill?.Invoke() ?? default(ChunkCacheFillReport);
		}
		catch
		{
			return default;
		}
	}
}
