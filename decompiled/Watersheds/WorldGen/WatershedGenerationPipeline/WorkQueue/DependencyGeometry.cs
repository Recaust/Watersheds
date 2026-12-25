using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class DependencyGeometry
{
	public static IEnumerable<ExtendedDependency> DiamondExcludingSelfAndCardinals(int chunkX, int chunkZ, int radius, int requiredWorkUnit)
	{
		for (int dx = -radius; dx <= radius; dx++)
		{
			int maxDz = radius - Math.Abs(dx);
			for (int dz = -maxDz; dz <= maxDz; dz++)
			{
				if (Math.Abs(dx) + Math.Abs(dz) > 1)
				{
					yield return new ExtendedDependency(chunkX + dx, chunkZ + dz, requiredWorkUnit);
				}
			}
		}
	}
}
