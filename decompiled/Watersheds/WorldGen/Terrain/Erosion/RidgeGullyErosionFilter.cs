using System;
using Watersheds.Config;

namespace Watersheds.WorldGen.Terrain.Erosion;

public static class RidgeGullyErosionFilter
{
	public readonly record struct ErosionResult(float RidgeMap, float AbsoluteHeight);

	public static ErosionResult Evaluate(float worldX, float worldZ, float height, float valleyAltitude, float peakAltitude, float pretendSlopeX, float pretendSlopeZ)
	{
		float num = CalculateFadeTarget(height, valleyAltitude, peakAltitude);
		float num2 = pretendSlopeZ;
		float num3 = 0f - pretendSlopeX;
		float num4 = MathF.Sqrt(num2 * num2 + num3 * num3);
		if (num4 < 0.15f)
		{
			float num5 = num4 / 0.15f;
			num2 = num2 * num5 + 0.3f * (1f - num5);
			num3 = num3 * num5 + -0.3f * (1f - num5);
		}
		float num6 = MathF.Sqrt(pretendSlopeX * pretendSlopeX + pretendSlopeZ * pretendSlopeZ);
		float t = Math.Clamp(num6 / WatershedsConfigAccess.FULL_EROSION_WAVE_FREQUENCY_AT_THIS_STEEPNESS, 0f, 1f);
		float b = Lerp(WatershedsConfigAccess.EROSION_WAVE_MIN_FREQUENCY, 1f, t);
		b = Lerp(1f, b, WatershedsConfigAccess.STEEPNESS_EFFECT_ON_EROSION_WAVE_FREQUENCY);
		float num7 = 1f - Math.Clamp(num6 / WatershedsConfigAccess.GULLY_FADE_SLOPE_THRESHOLD, 0f, 1f);
		num = Math.Clamp(num + num7 * WatershedsConfigAccess.GULLY_FADE_ON_FLAT_SLOPES, -1f, 1f);
		float num8 = WatershedsConfigAccess.STEEP_SLOPE_FADE_END - WatershedsConfigAccess.STEEP_SLOPE_FADE_START;
		float num9 = ((!(num8 > 0.001f)) ? ((num6 <= WatershedsConfigAccess.STEEP_SLOPE_FADE_START) ? 1f : 0f) : (1f - Math.Clamp((num6 - WatershedsConfigAccess.STEEP_SLOPE_FADE_START) / num8, 0f, 1f)));
		float num10 = Lerp(WatershedsConfigAccess.EROSION_GULLY_ROUNDING, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, Math.Clamp(num + 0.5f, 0f, 1f)) * WatershedsConfigAccess.EROSION_BOUNDARY_ROUNDING_INITIAL_OCTAVE;
		float t2 = EaseOut(EaseIn(num6 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE, num10 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE)) * num9;
		float num11 = EaseOut(num6 * WatershedsConfigAccess.RIDGE_MAP_SENSITIVITY_INITIAL_OCTAVE) * num9;
		float num12 = 0f;
		float num13 = 0f;
		float num14 = num;
		float num15 = 1f;
		float num16 = WatershedsConfigAccess.EROSION_CELL_FREQUENCY;
		float num17 = 1f;
		for (int i = 0; i < WatershedsConfigAccess.EROSION_OCTAVE_COUNT; i++)
		{
			float num18 = num2 + num13 * WatershedsConfigAccess.EROSION_BRANCH_STRENGTH;
			float num19 = num3 + (0f - num12) * WatershedsConfigAccess.EROSION_BRANCH_STRENGTH;
			float num20 = MathF.Sqrt(num18 * num18 + num19 * num19);
			if (num20 > 0.001f)
			{
				num18 /= num20;
				num19 /= num20;
			}
			float positionX = worldX * num16;
			float positionZ = worldZ * num16;
			ErosionStripeGenerator.StripeResult stripeResult = ErosionStripeGenerator.Evaluate(positionX, positionZ, num18, num19, b);
			float cosineHeight = stripeResult.CosineHeight;
			float b2 = ApplyRounding(cosineHeight, num, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, WatershedsConfigAccess.EROSION_GULLY_ROUNDING);
			float num21 = Lerp(num, b2, t2);
			num12 = stripeResult.GullySlopeX;
			num13 = stripeResult.GullySlopeZ;
			num = num21;
			float num22 = MathF.Sqrt(stripeResult.SineSlopeX * stripeResult.SineSlopeX + stripeResult.SineSlopeZ * stripeResult.SineSlopeZ);
			float num23 = Lerp(WatershedsConfigAccess.EROSION_GULLY_ROUNDING, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, Math.Clamp(stripeResult.CosineHeight + 0.5f, 0f, 1f)) * num15;
			float num24 = EaseOut(EaseIn(num22 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_SUCCESSIVE_OCTAVES, num23 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_SUCCESSIVE_OCTAVES));
			t2 = PowInv(t2, WatershedsConfigAccess.EROSION_DETAIL) * num24;
			num14 = Lerp(num14, stripeResult.CosineHeight, num11);
			float num25 = EaseOut(num22 * WatershedsConfigAccess.RIDGE_MAP_SENSITIVITY_SUCCESSIVE_OCTAVES);
			num11 *= num25;
			num15 *= WatershedsConfigAccess.EROSION_BOUNDARY_ROUNDING_SUCCESSIVE_OCTAVES;
			num16 *= 1f / WatershedsConfigAccess.EROSION_LACUNARITY;
			num17 *= WatershedsConfigAccess.EROSION_LACUNARITY;
		}
		float ridgeMap = num14 * (1f - num11);
		float absoluteHeight = valleyAltitude + (num + 1f) * 0.5f * (peakAltitude - valleyAltitude);
		return new ErosionResult(ridgeMap, absoluteHeight);
	}

