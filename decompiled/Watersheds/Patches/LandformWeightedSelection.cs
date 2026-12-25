using System;
using Vintagestory.API.MathTools;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

internal static class LandformWeightedSelection
{
	[ThreadStatic]
	private static double[] ts_variantWeightScratch;

	public static bool IsOutsideClimateRange(LandformVariant variant, int temp, int rain)
	{
		bool flag = rain - GameMath.Clamp(rain, variant.MinRain, variant.MaxRain) != 0;
		bool flag2 = (float)temp - GameMath.Clamp(temp, variant.MinTemp, variant.MaxTemp) != 0f;
		return flag | flag2;
	}

	public static int PickVariantIndex(LandformsWorldProperty landforms, int temp, int rain, in LandformHeightWindowFilter heightFilter, ref long currentSeed, long mapGenSeed, int fallbackParentLandformId = -1)
	{
		int num = landforms.Variants.Length;
		double[] array = ts_variantWeightScratch;
		if (array == null || array.Length < num)
		{
			array = (ts_variantWeightScratch = new double[num]);
		}
		double num2 = 0.0;
		for (int i = 0; i < num; i++)
		{
			LandformVariant landformVariant = landforms.Variants[i];
			double num3 = landformVariant.Weight;
			if (heightFilter.Excludes(i))
			{
				num3 = 0.0;
			}
			if (num3 != 0.0 && landformVariant.UseClimateMap && IsOutsideClimateRange(landformVariant, temp, rain))
			{
				num3 = 0.0;
			}
			array[i] = num3;
			num2 += num3;
		}
		if (num2 <= 0.0)
		{
			bool flag = fallbackParentLandformId >= 0 && fallbackParentLandformId < num;
			return landforms.Variants[flag ? fallbackParentLandformId : 0].index;
		}
		double num4 = num2 * (double)PositionalLcgRng.ThreadLocalNextInt(ref currentSeed, mapGenSeed, 10000) / 10000.0;
		for (int j = 0; j < num; j++)
		{
			num4 -= array[j];
			if (num4 <= 0.0)
			{
				return landforms.Variants[j].index;
			}
		}
		return landforms.Variants[^1].index;
	}

	public static int PickMutationOrParentIndex(LandformsWorldProperty landforms, int parentLandformIndex, int unscaledXpos, int unscaledZpos, int temp, int rain, long mapGenSeed)
	{
		LandformVariant[] mutations = landforms.Variants[parentLandformIndex].Mutations;
		if (mutations == null || mutations.Length == 0)
		{
			return parentLandformIndex;
		}
		long currentSeed = PositionalLcgRng.ThreadLocalPositionSeed(mapGenSeed, unscaledXpos / 2, unscaledZpos / 2);
		float num = (float)PositionalLcgRng.ThreadLocalNextInt(ref currentSeed, mapGenSeed, 101) / 100f;
		foreach (LandformVariant landformVariant in mutations)
		{
			if (!landformVariant.UseClimateMap || !IsOutsideClimateRange(landformVariant, temp, rain))
			{
				num -= landformVariant.Chance;
				if (num <= 0f)
				{
					return landformVariant.index;
				}
			}
		}
		return parentLandformIndex;
	}
}
