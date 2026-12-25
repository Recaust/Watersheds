using System;
using System.Runtime.CompilerServices;
using Vintagestory.API.MathTools;
using Watersheds.Config;

namespace Watersheds.WorldGen.Terrain;

public class WatershedsNormalizedSimplexFractalNoise
{
	public struct ColumnNoise
	{
		private struct OctaveEntry
		{
			public long Seed;

			public double X;

			public double FrequencyY;

			public double Z;

			public double Amplitude;

			public double Threshold;

			public double SmoothingFactor;

			public double StopBound;

			public int OriginalOctaveIndex;
		}

		private struct PastEvaluation
		{
			public double Value;

			public double Y;
		}

		private const int MaxStackOctaves = 64;

		[ThreadStatic]
		private static OctaveEntry[] tlsOctaveEntries;

		[ThreadStatic]
		private static PastEvaluation[] tlsPastEvaluations;

		private readonly OctaveEntry[] orderedOctaveEntries;

		private readonly PastEvaluation[] pastEvaluations;

		private readonly int usedOctaveCount;

		public double UncurvedBound { get; private set; }

		public double BoundMin { get; private set; }

		public double BoundMax { get; private set; }

		public ColumnNoise(WatershedsNormalizedSimplexFractalNoise terrainNoise, double relativeYFrequency, double[] amplitudes, double[] thresholds, double noiseX, double noiseZ)
		{
			int num = terrainNoise.frequencies.Length;
			int num2 = 0;
			Span<double> span = ((num > 64) ? ((Span<double>)new double[num]) : stackalloc double[num]);
			Span<double> span2 = span;
			Span<int> span3 = ((num > 64) ? ((Span<int>)new int[num]) : stackalloc int[num]);
			Span<int> span4 = span3;
			double num3 = 0.0;
			for (int num4 = num - 1; num4 >= 0; num4--)
			{
				span2[num4] = Math.Max(0.0, Math.Abs(amplitudes[num4]) - thresholds[num4]) * 1.1845758506756423;
				num3 += span2[num4];
				if (span2[num4] != 0.0)
				{
					span4[num2] = num4;
					for (int num5 = num2 - 1; num5 >= 0; num5--)
					{
						if (span2[span4[num5 + 1]] > span2[span4[num5]])
						{
							ref int reference = ref span4[num5 + 1];
							ref int reference2 = ref span4[num5];
							int num6 = span4[num5];
							int num7 = span4[num5 + 1];
							reference = num6;
							reference2 = num7;
						}
					}
					num2++;
				}
			}
			UncurvedBound = num3;
			BoundMin = NoiseValueCurve(0.0 - num3);
			BoundMax = NoiseValueCurve(num3);
			OctaveEntry[] array = tlsOctaveEntries;
			if (array == null || array.Length < num2)
			{
				array = (tlsOctaveEntries = new OctaveEntry[num2]);
			}
			PastEvaluation[] array2 = tlsPastEvaluations;
			if (array2 == null || array2.Length < num2)
			{
				array2 = (tlsPastEvaluations = new PastEvaluation[num2]);
			}
			orderedOctaveEntries = array;
			pastEvaluations = array2;
			usedOctaveCount = num2;
			double num8 = 0.0;
			for (int num9 = num2 - 1; num9 >= 0; num9--)
			{
				int num10 = span4[num9];
				num8 += span2[num10];
				double num11 = terrainNoise.frequencies[num10];
				array[num9] = new OctaveEntry
				{
					Seed = terrainNoise.octaveSeeds[num10],
					X = noiseX * num11,
					Z = noiseZ * num11,
					FrequencyY = num11 * relativeYFrequency,
					Amplitude = amplitudes[num10] * 1.1845758506756423,
					Threshold = thresholds[num10] * 1.2000000000000002,
					SmoothingFactor = amplitudes[num10] * num11 * 3.5,
					StopBound = num8,
					OriginalOctaveIndex = num10
				};
				array2[num9] = new PastEvaluation
				{
					Y = double.NaN
				};
			}
		}

