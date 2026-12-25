using System.Collections.Generic;

namespace Watersheds.WorldGen.Terrain;

public readonly record struct DualScaleSamplePlan
{
	public IReadOnlyDictionary<QuadrantIndex, List<SamplePosition>> AllByQuadrant { get; init; }

	public IReadOnlyList<SamplePosition> SelectedForLarge { get; init; }

	public DualScaleSamplePlan(Dictionary<QuadrantIndex, List<SamplePosition>> allByQuadrant, List<SamplePosition> selectedForLarge)
	{
		AllByQuadrant = allByQuadrant;
		SelectedForLarge = selectedForLarge;
	}
}