	private static float ApplyRounding(float rawHeight, float fadeTarget, float ridgeRounding, float gullyRounding)
	{
		if (ridgeRounding <= 0f && gullyRounding <= 0f)
		{
			return rawHeight;
		}
		float t = Math.Clamp((fadeTarget + 1f) * 0.5f, 0f, 1f);
		float num = Lerp(gullyRounding, ridgeRounding, t);
		if (num <= 0f)
		{
			return rawHeight;
		}
		if (rawHeight > 0f)
		{
			float num2 = Math.Clamp(rawHeight, 0f, 1f);
			float num3 = 1f - MathF.Pow(1f - num2, 1f + num * 4f);
			rawHeight = num3;
		}
		else
		{
			float num4 = Math.Clamp(0f - rawHeight, 0f, 1f);
			float num5 = 1f - MathF.Pow(1f - num4, 1f + num * 4f);
			rawHeight = 0f - num5;
		}
		return rawHeight;
	}

	private static float PowInv(float t, float power)
	{
		float num = Math.Clamp(t, 0f, 1f);
		return 1f - MathF.Pow(1f - num, power);
	}

	private static float EaseOut(float t)
	{
		float num = 1f - Math.Clamp(t, 0f, 1f);
		return 1f - num * num;
	}

	private static float EaseIn(float t, float smoothing)
	{
		if (smoothing <= 0f || t >= smoothing)
		{
			return t - 0.5f * smoothing;
		}
		return 0.5f * t * t / smoothing;
	}

	private static float CalculateFadeTarget(float height, float valleyAltitude, float peakAltitude)
	{
		float num = peakAltitude - valleyAltitude;
		if (num <= 0.001f)
		{
			return 0f;
		}
		float num2 = Math.Clamp((height - valleyAltitude) / num, 0f, 1f);
		float num3 = num2 * num2 * (3f - 2f * num2);
		return num3 * 2f - 1f;
	}

