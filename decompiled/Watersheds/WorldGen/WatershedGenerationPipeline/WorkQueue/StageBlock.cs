namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public readonly struct StageBlock(StageKind kind, int baseIndex, int count)
{
	public StageKind Kind { get; } = kind;

	public int Base { get; } = baseIndex;

	public int Count { get; } = count;

	public int Last => Base + Count - 1;

	public bool Contains(int workUnit)
	{
		if (workUnit >= Base)
		{
			return workUnit <= Last;
		}
		return false;
	}
}
