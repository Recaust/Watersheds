using System;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(LakeBedLayerProperties), "GetSuitable")]
public class LakeBedLayerPropertiesGetSuitablePatch
{
	private const float MuddyGravelMaxYRel = 0.5f;

	private const int TransitionSizeAtMaxY = 20;

	private const double TransitionCurvePower = 7.0;

	private const string MuddyGravelPath = "muddygravel";

	public static bool Prefix(LakeBedLayerProperties __instance, float temp, float rainRel, float yRel, LCGRandom rand, int rockBlockId, ref int __result)
	{
		LakeBedBlockCodeByMin[] array = __instance?.BlockCodeByMin;
		if (array == null || array.Length == 0)
		{
			return true;
		}
		foreach (LakeBedBlockCodeByMin lakeBedBlockCodeByMin in array)
		{
			float num = rand.NextFloat();
			if (IsMuddyGravel(lakeBedBlockCodeByMin) ? IsElevationFadedMuddyGravelSuitable(lakeBedBlockCodeByMin, temp, rainRel, yRel, num) : lakeBedBlockCodeByMin.Suitable(temp, rainRel, yRel, num))
			{
				__result = lakeBedBlockCodeByMin.GetBlockForMotherRock(rockBlockId);
				return false;
			}
		}
		__result = 0;
		return false;
	}

	private static bool IsMuddyGravel(LakeBedBlockCodeByMin entry)
	{
		AssetLocation blockCode = entry.BlockCode;
		if ((object)blockCode == null)
		{
			return false;
		}
		return blockCode.Path?.Contains("muddygravel") == true;
	}

	private static bool IsElevationFadedMuddyGravelSuitable(LakeBedBlockCodeByMin entry, float temp, float rainRel, float yRel, float roll)
	{
		float num = Math.Min(entry.MaxY, 0.5f);
		if (rainRel < entry.MinRain || rainRel > entry.MaxRain || yRel < entry.MinY || yRel > num)
		{
			return false;
		}
		int num2 = TransitionSizeForElevation(yRel);
		float num3 = entry.MinTemp - temp + (float)num2;
		return num3 <= roll * (float)num2;
	}

	private static int TransitionSizeForElevation(float yRel)
	{
		float num = Math.Min(yRel / 0.5f, 1f);
		float num2 = (float)Math.Pow(num, 7.0);
		return (int)(num2 * 20f);
	}
}
