using System;
using System.Collections.Generic;
using Watersheds.Config;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class InfluenceGeometry
{
	public static readonly (sbyte Dx, sbyte Dz)[] DiamondOffsets = BuildDiamondOffsets();

	private static (sbyte Dx, sbyte Dz)[] BuildDiamondOffsets()
	{
		int sTREAM_TERRAIN_INFLUENCE_RADIUS = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS;
		List<(sbyte, sbyte)> list = new List<(sbyte, sbyte)>();
		for (int i = -sTREAM_TERRAIN_INFLUENCE_RADIUS; i <= sTREAM_TERRAIN_INFLUENCE_RADIUS; i++)
		{
			int num = sTREAM_TERRAIN_INFLUENCE_RADIUS - Math.Abs(i);
			for (int j = -num; j <= num; j++)
			{
				if (i != 0 || j != 0)
				{
					list.Add(((sbyte)i, (sbyte)j));
				}
			}
		}
		return list.ToArray();
	}
}
