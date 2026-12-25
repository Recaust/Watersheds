using System;

namespace Watersheds.WorldGen.Terrain.Erosion;

public static class ErosionStripeGenerator
{
	public readonly record struct StripeResult(float CosineHeight, float SineSlopeX, float SineSlopeZ, float GullySlopeX, float GullySlopeZ);

	private const float TWO_PI = (float)Math.PI * 2f;

	private const float GAUSSIAN_DECAY = 2f;

	private const float NORMALIZATION_THRESHOLD = 0.5f;

	private const float NORMALIZATION_SCALE = 2f;

	public static StripeResult Evaluate(float positionX, float positionZ, float flowDirectionX, float flowDirectionZ, float phaseScale = 1f)
	{
		int num = (int)MathF.Floor(positionX);
		int num2 = (int)MathF.Floor(positionZ);
		float num3 = positionX - (float)num;
		float num4 = positionZ - (float)num2;
		float num5 = 0f;
		float num6 = 0f;
		float num7 = 0f;
		float num8 = 0f;
		float num9 = 0f;
		float num10 = 0f;
		for (int i = -2; i <= 1; i++)
		{
			for (int j = -2; j <= 1; j++)
			{
				int cellX = num - i;
				int cellZ = num2 - j;
				(float x, float z) tuple = Hash2D(cellX, cellZ);
				float item = tuple.x;
				float item2 = tuple.z;
				item *= 0.5f;
				item2 *= 0.5f;
				float num11 = num3 + (float)i - item;
				float num12 = num4 + (float)j - item2;
				float num13 = num11 * num11 + num12 * num12;
				float num14 = MathF.Exp((0f - num13) * 2f);
				num10 += num14;
				float num15 = (num11 * flowDirectionX + num12 * flowDirectionZ) * phaseScale;
				float num16 = MathF.Cos(num15 * ((float)Math.PI * 2f));
				float num17 = 0f - MathF.Sin(num15 * ((float)Math.PI * 2f));
				float num18 = num17 * flowDirectionX;
				float num19 = num17 * flowDirectionZ;
				float num20 = MathF.Sign(num17);
				float num21 = num20 * flowDirectionX;
				float num22 = num20 * flowDirectionZ;
				num5 += num16 * num14;
				num6 += num18 * num14;
				num7 += num19 * num14;
				num8 += num21 * num14;
				num9 += num22 * num14;
			}
		}
		float num23 = 1f / num10;
		num5 *= num23;
		num6 *= num23;
		num7 *= num23;
		num8 *= num23;
		num9 *= num23;
		(float cosine, float slopeX, float slopeZ) tuple2 = NormalizeCirclePoint(num5, num6, num7);
		num5 = tuple2.cosine;
		num6 = tuple2.slopeX;
		num7 = tuple2.slopeZ;
		(float cosine, float slopeX, float slopeZ) tuple3 = NormalizeCirclePoint(num5, num8, num9);
		num8 = tuple3.slopeX;
		num9 = tuple3.slopeZ;
		return new StripeResult(num5, num6, num7, num8, num9);
	}

	private static (float cosine, float slopeX, float slopeZ) NormalizeCirclePoint(float cosine, float slopeX, float slopeZ)
	{
		float num = MathF.Sqrt(slopeX * slopeX + slopeZ * slopeZ);
		float num2 = MathF.Sqrt(cosine * cosine + num * num);
		if (num2 < 0.0001f)
		{
			return (cosine: 0f, slopeX: 0f, slopeZ: 0f);
		}
		float num3 = MathF.Max(0f, (num2 - 0.5f) * 2f);
		float num4 = num3 / num2;
		return (cosine: cosine * num4, slopeX: slopeX * num4, slopeZ: slopeZ * num4);
	}

	public static (float x, float z) Hash2D(int cellX, int cellZ)
	{
		uint num = (uint)(cellX * -1640531535);
		num ^= (uint)(cellZ * -2048144789);
		num ^= num >> 16;
		num *= 3266489909u;
		num ^= num >> 13;
		uint num2 = num;
		uint num3 = num * 668265261;
		num3 ^= num3 >> 15;
		float item = -1f + 2f * ((float)(num2 & 0xFFFF) / 65535f);
		float item2 = -1f + 2f * ((float)(num3 & 0xFFFF) / 65535f);
		return (x: item, z: item2);
	}
}
