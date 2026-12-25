using System;
using System.Collections.Generic;
using System.Numerics;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;

public sealed class CoastlinePolyline
{
	private readonly Vector2[] points;

	private readonly float[] cumulative;

	public float MaxBackward { get; }

	public IReadOnlyList<Vector2> Points => points;

	private CoastlinePolyline(Vector2[] points, float[] cumulative, float anchorArc)
	{
		this.points = points;
		this.cumulative = cumulative;
		MaxBackward = anchorArc;
	}

	public static CoastlinePolyline Build(Vector2 anchor, IReadOnlyList<Vector2> backward, IReadOnlyList<Vector2> forward)
	{
		int num = backward?.Count ?? 0;
		int num2 = forward?.Count ?? 0;
		int num3 = num + 1 + num2;
		if (num3 < 2)
		{
			return null;
		}
		Vector2[] array = new Vector2[num3];
		int num4 = 0;
		for (int num5 = num - 1; num5 >= 0; num5--)
		{
			array[num4++] = backward[num5];
		}
		int num6 = num4;
		array[num4++] = anchor;
		for (int i = 0; i < num2; i++)
		{
			array[num4++] = forward[i];
		}
		float[] array2 = new float[num3];
		array2[0] = 0f;
		for (int j = 1; j < num3; j++)
		{
			array2[j] = array2[j - 1] + Vector2.Distance(array[j - 1], array[j]);
		}
		if (array2[^1] < 0.0001f)
		{
			return null;
		}
		return new CoastlinePolyline(array, array2, array2[num6]);
	}

	public Vector2 PositionAt(float signedArc, out Vector2 tangent)
	{
		float num = Math.Clamp(MaxBackward + signedArc, 0f, cumulative[^1]);
		int num2 = FindSegment(num);
		float num3 = cumulative[num2 + 1] - cumulative[num2];
		float amount = ((num3 > 1E-06f) ? ((num - cumulative[num2]) / num3) : 0f);
		Vector2 vector = points[num2];
		Vector2 vector2 = points[num2 + 1];
		tangent = ((num3 > 1E-06f) ? Vector2.Normalize(vector2 - vector) : Vector2.UnitX);
		return Vector2.Lerp(vector, vector2, amount);
	}

	public float ProjectToArcLength(Vector2 p, out Vector2 onCoast, out Vector2 tangent)
	{
		float num = float.MaxValue;
		float num2 = MaxBackward;
		onCoast = points[0];
		tangent = Vector2.UnitX;
		for (int i = 0; i < points.Length - 1; i++)
		{
			Vector2 vector = points[i];
			Vector2 vector2 = points[i + 1];
			Vector2 vector3 = vector2 - vector;
			float num3 = vector3.LengthSquared();
			float num4 = ((num3 > 1E-06f) ? Math.Clamp(Vector2.Dot(p - vector, vector3) / num3, 0f, 1f) : 0f);
			Vector2 vector4 = vector + vector3 * num4;
			float num5 = Vector2.DistanceSquared(p, vector4);
			if (num5 < num)
			{
				num = num5;
				num2 = cumulative[i] + num4 * (cumulative[i + 1] - cumulative[i]);
				onCoast = vector4;
				tangent = ((num3 > 1E-06f) ? Vector2.Normalize(vector3) : Vector2.UnitX);
			}
		}
		return num2 - MaxBackward;
	}

	private int FindSegment(float target)
	{
		for (int i = 0; i < cumulative.Length - 1; i++)
		{
			if (target <= cumulative[i + 1])
			{
				return i;
			}
		}
		return cumulative.Length - 2;
	}
}
