using System;
using System.Numerics;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;

public static class MeanderingMath
{
	public static Vector2 CalculateTangent(Vector2[] points, int index, int lookAroundDistance)
	{
		return CalculateTangent(points, points.Length, index, lookAroundDistance);
	}

	public static Vector2 CalculateTangent(Vector2[] points, int pointsLength, int index, int lookAroundDistance)
	{
		lookAroundDistance = Math.Max(1, lookAroundDistance);
		if (index > 0 && index < pointsLength - 1)
		{
			if (lookAroundDistance == 1)
			{
				Vector2 vector = points[index + 1] - points[index - 1];
				return SafeNormalize(vector);
			}
			Vector2 zero = Vector2.Zero;
			int num = 0;
			for (int i = 1; i <= lookAroundDistance; i++)
			{
				int num2 = Math.Max(0, index - i);
				int num3 = Math.Min(pointsLength - 1, index + i);
				if (num2 != num3)
				{
					zero += points[num3] - points[num2];
					num++;
				}
			}
			if (num > 0 && zero.LengthSquared() > 0.0001f)
			{
				return SafeNormalize(zero);
			}
			Vector2 vector2 = points[index + 1] - points[index - 1];
			return SafeNormalize(vector2);
		}
		if (index == 0 && pointsLength > 1)
		{
			int num4 = Math.Min(pointsLength - 1, lookAroundDistance);
			Vector2 vector3 = points[num4] - points[0];
			return SafeNormalize(vector3);
		}
		if (index == pointsLength - 1 && pointsLength > 1)
		{
			int num5 = Math.Max(0, pointsLength - 1 - lookAroundDistance);
			Vector2 vector4 = points[index] - points[num5];
			return SafeNormalize(vector4);
		}
		return Vector2.UnitX;
	}

	private static Vector2 SafeNormalize(Vector2 vector)
	{
		float num = vector.LengthSquared();
		if (!float.IsFinite(num) || num < 1E-12f)
		{
			return Vector2.UnitX;
		}
		return vector / MathF.Sqrt(num);
	}

	public static Vector2 CalculateBitangent(Vector2 tangent)
	{
		return new Vector2(0f - tangent.Y, tangent.X);
	}

	public static float CreateCurvatureForPoint(Vector2[] points, int pointIndex, int lookAroundDistance)
	{
		return CreateCurvatureForPoint(points, points.Length, pointIndex, lookAroundDistance);
	}

	public static float CreateCurvatureForPoint(Vector2[] points, int pointsLength, int pointIndex, int lookAroundDistance)
	{
		if (pointsLength < 3 || pointIndex < 1 || pointIndex >= pointsLength - 1)
		{
			return 0f;
		}
		lookAroundDistance = Math.Max(1, lookAroundDistance);
		int num = Math.Max(0, pointIndex - lookAroundDistance);
		int num2 = Math.Min(pointsLength - 1, pointIndex + lookAroundDistance);
		Vector2 vector = CalculateTangent(points, pointsLength, num, 1);
		Vector2 vector2 = CalculateTangent(points, pointsLength, num2, 1);
		float num3 = 0f;
		for (int i = num; i < num2; i++)
		{
			num3 += Vector2.Distance(points[i], points[i + 1]);
		}
		if (num3 < 0.0001f)
		{
			return 0f;
		}
		Vector2 vector3 = vector2 - vector;
		float num4 = vector3.Length() / num3;
		Vector2 vector4 = CalculateTangent(points, pointsLength, pointIndex, 1);
		float num5 = vector4.X * vector3.Y - vector4.Y * vector3.X;
		if (!(num5 >= 0f))
		{
			return 0f - num4;
		}
		return num4;
	}

	public static void BuildTurnAnglePrefix(Vector2[] points, int length, float[] output)
	{
		if (points == null || output == null || length <= 0)
		{
			return;
		}
		output[0] = 0f;
		if (length < 3)
		{
			for (int i = 1; i < length; i++)
			{
				output[i] = 0f;
			}
			return;
		}
		Vector2 value = SafeNormalize(points[1] - points[0]);
		float num = 0f;
		for (int j = 1; j < length - 1; j++)
		{
			Vector2 vector = SafeNormalize(points[j + 1] - points[j]);
			float y = value.X * vector.Y - value.Y * vector.X;
			float x = Vector2.Dot(value, vector);
			num = (output[j] = num + MathF.Atan2(y, x));
			value = vector;
		}
		output[length - 1] = num;
	}

	public static int ResamplePointsIntoBuffer(Vector2[] points, int pointsLength, Vector2[] outputBuffer, float targetSpacing)
	{
		if (pointsLength < 2)
		{
			Array.Copy(points, outputBuffer, pointsLength);
			return pointsLength;
		}
		int num = 0;
		outputBuffer[num++] = points[0];
		float num2 = 0f;
		for (int i = 1; i < pointsLength; i++)
		{
			Vector2 value = outputBuffer[num - 1];
			Vector2 value2 = points[i];
			float num3 = Vector2.Distance(value, value2);
			num2 += num3;
			while (num2 >= targetSpacing && float.IsFinite(num2) && num < outputBuffer.Length - 1)
			{
				float num4 = num2 - targetSpacing;
				float amount = ((num3 > 0.0001f) ? (1f - num4 / num3) : 0f);
				Vector2 vector = Vector2.Lerp(value, value2, amount);
				outputBuffer[num++] = vector;
				value = vector;
				num3 = num4;
				num2 = num4;
			}
		}
		if (num < outputBuffer.Length && Vector2.Distance(outputBuffer[num - 1], points[pointsLength - 1]) > 0.01f)
		{
			outputBuffer[num++] = points[pointsLength - 1];
		}
		return num;
	}

	public static float DeriveOmegaFromSinuosity(float sinuosity)
	{
		float val = (sinuosity - 1.07f) / 0.48f;
		return Math.Max(0f, val);
	}
}
