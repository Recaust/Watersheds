using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Terrain;

public static class TerrainRoughnessCalculator
{
	private const int MIN_SAMPLES_FOR_PLANE = 3;

	private const double SINGULARITY_THRESHOLD = 1E-10;

	public static float CalculateRoughnessRMSE(MapCoordinate[] worldCoordinates, int[] heights)
	{
		if (worldCoordinates == null || heights == null)
		{
			return 0f;
		}
		if (worldCoordinates.Length != heights.Length)
		{
			throw new ArgumentException("Coordinate and height arrays must have the same length");
		}
		int num = worldCoordinates.Length;
		if (num < 3)
		{
			return 0f;
		}
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 0; i < num; i++)
		{
			num2 += (double)worldCoordinates[i].X;
			num3 += (double)worldCoordinates[i].Z;
			num4 += (double)heights[i];
		}
		double num5 = num2 / (double)num;
		double num6 = num3 / (double)num;
		double num7 = num4 / (double)num;
		double num8 = 0.0;
		double num9 = 0.0;
		double num10 = 0.0;
		double num11 = 0.0;
		double num12 = 0.0;
		for (int j = 0; j < num; j++)
		{
			double num13 = (double)worldCoordinates[j].X - num5;
			double num14 = (double)worldCoordinates[j].Z - num6;
			double num15 = (double)heights[j] - num7;
			num8 += num13 * num13;
			num9 += num14 * num14;
			num10 += num13 * num14;
			num11 += num13 * num15;
			num12 += num14 * num15;
		}
		double num16 = num8 * num9 - num10 * num10;
		if (Math.Abs(num16) < 1E-10)
		{
			return CalculateFallbackRoughness(heights, num7, num);
		}
		double num17 = (num9 * num11 - num10 * num12) / num16;
		double num18 = (num8 * num12 - num10 * num11) / num16;
		double num19 = 0.0;
		for (int k = 0; k < num; k++)
		{
			double num20 = (double)worldCoordinates[k].X - num5;
			double num21 = (double)worldCoordinates[k].Z - num6;
			double num22 = (double)heights[k] - num7;
			double num23 = num17 * num20 + num18 * num21;
			double num24 = num22 - num23;
			num19 += num24 * num24;
		}
		double num25 = Math.Sqrt(num19 / (double)num);
		return (float)num25;
	}

	public static float CalculateRoughnessRMSE(Dictionary<MapCoordinate, int> heightSamples)
	{
		if (heightSamples == null || heightSamples.Count < 3)
		{
			return 0f;
		}
		int count = heightSamples.Count;
		MapCoordinate[] array = new MapCoordinate[count];
		int[] array2 = new int[count];
		int num = 0;
		foreach (KeyValuePair<MapCoordinate, int> heightSample in heightSamples)
		{
			array[num] = heightSample.Key;
			array2[num] = heightSample.Value;
			num++;
		}
		return CalculateRoughnessRMSE(array, array2);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static float CalculateFallbackRoughness(int[] heights, double hMean, int n)
	{
		double num = 0.0;
		for (int i = 0; i < n; i++)
		{
			double num2 = (double)heights[i] - hMean;
			num += num2 * num2;
		}
		return (float)Math.Sqrt(num / (double)n);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsTerrainTooRough(float roughnessRMSE, float threshold)
	{
		return roughnessRMSE >= threshold;
	}
}
