using System;
using System.Buffers;
using System.Numerics;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public static class StreamLayerCalc
{
	public readonly record struct StampWindow(int X0, int Y0, int Width, int Height, int Stride);

	public sealed class ConsolidatedBrush
	{
		public sealed class Tier
		{
			public int Radius { get; init; }

			public int Size { get; init; }

			public float Spacing { get; init; }

			public ushort[] ProximityPattern { get; init; }

			public float[] KeyBase01 { get; init; }

			public float[] KeyShape01 { get; init; }
		}

		public Tier[] Tiers { get; init; }
	}

	private const ushort BAND2_THRESHOLD = 43690;

	public static void StampConsolidatedSection(Vector2[] points, int pointsStart, int pointsLength, StampWindow window, ConsolidatedBrush brush, ushort positionRatioQuantized, float opacity, ushort pathIndex, ushort[] winnerKeyPixels, ushort[] proximityPixels, ushort[] positionRatioPixels, ushort[] pathIndexPixels)
	{
		ConsolidatedBrush.Tier[] tiers = brush.Tiers;
		foreach (ConsolidatedBrush.Tier tier in tiers)
		{
			int num = tier.Size * tier.Size;
			ushort[] array = ArrayPool<ushort>.Shared.Rent(num);
			try
			{
				for (int j = 0; j < num; j++)
				{
					array[j] = (ushort)((tier.KeyBase01[j] + opacity * tier.KeyShape01[j]) * 65535f);
				}
				float spacing = tier.Spacing;
				int num2 = pointsStart + pointsLength;
				float num3 = 0f;
				for (int k = pointsStart; k < num2 - 1; k++)
				{
					Vector2 value = points[k];
					Vector2 value2 = points[k + 1];
					float num4;
					for (num4 = Vector2.Distance(value, value2); num3 <= num4; num3 += spacing)
					{
						float amount = ((num4 > 0f) ? (num3 / num4) : 0f);
						Vector2 center = Vector2.Lerp(value, value2, amount);
						if (StampIntersectsWindow(center, tier.Radius, window))
						{
							StampBrush(center, tier.Radius, tier.Size, array, tier.ProximityPattern, positionRatioQuantized, window, winnerKeyPixels, proximityPixels, positionRatioPixels, pathIndexPixels, pathIndex);
						}
					}
					num3 -= num4;
				}
				if (pointsLength > 1)
				{
					Vector2 center2 = points[num2 - 1];
					if (StampIntersectsWindow(center2, tier.Radius, window))
					{
						StampBrush(center2, tier.Radius, tier.Size, array, tier.ProximityPattern, positionRatioQuantized, window, winnerKeyPixels, proximityPixels, positionRatioPixels, pathIndexPixels, pathIndex);
					}
				}
			}
			finally
			{
				ArrayPool<ushort>.Shared.Return(array);
			}
		}
	}

	private static bool StampIntersectsWindow(Vector2 center, int radiusPixels, StampWindow window)
	{
		if (center.X + (float)radiusPixels >= (float)window.X0 && center.X - (float)radiusPixels <= (float)(window.X0 + window.Width) && center.Y + (float)radiusPixels >= (float)window.Y0)
		{
			return center.Y - (float)radiusPixels <= (float)(window.Y0 + window.Height);
		}
		return false;
	}

	private static void StampBrush(Vector2 center, int radiusPixels, int brushSize, ushort[] scaledKey, ushort[] proximityPattern, ushort positionRatioQuantized, StampWindow window, ushort[] winnerKeyPixels, ushort[] proximityPixels, ushort[] positionRatioPixels, ushort[] pathIndexPixels, ushort pathIndex)
	{
		float num = center.X - (float)radiusPixels;
		float num2 = center.Y - (float)radiusPixels;
		int num3 = Math.Max(window.X0, (int)MathF.Ceiling(num));
		int num4 = Math.Max(window.Y0, (int)MathF.Ceiling(num2));
		int num5 = (int)((float)num3 - num);
		int num6 = (int)((float)num4 - num2);
		int num7 = Math.Min(window.X0 + window.Width - num3, brushSize - num5);
		int num8 = Math.Min(window.Y0 + window.Height - num4, brushSize - num6);
		for (int i = 0; i < num8; i++)
		{
			int num9 = (num6 + i) * brushSize + num5;
			int num10 = (num4 - window.Y0 + i) * window.Stride + (num3 - window.X0);
			int num11 = 0;
			while (num11 < num7)
			{
				ushort num12 = scaledKey[num9];
				if (num12 > winnerKeyPixels[num10])
				{
					winnerKeyPixels[num10] = num12;
					proximityPixels[num10] = proximityPattern[num9];
					positionRatioPixels[num10] = positionRatioQuantized;
					if (pathIndexPixels != null && num12 > 43690)
					{
						pathIndexPixels[num10] = pathIndex;
					}
				}
				num11++;
				num9++;
				num10++;
			}
		}
	}
}
