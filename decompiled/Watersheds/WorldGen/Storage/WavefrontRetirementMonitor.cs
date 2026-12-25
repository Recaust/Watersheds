using System;
using System.Threading;
using System.Threading.Tasks;
using Vintagestory.API.Server;
using Watersheds.Config;
using Watersheds.Profiling;

namespace Watersheds.WorldGen.Storage;

internal sealed class WavefrontRetirementMonitor : IDisposable
{
	private const int MaxChunksRetiredPerPass = 8192;

	private const int MaxStreamMapsRetiredPerPass = 256;

	private readonly ICoreServerAPI api;

	private readonly Func<IWavefrontBand> resolveBand;

	private readonly IRetirableChunkCache[] chunkCaches;

	private readonly IRetirableStreamMapCache[] streamMapCaches;

	private long tickListenerId;

	private int passRunning;

	private volatile bool stopped;

	private const int MassiveChunkSmallChunksPerAxis = 4;

	private static bool Enabled => WatershedsConfigAccess.EXTRA_KEEP_RADIUS_IN_MASSIVE_CHUNKS >= 0;

	public WavefrontRetirementMonitor(ICoreServerAPI api, Func<IWavefrontBand> resolveBand, IRetirableChunkCache[] chunkCaches, IRetirableStreamMapCache[] streamMapCaches)
	{
		this.api = api;
		this.resolveBand = resolveBand;
		this.chunkCaches = chunkCaches;
		this.streamMapCaches = streamMapCaches;
	}

	public void Start()
	{
		if (api?.Event != null && Enabled)
		{
			int num = Math.Max(1000, WatershedsConfigAccess.WAVEFRONT_RETIREMENT_PERIOD_MS);
			tickListenerId = api.Event.RegisterGameTickListener(OnTick, num, num);
		}
	}

	public void Dispose()
	{
		stopped = true;
		if (tickListenerId != 0L)
		{
			try
			{
				api?.Event?.UnregisterGameTickListener(tickListenerId);
			}
			catch
			{
			}
			tickListenerId = 0L;
		}
	}

	private void OnTick(float dt)
	{
		if (stopped || !Enabled || Interlocked.Exchange(ref passRunning, 1) == 1)
		{
			return;
		}
		Task.Run(() =>
		{
			try
			{
				RunPass();
			}
			catch (Exception ex)
			{
				try
				{
					api?.Logger?.Warning("[Watersheds] Retiring chunks behind the frontier failed: " + ex.Message);
				}
				catch
				{
				}
			}
			finally
			{
				Interlocked.Exchange(ref passRunning, 0);
			}
		});
	}

	private void RunPass()
	{
		IWavefrontBand wavefrontBand = resolveBand();
		if (wavefrontBand != null)
		{
			if (wavefrontBand.HasLiveAnchors)
			{
				RetireBehindBand(wavefrontBand);
			}
			else
			{
				RetireIfIdleLongEnough(wavefrontBand);
			}
		}
	}

	private void RetireBehindBand(IWavefrontBand band)
	{
		int num = 8192;
		IRetirableChunkCache[] array = chunkCaches;
		foreach (IRetirableChunkCache retirableChunkCache in array)
		{
			if (stopped || num <= 0)
			{
				return;
			}
			ChunkScale scale = retirableChunkCache.Scale;
			num -= retirableChunkCache.RetireWhere(((int X, int Z) coordinate) => !band.IsWithinRetentionBand(coordinate.X, coordinate.Z, scale), num, ChunkDropReason.WavefrontPassed);
		}
		int num2 = 256;
		IRetirableStreamMapCache[] array2 = streamMapCaches;
		foreach (IRetirableStreamMapCache retirableStreamMapCache in array2)
		{
			if (stopped || num2 <= 0)
			{
				break;
			}
			ChunkScale scale2 = retirableStreamMapCache.MapScale;
			int mapSpan = StreamMapSpanInMassiveChunks(scale2);
			int num4 = retirableStreamMapCache.RetireWhere(((int X, int Z) coordinate) => !band.IsWithinRetentionBand(coordinate.X, coordinate.Z, scale2, mapSpan), num2);
			num2 -= num4;
			if (num4 > 0)
			{
				GlobalMemoryCacheProfiler.RecordStreamMapRetires(scale2, num4);
			}
		}
	}

	private void RetireIfIdleLongEnough(IWavefrontBand band)
	{
		int iDLE_FLUSH_AFTER_MS = WatershedsConfigAccess.IDLE_FLUSH_AFTER_MS;
		if (iDLE_FLUSH_AFTER_MS <= 0)
		{
			return;
		}
		long millisecondsSinceLastRequest = band.MillisecondsSinceLastRequest;
		if (millisecondsSinceLastRequest < iDLE_FLUSH_AFTER_MS)
		{
			return;
		}
		int num = 8192;
		IRetirableChunkCache[] array = chunkCaches;
		foreach (IRetirableChunkCache retirableChunkCache in array)
		{
			if (stopped || num <= 0)
			{
				return;
			}
			num -= retirableChunkCache.RetireWhere(null, num, ChunkDropReason.Idle);
		}
		int num2 = 256;
		IRetirableStreamMapCache[] array2 = streamMapCaches;
		foreach (IRetirableStreamMapCache retirableStreamMapCache in array2)
		{
			if (stopped || num2 <= 0)
			{
				break;
			}
			int num3 = retirableStreamMapCache.RetireWhere(null, num2);
			num2 -= num3;
			if (num3 > 0)
			{
				GlobalMemoryCacheProfiler.RecordStreamMapRetires(retirableStreamMapCache.MapScale, num3);
			}
		}
	}

	private static int StreamMapSpanInMassiveChunks(ChunkScale scale)
	{
		int num = WatershedsConfigAccess.MAX_STREAM_LENGTH * WatershedsConfigAccess.STREAM_MAP_SIZE_MULTIPLIER;
		int num2 = num * scale.SmallChunksPerAxis();
		return (num2 + 4 - 1) / 4;
	}
}
