namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue.WorkRegions;

public class WaitingItemInfo(WorkItem item, int dependencyCount)
{
	public readonly WorkItem Item = item;

	public int RemainingDependencies = dependencyCount;
}
