using System.Collections.Concurrent;

namespace Watersheds.WorldGen.Water;

public class StreamWaterPositionTracker
{
	private readonly ConcurrentQueue<StreamWaterBlockInfo> streamWaterBlocks = new ConcurrentQueue<StreamWaterBlockInfo>();

	public bool IsEmpty => streamWaterBlocks.IsEmpty;

	public void Add(StreamWaterBlockInfo info)
	{
		streamWaterBlocks.Enqueue(info);
	}

	public bool TryGetNext(out StreamWaterBlockInfo blockInfo)
	{
		return streamWaterBlocks.TryDequeue(out blockInfo);
	}
}