		public readonly double NoiseSign(double y, double inverseCurvedThresholder, float streamInfluence = 0f, float canyonNoiseReduction = 0f)
		{
			double num = inverseCurvedThresholder;
			double num2 = inverseCurvedThresholder;
			double num3 = inverseCurvedThresholder;
			int num4 = 0;
			while (streamInfluence <= 0f && num4 < usedOctaveCount && (num3 <= 0.0 || num2 >= 0.0))
			{
				ref OctaveEntry reference = ref orderedOctaveEntries[num4];
				if (num2 >= reference.StopBound)
				{
					return num2;
				}
				if (num3 <= 0.0 - reference.StopBound)
				{
					return num3;
				}
				double num5 = y * reference.FrequencyY;
				double num6 = Math.Abs(pastEvaluations[num4].Y - num5);
				num2 += ApplyThresholding(Math.Max(-1.0, pastEvaluations[num4].Value - num6 * 5.0) * reference.Amplitude, reference.Threshold, reference.SmoothingFactor);
				num3 += ApplyThresholding(Math.Min(1.0, pastEvaluations[num4].Value + num6 * 5.0) * reference.Amplitude, reference.Threshold, reference.SmoothingFactor);
				num4++;
			}
			double num7 = 1.0 + (double)canyonNoiseReduction;
			for (int i = 0; i < usedOctaveCount; i++)
			{
				ref OctaveEntry reference2 = ref orderedOctaveEntries[i];
				if (num >= reference2.StopBound || num <= 0.0 - reference2.StopBound)
				{
					break;
				}
				double y2 = y * reference2.FrequencyY;
				double num8 = NewSimplexNoiseLayer.Evaluate_ImprovedXZ(reference2.Seed, reference2.X, y2, reference2.Z);
				pastEvaluations[i].Value = num8;
				pastEvaluations[i].Y = y2;
				double num12;
				if (streamInfluence > 0f && num8 > 0.0 && WatershedsConfigAccess.ENABLE_STREAM_MOUND_CANYONING)
				{
					float num9 = CalculateOctaveCanyoningFadeIn(reference2.OriginalOctaveIndex, 0, WatershedsConfigAccess.STREAM_MOUND_CANYONING_FADE_END);
					double num10 = (double)(streamInfluence * WatershedsConfigAccess.STREAM_MOUND_CANYONING_STRENGTH * num9) * num7;
					double num11 = 1.0 / (1.0 + num10);
					num12 = ApplyThresholding(num8 * reference2.Amplitude * num11, reference2.Threshold, reference2.SmoothingFactor);
				}
				else
				{
					num12 = ApplyThresholding(num8 * reference2.Amplitude, reference2.Threshold, reference2.SmoothingFactor);
				}
				num += num12;
			}
			return num;
		}

		public readonly NoiseSignDiagnostics NoiseSignWithDiagnostics(double y, double inverseCurvedThresholder, float streamInfluence = 0f, float canyonNoiseReduction = 0f)
		{
			NoiseSignDiagnostics result = new NoiseSignDiagnostics
			{
				InverseCurvedThreshold = inverseCurvedThresholder,
				StreamInfluence = streamInfluence,
				CanyonNoiseReduction = canyonNoiseReduction,
				OctaveCount = usedOctaveCount,
				OctaveDetails = new OctaveDiagnostic[usedOctaveCount],
				ConfigThresholdMultiplier = WatershedsConfigAccess.STREAM_MOUND_CANYONING_STRENGTH
			};
			double num = inverseCurvedThresholder;
			double num2 = 1.0 + (double)canyonNoiseReduction;
			for (int i = 0; i < usedOctaveCount; i++)
			{
				ref OctaveEntry reference = ref orderedOctaveEntries[i];
				bool flag = num >= reference.StopBound || num <= 0.0 - reference.StopBound;
				double y2 = y * reference.FrequencyY;
				double num3 = NewSimplexNoiseLayer.Evaluate_ImprovedXZ(reference.Seed, reference.X, y2, reference.Z);
				double num4 = 1.0;
				float num5 = 0f;
				bool carvingApplied = false;
				if (streamInfluence > 0f && num3 > 0.0 && WatershedsConfigAccess.ENABLE_STREAM_MOUND_CANYONING)
				{
					num5 = CalculateOctaveCanyoningFadeIn(reference.OriginalOctaveIndex, 0, WatershedsConfigAccess.STREAM_MOUND_CANYONING_FADE_END);
					double num6 = (double)(streamInfluence * WatershedsConfigAccess.STREAM_MOUND_CANYONING_STRENGTH * num5) * num2;
					num4 = 1.0 / (1.0 + num6);
					carvingApplied = num5 > 0f;
				}
				double num7 = reference.Amplitude * num4;
				double num8 = ApplyThresholding(num3 * num7, reference.Threshold, reference.SmoothingFactor);
				result.OctaveDetails[i] = new OctaveDiagnostic
				{
					OctaveIndex = reference.OriginalOctaveIndex,
					RawNoiseValue = num3,
					Amplitude = reference.Amplitude,
					EffectiveAmplitude = num7,
					CanyoningFactor = num4,
					FadeInFactor = num5,
					CanyonCanyoningMultiplier = num2,
					Threshold = reference.Threshold,
					SmoothingFactor = reference.SmoothingFactor,
					Contribution = num8,
					CarvingApplied = carvingApplied,
					EarlyExitTriggered = flag,
					StopBound = reference.StopBound,
					AccumulatedValueBefore = num
				};
				if (!flag)
				{
					num += num8;
				}
			}
			result.FinalNoiseSign = num;
			result.IsSolid = num > 0.0;
			return result;
		}
	}

	public struct OctaveDiagnostic
	{
		public int OctaveIndex;

