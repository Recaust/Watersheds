using System.Collections.Generic;
using System.Linq;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Terrain;

public class MassiveScaleSampleCoordinator
{
	public static MassiveSamplePlan CalculateSamplePlan(MassiveChunkMapCoordinate massiveCoordinate, int seed)
	{
		Dictionary<QuadrantIndex, List<SamplePosition>> dictionary = new Dictionary<QuadrantIndex, List<SamplePosition>>();
		List<SamplePosition> list = new List<SamplePosition>();
		for (int i = 0; i < 4; i++)
		{
			QuadrantIndex key = (QuadrantIndex)i;
			LargeChunkMapCoordinate largeChunkByQuadrant = massiveCoordinate.GetLargeChunkByQuadrant(i);
			IReadOnlyList<SamplePosition> selectedForLarge = DualScaleSampleCoordinator.CalculateSamplePlan(largeChunkByQuadrant, seed).SelectedForLarge;
			List<SamplePosition> collection = (dictionary[key] = selectedForLarge.ToList());
			list.AddRange(collection);
		}
		List<SamplePosition> selectedForMassive = DualScaleSampleCoordinator.SelectSpreadOutSamples(list, WatershedsConfigAccess.TERRAIN_SAMPLES_PER_CHUNK, seed);
		return new MassiveSamplePlan(dictionary, selectedForMassive);
	}
}
