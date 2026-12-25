using System;
using System.Numerics;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public static class BezierCurveUtility
{
	public static Vector2[] ComputeCurve<TCoordinate>(StreamChunkSection<TCoordinate>[] chunkPoints, int numPoints) where TCoordinate : IChunkCoordinate
	{
		if (chunkPoints == null || chunkPoints.Length == 0)
		{
			return Array.Empty<Vector2>();
		}
		Vector2[] array = ExtractControlPoints(chunkPoints);
		if (array.Length < 2)
		{
			return array;
		}
		Vector2[] array2 = new Vector2[numPoints];
		Vector2[] scratch = new Vector2[array.Length];
		for (int i = 0; i < numPoints; i++)
		{
			float t = (float)i / (float)(numPoints - 1);
			array2[i] = DeCasteljau(array, scratch, t);
		}
		return array2;
	}

	public static Vector2 CalculateBezierPoint<TCoordinate>(StreamChunkSection<TCoordinate>[] chunkPoints, float progressThroughCurve) where TCoordinate : IChunkCoordinate
	{
		Vector2[] array = ExtractControlPoints(chunkPoints);
		return DeCasteljau(array, new Vector2[array.Length], progressThroughCurve);
	}

	private static Vector2[] ExtractControlPoints<TCoordinate>(StreamChunkSection<TCoordinate>[] chunkPoints) where TCoordinate : IChunkCoordinate
	{
		Vector2[] array = new Vector2[chunkPoints.Length];
		for (int i = 0; i < chunkPoints.Length; i++)
		{
			PixelMapCoordinate value = chunkPoints[i].streamMapCoordinate.Value;
			array[i] = new Vector2(value.X, value.Z);
		}
		return array;
	}

	private static Vector2 DeCasteljau(Vector2[] controlPoints, Vector2[] scratch, float t)
	{
		int num = controlPoints.Length;
		Array.Copy(controlPoints, scratch, num);
		for (int i = 1; i < num; i++)
		{
			for (int j = 0; j < num - i; j++)
			{
				scratch[j] = Vector2.Lerp(scratch[j], scratch[j + 1], t);
			}
		}
		return scratch[0];
	}
}
