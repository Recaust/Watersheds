using System.Collections.Generic;

namespace Watersheds.WorldGen.Terrain;

public readonly record struct MassiveSamplePlan
{
	public IReadOnlyDictionary<QuadrantIndex, List<SamplePosition>> AllByQuadrant { get; init; }

	public IReadOnlyList<SamplePosition> SelectedForMassive { get; init; }

	public MassiveSamplePlan(Dictionary<QuadrantIndex, List<SamplePosition>> allByQuadrant, List<SamplePosition> selectedForMassive)
	{
		AllByQuadrant = allByQuadrant;
		SelectedForMassive = selectedForMassive;
	}
}
