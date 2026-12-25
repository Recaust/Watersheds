using System.Collections.Concurrent;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public sealed class SpeculativeWorkList
{
	public const int Capacity = 512;

	private readonly ConcurrentQueue<WorkItem> _queue = new ConcurrentQueue<WorkItem>();

	private readonly ConcurrentDictionary<WorkItem, byte> _present = new ConcurrentDictionary<WorkItem, byte>();

	public int Count => _present.Count;

	public bool IsLow => _present.Count < 256;

	public bool TryAdd(WorkItem item)
	{
		if (_present.Count >= 512)
		{
			return false;
		}
		if (!_present.TryAdd(item, 0))
		{
			return false;
		}
		_queue.Enqueue(item);
		return true;
	}

	public bool TryPop(out WorkItem item)
	{
		while (_queue.TryDequeue(out item))
		{
			if (_present.TryRemove(item, out var _))
			{
				return true;
			}
		}
		item = default;
		return false;
	}

	public void Clear()
	{
		WorkItem result;
		while (_queue.TryDequeue(out result))
		{
		}
		_present.Clear();
	}
}