		public double RawNoiseValue;

		public double Amplitude;

		public double EffectiveAmplitude;

		public double CanyoningFactor;

		public float FadeInFactor;

		public double CanyonCanyoningMultiplier;

		public double Threshold;

		public double SmoothingFactor;

		public double Contribution;

		public bool CarvingApplied;

		public bool EarlyExitTriggered;

		public double StopBound;

		public double AccumulatedValueBefore;
	}

	public struct NoiseSignDiagnostics
	{
		public double InverseCurvedThreshold;

		public float StreamInfluence;

		public float CanyonNoiseReduction;

		public float ConfigThresholdMultiplier;

		public int OctaveCount;

		public OctaveDiagnostic[] OctaveDetails;

		public double FinalNoiseSign;

		public bool IsSolid;
	}

	public double[] scaledAmplitudes2D;

	public double[] scaledAmplitudes3D;

	public double[] inputAmplitudes;

	public double[] frequencies;

	public long[] octaveSeeds;

	public WatershedsNormalizedSimplexFractalNoise(double[] inputAmplitudes, double[] frequencies, long seed)
	{
		this.frequencies = frequencies;
		this.inputAmplitudes = inputAmplitudes;
		octaveSeeds = new long[inputAmplitudes.Length];
		for (int i = 0; i < octaveSeeds.Length; i++)
		{
			octaveSeeds[i] = seed * 65599 + i;
		}
		CalculateAmplitudes(inputAmplitudes);
	}

	public static WatershedsNormalizedSimplexFractalNoise FromDefaultOctaves(int quantityOctaves, double baseFrequency, double persistence, long seed)
	{
		double[] array = new double[quantityOctaves];
		double[] array2 = new double[quantityOctaves];
		for (int i = 0; i < quantityOctaves; i++)
		{
			array[i] = Math.Pow(2.0, i) * baseFrequency;
			array2[i] = Math.Pow(persistence, i);
		}
		return new WatershedsNormalizedSimplexFractalNoise(array2, array, seed);
	}

	internal virtual void CalculateAmplitudes(double[] inputAmplitudes)
	{
		double num = 0.0;
		double num2 = 0.0;
		for (int i = 0; i < inputAmplitudes.Length; i++)
		{
			num += inputAmplitudes[i] * Math.Pow(0.64, i + 1);
			num2 += inputAmplitudes[i] * Math.Pow(0.73, i + 1);
		}
		scaledAmplitudes2D = new double[inputAmplitudes.Length];
		for (int j = 0; j < inputAmplitudes.Length; j++)
		{
			scaledAmplitudes2D[j] = inputAmplitudes[j] / num2;
		}
		scaledAmplitudes3D = new double[inputAmplitudes.Length];
		for (int k = 0; k < inputAmplitudes.Length; k++)
		{
			scaledAmplitudes3D[k] = inputAmplitudes[k] / num;
		}
	}

	public double Noise(double x, double y, double z, double[] amplitudes, double[] thresholds)
	{
		double num = 0.0;
		for (int i = 0; i < scaledAmplitudes3D.Length; i++)
		{
			double num2 = frequencies[i];
			double value = (double)NewSimplexNoiseLayer.Evaluate_ImprovedXZ(octaveSeeds[i], x * num2, y * num2, z * num2) * amplitudes[i];
			double smoothingFactor = amplitudes[i] * num2 * 3.5;
			num += 1.1845758506756423 * ApplyThresholding(value, thresholds[i] * 1.0130208203346036, smoothingFactor);
		}
		return NoiseValueCurve(num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double NoiseValueCurve(double value)
	{
		return value / Math.Sqrt(1.0 + value * value) * 0.5 + 0.5;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double NoiseValueCurveInverse(double value)
	{
		if (value <= 0.0)
		{
			return double.NegativeInfinity;
		}
		if (value >= 1.0)
		{
			return double.PositiveInfinity;
		}
		value = value * 2.0 - 1.0;
		return value / Math.Sqrt(1.0 - value * value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static double ApplyThresholding(double value, double threshold, double smoothingFactor)
	{
		return GameMath.SmoothMax(0.0, value - threshold, smoothingFactor) + GameMath.SmoothMin(0.0, value + threshold, smoothingFactor);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CalculateOctaveCanyoningFadeIn(int octaveIndex, int fadeStart, int fadeEnd)
	{
		if (octaveIndex < fadeStart)
		{
			return 0f;
		}
		if (octaveIndex >= fadeEnd)
		{
			return 1f;
		}
		float num = (float)(octaveIndex - fadeStart) / (float)(fadeEnd - fadeStart);
		return num * num;
	}

	public ColumnNoise ForColumn(double relativeYFrequency, double[] amplitudes, double[] thresholds, double noiseX, double noiseZ)
	{
		return new ColumnNoise(this, relativeYFrequency, amplitudes, thresholds, noiseX, noiseZ);
	}
}
