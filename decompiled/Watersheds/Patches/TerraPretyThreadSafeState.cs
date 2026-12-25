using System;
using System.Runtime.CompilerServices;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

public static class TerraPretyThreadSafeState
{
	[ThreadStatic]
	public static int[] HeightMapValues;

	[ThreadStatic]
	public static int[] MountainRangeMapValues;

	[ThreadStatic]
	public static int[] UpliftMapValues;

	[ThreadStatic]
	public static int XPos;

	[ThreadStatic]
	public static int ZPos;

	[ThreadStatic]
	public static int XSize;

	[ThreadStatic]
	public static int ZSize;

	[ThreadStatic]
	public static object ThreadLocalNoiseLandforms;

	public static volatile object SharedNoiseLandforms;

	public static volatile bool IsComparisonThresholdAvailable;

	public static Func<object, int, int, float, float> GetComparisonThresholdDelegate;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float GetOceanicityComparisonThreshold(int worldX, int worldZ, float oceanicity)
	{
		if (!IsComparisonThresholdAvailable)
		{
			return 1f;
		}
		object obj = ThreadLocalNoiseLandforms ?? SharedNoiseLandforms;
		if (obj == null)
		{
			return 1f;
		}
		return GetComparisonThresholdDelegate(obj, worldX, worldZ, oceanicity);
	}

	public static void SaveNextHeightmapValue(double height)
	{
		int[] heightMapValues = HeightMapValues;
		if (heightMapValues != null)
		{
			int num = ZPos * XSize + XPos;
			if (num >= 0 && num < heightMapValues.Length)
			{
				heightMapValues[num] = (int)(height * 10000.0);
			}
			AdvanceHeightmapCursor();
		}
	}

	public static void SaveNextHeightmapValue(double height, double mountainRangeOpacity)
	{
		SaveNextHeightmapValue(height, mountainRangeOpacity, 0);
	}

	public static void SaveNextHeightmapValue(double height, double mountainRangeOpacity, int upliftAmount)
	{
		int[] heightMapValues = HeightMapValues;
		if (heightMapValues == null)
		{
			return;
		}
		int num = ZPos * XSize + XPos;
		if (num >= 0 && num < heightMapValues.Length)
		{
			heightMapValues[num] = (int)(height * 10000.0);
			int[] mountainRangeMapValues = MountainRangeMapValues;
			if (mountainRangeMapValues != null && num < mountainRangeMapValues.Length)
			{
				mountainRangeMapValues[num] = (int)(GameMath.Clamp(mountainRangeOpacity, 0.0, 1.0) * 255.0);
			}
			int[] upliftMapValues = UpliftMapValues;
			if (upliftMapValues != null && num < upliftMapValues.Length)
			{
				upliftMapValues[num] = upliftAmount;
			}
		}
		AdvanceHeightmapCursor();
	}

	private static void AdvanceHeightmapCursor()
	{
		int num = ZPos + 1;
		if (num >= ZSize)
		{
			num = 0;
			XPos++;
		}
		ZPos = num;
	}

	public static IntDataMap2D CopyToLandformRegionMap(int[] source, ICoreServerAPI sapi)
	{
		int landformMapPadding = TerraGenConfig.landformMapPadding;
		int num = sapi.WorldManager.RegionSize / TerraGenConfig.landformMapScale;
		int[] array = new int[source.Length];
		source.CopyTo(array, 0);
		return new IntDataMap2D
		{
			Data = array,
			Size = num + 2 * landformMapPadding,
			TopLeftPadding = landformMapPadding,
			BottomRightPadding = landformMapPadding
		};
	}

	public static void Reset()
	{
		HeightMapValues = null;
		MountainRangeMapValues = null;
		UpliftMapValues = null;
		XPos = 0;
		ZPos = 0;
		XSize = 0;
		ZSize = 0;
		ThreadLocalNoiseLandforms = null;
		SharedNoiseLandforms = null;
	}
}
