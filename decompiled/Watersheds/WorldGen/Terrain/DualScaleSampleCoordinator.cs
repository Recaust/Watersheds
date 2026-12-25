using System;
using System.Collections.Generic;
using System.Linq;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Terrain;

public class DualScaleSampleCoordinator
{
	public static DualScaleSamplePlan CalculateSamplePlan(LargeChunkMapCoordinate largeCoordinate, int seed)
	{
		Dictionary<QuadrantIndex, List<SamplePosition>> dictionary = new Dictionary<QuadrantIndex, List<SamplePosition>>();
		List<SamplePosition> list = new List<SamplePosition>();
		for (int i = 0; i < 4; i++)
		{
			QuadrantIndex quadrantIndex = (QuadrantIndex)i;
			SmallChunkMapCoordinate smallChunkByQuadrant = largeCoordinate.GetSmallChunkByQuadrant(i);
			(int, int)[] coordinatesToSample = GenTerraSampler.GetCoordinatesToSample(WatershedsConfigAccess.TERRAIN_SAMPLES_PER_CHUNK, seed, smallChunkByQuadrant);
			List<SamplePosition> list2 = new List<SamplePosition>();
			WorldMapCoordinate worldMapCoordinate = smallChunkByQuadrant.ToWorldCoordinate();
			(int, int)[] array = coordinatesToSample;
			for (int j = 0; j < array.Length; j++)
			{
				(int, int) tuple = array[j];
				int item = tuple.Item1;
				int item2 = tuple.Item2;
				SamplePosition item3 = new SamplePosition(worldMapCoordinate.X + item, worldMapCoordinate.Z + item2, quadrantIndex);
				list2.Add(item3);
				list.Add(item3);
			}
			dictionary[quadrantIndex] = list2;
		}
		List<SamplePosition> selectedForLarge = SelectSpreadOutSamples(list, WatershedsConfigAccess.TERRAIN_SAMPLES_PER_CHUNK, seed);
		return new DualScaleSamplePlan(dictionary, selectedForLarge);
	}

	internal static List<SamplePosition> SelectSpreadOutSamples(List<SamplePosition> all, int count, int seed)
	{
		if (all.Count <= count)
		{
			return all.ToList();
		}
		List<SamplePosition> list = new List<SamplePosition>();
		HashSet<SamplePosition> hashSet = new HashSet<SamplePosition>();
		foreach (SamplePosition item2 in all)
		{
			hashSet.Add(item2);
		}
		HashSet<SamplePosition> hashSet2 = hashSet;
		Random random = new Random(seed);
		SamplePosition item = all[random.Next(all.Count)];
		list.Add(item);
		hashSet2.Remove(item);
		while (list.Count < count && hashSet2.Count > 0)
		{
			SamplePosition? samplePosition = null;
			int num = -1;
			foreach (SamplePosition item3 in hashSet2)
			{
				int num2 = int.MaxValue;
				foreach (SamplePosition item4 in list)
				{
					int val = Math.Abs(item3.WorldX - item4.WorldX) + Math.Abs(item3.WorldZ - item4.WorldZ);
					num2 = Math.Min(num2, val);
				}
				if (num2 > num)
				{
					num = num2;
					samplePosition = item3;
				}
			}
			if (samplePosition.HasValue)
			{
				list.Add(samplePosition.Value);
				hashSet2.Remove(samplePosition.Value);
			}
		}
		return list;
	}
}
