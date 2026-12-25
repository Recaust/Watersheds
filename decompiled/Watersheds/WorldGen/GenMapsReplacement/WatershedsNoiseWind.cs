using System;
using Vintagestory.ServerMods;

namespace Watersheds.WorldGen.GenMapsReplacement;

public class WatershedsNoiseWind(long seed) : NoiseBase(seed)
{
	private readonly long _mapGenSeed = PositionalLcgRng.DeriveMapGenSeed(seed);

	private static readonly int minStrength = 1;

	private static readonly int maxStrength = 20;

	public PolarVector GetWindAt(double xpos, double zpos)
	{
		int num = (int)xpos;
		int num2 = (int)zpos;
		PolarVector leftTop = SampleCorner(num, num2);
		PolarVector rightTop = SampleCorner(num - 1, num2);
		PolarVector leftBottom = SampleCorner(num, num2 - 1);
		PolarVector rightBottom = SampleCorner(num - 1, num2 - 1);
		return BiLerp((float)(xpos - (double)num), (float)(zpos - (double)num2), leftTop, rightTop, leftBottom, rightBottom);
	}

	private PolarVector SampleCorner(int x, int z)
	{
		long num = PositionalLcgRng.ThreadLocalPositionSeed(_mapGenSeed, x, z);
		float angle = (float)((double)PositionalLcgRng.ThreadLocalNextInt(ref num, _mapGenSeed, 360) / 180.0 * Math.PI);
		int num2 = PositionalLcgRng.ThreadLocalNextInt(ref num, _mapGenSeed, maxStrength - minStrength) + minStrength;
		return new PolarVector(angle, num2);
	}

	private static PolarVector BiLerp(float lx, float ly, PolarVector leftTop, PolarVector rightTop, PolarVector leftBottom, PolarVector rightBottom)
	{
		PolarVector polarVector = new PolarVector(lx * leftTop.Angle + (1f - lx) * rightTop.Angle, lx * leftTop.Length + (1f - lx) * rightTop.Length);
		PolarVector polarVector2 = new PolarVector(lx * leftBottom.Angle + (1f - lx) * rightBottom.Angle, lx * leftBottom.Length + (1f - lx) * rightBottom.Length);
		return new PolarVector(ly * polarVector.Angle + (1f - ly) * polarVector2.Angle, ly * polarVector.Length + (1f - ly) * polarVector2.Length);
	}

	private static PolarVector SmoothLerp(float lx, float ly, PolarVector w1, PolarVector w2, PolarVector w3, PolarVector w4)
	{
		float num = SmoothStep(lx);
		float num2 = SmoothStep(ly);
		float num3 = SmoothStep(1f - lx);
		float num4 = SmoothStep(1f - ly);
		PolarVector polarVector = new PolarVector(num * w1.Angle + num3 * w2.Angle, num * w1.Length + num3 * w2.Length);
		PolarVector polarVector2 = new PolarVector(num * w3.Angle + num3 * w4.Angle, num * w3.Length + num3 * w4.Length);
		return new PolarVector(num2 * polarVector.Angle + num4 * polarVector2.Angle, num2 * polarVector.Length + num4 * polarVector2.Length);
	}

	private static float SmoothStep(float x)
	{
		return x * x * (3f - 2f * x);
	}
}
