using System;
using System.Diagnostics;
using System.Threading;
using Vintagestory.API.Server;
using Watersheds.WorldGen.Storage;

namespace Watersheds.WorldGen.Water;

public class StreamColumnHandoff
{
	private const int MaxPendingColumns = 1024;

	private const long EvictionLogIntervalMilliseconds = 30000L;

	private readonly BoundedLruDictionary<(int X, int Z), StreamColumnWork> pendingWorkByChunk;

	private readonly ICoreServerAPI api;

	private long evictedColumnCount;

	private long lastEvictionLogMilliseconds;

	public StreamColumnHandoff(ICoreServerAPI api)
	{
		this.api = api;
		pendingWorkByChunk = new BoundedLruDictionary<(int, int), StreamColumnWork>(1024, 32, ((int X, int Z) coordinate, StreamColumnWork _) =>
		{
		});
	}

	public void Publish(int chunkX, int chunkZ, StreamColumnWork work)
	{
		if (work != null)
		{
			pendingWorkByChunk.Set((chunkX, chunkZ), work);
		}
	}

	public StreamColumnWork Peek(int chunkX, int chunkZ)
	{
		if (!pendingWorkByChunk.TryGetValue((chunkX, chunkZ), out var value))
		{
			return null;
		}
		return value;
	}

	public void Release(int chunkX, int chunkZ)
	{
		pendingWorkByChunk.Remove((chunkX, chunkZ));
	}

	public void Clear()
	{
		pendingWorkByChunk.Clear();
	}

	[Conditional("DEBUG")]
	private void OnPendingColumnEvicted((int X, int Z) coordinate)
	{
		long num = Interlocked.Increment(ref evictedColumnCount);
		long tickCount = Environment.TickCount64;
		long num2 = Interlocked.Read(in lastEvictionLogMilliseconds);
		if (tickCount - num2 >= 30000 && Interlocked.CompareExchange(ref lastEvictionLogMilliseconds, tickCount, num2) == num2)
		{
			api?.Logger.Warning("[Watersheds] Streambed handoff over capacity ({0} columns); dropped the work for chunk ({1}, {2}) and {3} column(s) in total. Those streambeds keep their vanilla surface blocks.", 1024, coordinate.X, coordinate.Z, num);
		}
	}
}