	public static ErosionDiagnostics EvaluateWithDiagnostics(float worldX, float worldZ, float height, float valleyAltitude, float peakAltitude, float pretendSlopeX, float pretendSlopeZ)
	{
		float num = CalculateFadeTarget(height, valleyAltitude, peakAltitude);
		float num2 = num;
		float num3 = pretendSlopeZ;
		float num4 = 0f - pretendSlopeX;
		float num5 = MathF.Sqrt(num3 * num3 + num4 * num4);
		if (num5 < 0.15f)
		{
			float num6 = num5 / 0.15f;
			num3 = num3 * num6 + 0.3f * (1f - num6);
			num4 = num4 * num6 + -0.3f * (1f - num6);
		}
		float num7 = MathF.Sqrt(pretendSlopeX * pretendSlopeX + pretendSlopeZ * pretendSlopeZ);
		float t = Math.Clamp(num7 / WatershedsConfigAccess.FULL_EROSION_WAVE_FREQUENCY_AT_THIS_STEEPNESS, 0f, 1f);
		float b = Lerp(WatershedsConfigAccess.EROSION_WAVE_MIN_FREQUENCY, 1f, t);
		b = Lerp(1f, b, WatershedsConfigAccess.STEEPNESS_EFFECT_ON_EROSION_WAVE_FREQUENCY);
		float num8 = 1f - Math.Clamp(num7 / WatershedsConfigAccess.GULLY_FADE_SLOPE_THRESHOLD, 0f, 1f);
		num = Math.Clamp(num + num8 * WatershedsConfigAccess.GULLY_FADE_ON_FLAT_SLOPES, -1f, 1f);
		float num9 = WatershedsConfigAccess.STEEP_SLOPE_FADE_END - WatershedsConfigAccess.STEEP_SLOPE_FADE_START;
		float num10 = ((!(num9 > 0.001f)) ? ((num7 <= WatershedsConfigAccess.STEEP_SLOPE_FADE_START) ? 1f : 0f) : (1f - Math.Clamp((num7 - WatershedsConfigAccess.STEEP_SLOPE_FADE_START) / num9, 0f, 1f)));
		float num11 = Lerp(WatershedsConfigAccess.EROSION_GULLY_ROUNDING, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, Math.Clamp(num + 0.5f, 0f, 1f)) * WatershedsConfigAccess.EROSION_BOUNDARY_ROUNDING_INITIAL_OCTAVE;
		float num12 = EaseOut(EaseIn(num7 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE, num11 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE)) * num10;
		float num13 = EaseOut(num7 * WatershedsConfigAccess.RIDGE_MAP_SENSITIVITY_INITIAL_OCTAVE) * num10;
		float num14 = 0f;
		float num15 = 0f;
		float num16 = num;
		float num17 = 1f;
		float num18 = WatershedsConfigAccess.EROSION_CELL_FREQUENCY;
		float num19 = 1f;
		OctaveDiagnostic[] array = new OctaveDiagnostic[WatershedsConfigAccess.EROSION_OCTAVE_COUNT];
		for (int i = 0; i < WatershedsConfigAccess.EROSION_OCTAVE_COUNT; i++)
		{
			float num20 = num3 + num15 * WatershedsConfigAccess.EROSION_BRANCH_STRENGTH;
			float num21 = num4 + (0f - num14) * WatershedsConfigAccess.EROSION_BRANCH_STRENGTH;
			float num22 = MathF.Sqrt(num20 * num20 + num21 * num21);
			if (num22 > 0.001f)
			{
				num20 /= num22;
				num21 /= num22;
			}
			float num23 = worldX * num18;
			float num24 = worldZ * num18;
			ErosionStripeGenerator.StripeResult stripeResult = ErosionStripeGenerator.Evaluate(num23, num24, num20, num21, b);
			float cosineHeight = stripeResult.CosineHeight;
			float num25 = ApplyRounding(cosineHeight, num, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, WatershedsConfigAccess.EROSION_GULLY_ROUNDING);
			float num26 = Lerp(num, num25, num12);
			float num27 = MathF.Sqrt(stripeResult.SineSlopeX * stripeResult.SineSlopeX + stripeResult.SineSlopeZ * stripeResult.SineSlopeZ);
			float num28 = Lerp(WatershedsConfigAccess.EROSION_GULLY_ROUNDING, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, Math.Clamp(stripeResult.CosineHeight + 0.5f, 0f, 1f)) * num17;
			float num29 = EaseOut(EaseIn(num27 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_SUCCESSIVE_OCTAVES, num28 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_SUCCESSIVE_OCTAVES));
			float num30 = PowInv(num12, WatershedsConfigAccess.EROSION_DETAIL);
			float num31 = num30 * num29;
			float num32 = EaseOut(num27 * WatershedsConfigAccess.RIDGE_MAP_SENSITIVITY_SUCCESSIVE_OCTAVES);
			array[i] = new OctaveDiagnostic(i, num18, num19, num23, num24, num20, num21, num22, stripeResult.CosineHeight, stripeResult.SineSlopeX, stripeResult.SineSlopeZ, stripeResult.GullySlopeX, stripeResult.GullySlopeZ, cosineHeight, num25, num, num12, num26, num27, num29, num30, num31, num13, num32);
			num14 = stripeResult.GullySlopeX;
			num15 = stripeResult.GullySlopeZ;
			num = num26;
			num12 = num31;
			num16 = Lerp(num16, stripeResult.CosineHeight, num13);
			num13 *= num32;
			num17 *= WatershedsConfigAccess.EROSION_BOUNDARY_ROUNDING_SUCCESSIVE_OCTAVES;
			num18 *= 1f / WatershedsConfigAccess.EROSION_LACUNARITY;
			num19 *= WatershedsConfigAccess.EROSION_LACUNARITY;
		}
		float finalRidgeMap = num16 * (1f - num13);
		float finalAbsoluteHeight = valleyAltitude + (num + 1f) * 0.5f * (peakAltitude - valleyAltitude);
		return new ErosionDiagnostics(num2, num7, b, EaseOut(EaseIn(num7 * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE, Lerp(WatershedsConfigAccess.EROSION_GULLY_ROUNDING, WatershedsConfigAccess.EROSION_RIDGE_ROUNDING, Math.Clamp(num2 + 0.5f, 0f, 1f)) * WatershedsConfigAccess.EROSION_BOUNDARY_ROUNDING_INITIAL_OCTAVE * WatershedsConfigAccess.EROSION_SLOPE_SENSITIVITY_INITIAL_OCTAVE)), EaseOut(num7 * WatershedsConfigAccess.RIDGE_MAP_SENSITIVITY_INITIAL_OCTAVE), num16, num13, finalRidgeMap, finalAbsoluteHeight, array);
	}

	private static float Lerp(float a, float b, float t)
	{
		return a + (b - a) * t;
	}
}
