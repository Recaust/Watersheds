using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class ValidationApronGeometry
{
	public static readonly (short Dx, short Dz)[] Offsets = BuildOffsets();

	public static readonly int MaskByteCount = (Offsets.Length + 7) / 8;

	private static (short Dx, short Dz)[] BuildOffsets()
	{
		int validationDependencyRadius = WorkUnitDefinitions.ValidationDependencyRadius;
		List<(short, short)> list = new List<(short, short)>();
		for (int i = -validationDependencyRadius; i <= validationDependencyRadius; i++)
		{
			for (int j = -validationDependencyRadius; j <= validationDependencyRadius; j++)
			{
				if ((i != 0 || j != 0) && ((i != 0 && j != 0) || Math.Abs(i) + Math.Abs(j) != 1) && Math.Abs(i) + Math.Abs(j) <= validationDependencyRadius)
				{
					list.Add(((short)i, (short)j));
				}
			}
		}
		return list.ToArray();
	}

	public static bool GetBit(byte[] mask, int index)
	{
		return (mask[index >> 3] & (1 << (index & 7))) != 0;
	}

	public static void SetBit(byte[] mask, int index)
	{
		mask[index >> 3] |= (byte)(1 << (index & 7));
	}

	public static IEnumerable<ExtendedDependency> PrunedApronDependencies(int chunkX, int chunkZ, ChunkScale scale, int requiredWorkUnit)
	{
		byte[] apronMask = WatershedsMod.Instance?.watershedGeneration?.chunkStorage?.GetCachedReachableApron((X: chunkX, Z: chunkZ), scale);
		_ = apronMask;
		for (int i = 0; i < Offsets.Length; i++)
		{
			if (apronMask == null || GetBit(apronMask, i))
			{
				yield return new ExtendedDependency(chunkX + Offsets[i].Dx, chunkZ + Offsets[i].Dz, requiredWorkUnit);
			}
		}
	}
}
