using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using Watersheds.Config;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping.Meandering;

public static class MeanderingAlgorithm
{
	public class MeanderingProfile
	{
		public double SineGenerationTimeMs { get; set; }

		public double BitangentDisplacementTimeMs { get; set; }

		public double OxbowCutoffTimeMs { get; set; }

		public double SmoothingTimeMs { get; set; }

		public double BlendStepsTimeMs { get; set; }

		public double ResampleTimeMs { get; set; }
	}

	private const int MaxCurvePointGrowthFactor = 10;

	private const int MinCurvePointCap = 4096;

	private const float MaxArcLengthGrowthPerIteration = 1.2f;

	private const float MaxDisplacementAmplitudeFactor = 4f;

	[ThreadStatic]
	private static Dictionary<long, List<int>> _oxbowGridScratch;

	[ThreadStatic]
	private static Stack<List<int>> _oxbowCellPool;

	public static Action<string> NonFinitePointLogger { get; set; }

	public static Vector2[] ApplyMeandering(Vector2[] streamPathPoints, int numIterations, int chunkPointCount, float streambedWidthAtAnchor, float pixelScaleFactor, float mouthFadeDistance, float sourceFadeDistance, Func<Vector2, float> heightDifferenceCallback, Vector2[] originalBezierPoints, bool isBraided = false, MeanderingProfile profile = null, bool directionFlipped = false, bool allowDrainMigration = false, Func<Vector2, float> drainTerrainHeightCallback = null, float seaLevel = 0f, Func<Vector2, Vector2?> shoreTangentCallback = null, bool drainsIntoOcean = true, CoastlinePolyline drainCoastline = null, Vector2[] steepBlendReferencePoints = null, float resamplePointSpacingMultiplier = 1f)
	{
		if (streamPathPoints.Length < 3)
		{
			return streamPathPoints;
		}
		if (chunkPointCount <= 0 || WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH <= 0)
		{
			return streamPathPoints;
		}
		StreamType type = ((!isBraided) ? StreamType.Meandering : StreamType.Braided);
		resamplePointSpacingMultiplier = MathF.Max(1f, resamplePointSpacingMultiplier);
		float num = WatershedsConfigAccess.CURVE_POINT_SPACING * pixelScaleFactor * resamplePointSpacingMultiplier;
		float val = 0.5f * resamplePointSpacingMultiplier;
		float minimumBedWidth = WatershedsConfigAccess.STREAM_MINIMUM_BED_WIDTH(type) * pixelScaleFactor;
		float distributaryFanStrength = ((isBraided & drainsIntoOcean) ? WatershedsConfigAccess.BRAIDED_DISTRIBUTARY_FAN_STRENGTH : 1f);
		float distributaryFanDistance = (isBraided ? WatershedsConfigAccess.BRAIDED_DISTRIBUTARY_FAN_DISTANCE : 0f) * pixelScaleFactor;
		int num2 = ((originalBezierPoints == null || originalBezierPoints.Length == 0) ? streamPathPoints.Length : originalBezierPoints.Length);
		int num3 = Math.Max(4096, num2 * 10);
		int minimumLength = Math.Max(streamPathPoints.Length, num3) + 8;
		Vector2[] array = ArrayPool<Vector2>.Shared.Rent(minimumLength);
		Vector2[] array2 = ArrayPool<Vector2>.Shared.Rent(minimumLength);
		Array.Copy(streamPathPoints, array, streamPathPoints.Length);
		int pathLength = streamPathPoints.Length;
		Vector2[] array3 = steepBlendReferencePoints ?? originalBezierPoints;
		try
		{
			for (int i = 0; i < numIterations; i++)
			{
				DateTime now = DateTime.Now;
				ApplyIncrementalMeanderDisplacement(array, pathLength, array2, chunkPointCount, streambedWidthAtAnchor, minimumBedWidth, isBraided, directionFlipped, distributaryFanStrength, distributaryFanDistance);
				LimitArcLengthGrowth(array, array2, pathLength, 1.2f);
				Vector2[] array4 = array2;
				array2 = array;
				array = array4;
				if (profile != null)
				{
					double totalMilliseconds = (DateTime.Now - now).TotalMilliseconds;
					profile.SineGenerationTimeMs += totalMilliseconds;
					profile.BitangentDisplacementTimeMs += totalMilliseconds;
				}
				DateTime now2 = DateTime.Now;
				BlendToReferenceInSteepTerrain(array, pathLength, array2, array3, heightDifferenceCallback, isBraided);
				Vector2[] array5 = array2;
				array2 = array;
				array = array5;
				BlendToOriginalNearMouth(array, pathLength, array2, originalBezierPoints, mouthFadeDistance, isBraided, pixelScaleFactor, allowDrainMigration, drainTerrainHeightCallback, seaLevel, shoreTangentCallback, drainCoastline);
				Vector2[] array6 = array2;
				array2 = array;
				array = array6;
				BlendToOriginalNearSource(array, pathLength, array2, originalBezierPoints, sourceFadeDistance);
				Vector2[] array7 = array2;
				array2 = array;
				array = array7;
				if (profile != null)
				{
					profile.BlendStepsTimeMs += (DateTime.Now - now2).TotalMilliseconds;
				}
				DateTime now3 = DateTime.Now;
				int maxCuts = (isBraided ? WatershedsConfigAccess.BRAIDED_MAX_OXBOW_CUT_ATTEMPTS : WatershedsConfigAccess.MEANDERING_MAX_OXBOW_CUT_ATTEMPTS);
				DetectAndCutOxbows(array, ref pathLength, chunkPointCount, streambedWidthAtAnchor, minimumBedWidth, isBraided, maxCuts);
				if (profile != null)
				{
					profile.OxbowCutoffTimeMs += (DateTime.Now - now3).TotalMilliseconds;
				}
				DateTime now4 = DateTime.Now;
				float num4 = CalculateMinimumAmplitude(array, pathLength, chunkPointCount, streambedWidthAtAnchor, minimumBedWidth, isBraided);
				float num5 = ((!(num > 0.0001f)) ? 1f : (num4 / num * 2f));
				int val2 = (isBraided ? WatershedsConfigAccess.BRAIDED_SMOOTHING_WINDOW_RADIUS : WatershedsConfigAccess.MEANDERING_SMOOTHING_WINDOW_RADIUS);
				float strength = (isBraided ? WatershedsConfigAccess.BRAIDED_SMOOTHING_STRENGTH : WatershedsConfigAccess.MEANDERING_SMOOTHING_STRENGTH);
				int windowRadius = Math.Max(1, Math.Min(val2, (int)num5));
				SmoothPathInto(array, pathLength, array2, windowRadius, strength);
				Vector2[] array8 = array2;
				array2 = array;
				array = array8;
				if (profile != null)
				{
					profile.SmoothingTimeMs += (DateTime.Now - now4).TotalMilliseconds;
				}
				int num6 = SanitizeNonFinitePoints(array, pathLength);
				if (num6 > 0)
				{
					NonFinitePointLogger?.Invoke($"Watersheds meandering: repaired {num6} non-finite curve point(s) on iteration {i + 1}/{numIterations} ({pathLength} points, isBraided={isBraided}). " + "Prevented a stream from stretching to the map corner or overrunning the resampler.");
				}
				DateTime now5 = DateTime.Now;
				float num7 = CalculateMinimumAmplitude(array, pathLength, chunkPointCount, streambedWidthAtAnchor, minimumBedWidth, isBraided);
				float num8 = Math.Max(val, Math.Min(num, num7 / 4f));
				float num9 = ComputeArcLength(array, pathLength);
				if (num9 > 0f)
				{
					num8 = Math.Max(num8, num9 / (float)(num3 - 2));
				}
				pathLength = MeanderingMath.ResamplePointsIntoBuffer(array, pathLength, array2, num8);
				Vector2[] array9 = array2;
				array2 = array;
				array = array9;
				if (profile != null)
				{
					profile.ResampleTimeMs += (DateTime.Now - now5).TotalMilliseconds;
				}
				if (i == 0 && steepBlendReferencePoints == null && numIterations > 1)
				{
					array3 = new Vector2[pathLength];
					Array.Copy(array, array3, pathLength);
				}
			}
			Vector2[] array10 = new Vector2[pathLength];
			Array.Copy(array, array10, pathLength);
			return array10;
		}
		finally
		{
			ArrayPool<Vector2>.Shared.Return(array);
			ArrayPool<Vector2>.Shared.Return(array2);
		}
	}

	private static float ComputeArcLength(Vector2[] path, int length)
	{
		float num = 0f;
		for (int i = 1; i < length; i++)
		{
			num += Vector2.Distance(path[i - 1], path[i]);
		}
		return num;
	}

	private static bool IsFinite(Vector2 point)
	{
		if (float.IsFinite(point.X))
		{
			return float.IsFinite(point.Y);
		}
		return false;
	}

	private static int SanitizeNonFinitePoints(Vector2[] path, int length)
	{
		int num = -1;
		for (int i = 0; i < length; i++)
		{
			if (IsFinite(path[i]))
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			return 0;
		}
		int num2 = 0;
		for (int j = 0; j < num; j++)
		{
			path[j] = path[num];
			num2++;
		}
		for (int k = num + 1; k < length; k++)
		{
			if (!IsFinite(path[k]))
			{
				path[k] = path[k - 1];
				num2++;
			}
		}
		return num2;
	}

	private static float DistanceFromSourceScalar(float positionRatio, int chunkPointCount)
	{
		float num = (1f - positionRatio) * (float)chunkPointCount;
		return num / (float)WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH;
	}

	private static float StreambedWidthAt(float distanceFromSourceScalar, float streambedWidthAtAnchor, float minimumBedWidth)
	{
		return minimumBedWidth + distanceFromSourceScalar * (streambedWidthAtAnchor - minimumBedWidth);
	}

	private static float LocalSinuosityAt(float distanceFromSourceScalar, bool isBraided)
	{
		float num = (isBraided ? WatershedsConfigAccess.BRAIDED_SINUOSITY_AT_SOURCE : WatershedsConfigAccess.MEANDERING_SINUOSITY_AT_SOURCE);
		float num2 = (isBraided ? WatershedsConfigAccess.BRAIDED_SINUOSITY_AT_ANCHOR : WatershedsConfigAccess.MEANDERING_SINUOSITY_AT_ANCHOR);
		return num + distanceFromSourceScalar * (num2 - num);
	}

	private static float LocalWavelengthMultiplierAt(float distanceFromSourceScalar, bool isBraided)
	{
		float num = (isBraided ? WatershedsConfigAccess.BRAIDED_WAVELENGTH_MULTIPLIER_AT_SOURCE : WatershedsConfigAccess.MEANDERING_WAVELENGTH_MULTIPLIER_AT_SOURCE);
		float num2 = (isBraided ? WatershedsConfigAccess.BRAIDED_WAVELENGTH_MULTIPLIER_AT_ANCHOR : WatershedsConfigAccess.MEANDERING_WAVELENGTH_MULTIPLIER_AT_ANCHOR);
		return num + distanceFromSourceScalar * (num2 - num);
	}

	private static float MeanderAmplitude(float wavelength, float localOmega)
	{
		return localOmega * wavelength / ((float)Math.PI * 2f);
	}

	private static void LimitArcLengthGrowth(Vector2[] original, Vector2[] displaced, int length, float maxGrowthFactor)
	{
		if (length < 2 || maxGrowthFactor <= 1f)
		{
			return;
		}
		float num = ComputeArcLength(original, length);
		if (num < 0.0001f)
		{
			return;
		}
		float num2 = ComputeArcLength(displaced, length);
		float num3 = num * maxGrowthFactor;
		if (!(num2 <= num3))
		{
			float amount = (num3 - num) / (num2 - num);
			for (int i = 0; i < length; i++)
			{
				displaced[i] = Vector2.Lerp(original[i], displaced[i], amount);
			}
		}
	}

	private static float CalculateMinimumAmplitude(Vector2[] path, int pathLength, int chunkPointCount, float streambedWidthAtAnchor, float minimumBedWidth, bool isBraided)
	{
		if (pathLength < 2)
		{
			return 2f;
		}
		float num = float.MaxValue;
		float[] array = ArrayPool<float>.Shared.Rent(pathLength);
		try
		{
			array[0] = 0f;
			for (int i = 1; i < pathLength; i++)
			{
				array[i] = array[i - 1] + Vector2.Distance(path[i - 1], path[i]);
			}
			float num2 = array[pathLength - 1];
			int num3 = Math.Min(pathLength, 20);
			for (int j = 0; j < num3; j++)
			{
				int num4 = (int)((float)j / (float)num3 * (float)(pathLength - 1));
				float positionRatio = ((num2 > 0.0001f) ? (array[num4] / num2) : 0f);
				float distanceFromSourceScalar = DistanceFromSourceScalar(positionRatio, chunkPointCount);
				float streambedWidth = StreambedWidthAt(distanceFromSourceScalar, streambedWidthAtAnchor, minimumBedWidth);
				float y = CalculateAmplitudeAtArcLength(array[num4], num2, streambedWidth, chunkPointCount, isBraided);
				num = MathF.Min(num, y);
			}
		}
		finally
		{
			ArrayPool<float>.Shared.Return(array);
		}
		if (!(num < float.MaxValue))
		{
			return 2f;
		}
		return num;
	}

	private static void ApplyIncrementalMeanderDisplacement(Vector2[] points, int pointsLength, Vector2[] output, int chunkPointCount, float streambedWidthAtAnchor, float minimumBedWidth, bool isBraided, bool directionFlipped, float distributaryFanStrength, float distributaryFanDistance)
	{
		int lookAroundDistance = 12;
		output[0] = points[0];
		output[pointsLength - 1] = points[pointsLength - 1];
		float num = 0f;
		for (int i = 1; i < pointsLength - 1; i++)
		{
			float positionRatio = (float)i / (float)pointsLength;
			float distanceFromSourceScalar = DistanceFromSourceScalar(positionRatio, chunkPointCount);
			float num2 = StreambedWidthAt(distanceFromSourceScalar, streambedWidthAtAnchor, minimumBedWidth);
			float localOmega = MeanderingMath.DeriveOmegaFromSinuosity(LocalSinuosityAt(distanceFromSourceScalar, isBraided));
			float num3 = num2 * LocalWavelengthMultiplierAt(distanceFromSourceScalar, isBraided);
			float num4 = MeanderAmplitude(num3, localOmega);
			float num5 = Vector2.Distance(points[i - 1], points[i]);
			num += num5;
			if (distributaryFanStrength != 1f && distributaryFanDistance > 0.0001f && num < distributaryFanDistance)
			{
				float num6 = num / distributaryFanDistance;
				float num7 = 1f - num6 * num6 * (3f - 2f * num6);
				num4 *= 1f + (distributaryFanStrength - 1f) * num7;
			}
			Vector2 tangent = MeanderingMath.CalculateTangent(points, pointsLength, i, lookAroundDistance);
			Vector2 vector = MeanderingMath.CalculateBitangent(tangent);
			float num8 = ((num3 > 0.0001f) ? ((float)Math.PI * 2f * num / num3) : 0f);
			if (directionFlipped)
			{
				num8 += (float)Math.PI;
			}
			float num9 = MathF.Sin(num8);
			Vector2 vector2 = vector * (num9 * num4);
			float num10 = MeanderingMath.CreateCurvatureForPoint(points, pointsLength, i, lookAroundDistance);
			Vector2 vector3 = vector * (num10 * num4);
			Vector2 vector4 = vector2 + vector3;
			float num11 = 4f * num4;
			float num12 = vector4.LengthSquared();
			if (num12 > num11 * num11 && num12 > 0f)
			{
				vector4 *= num11 / MathF.Sqrt(num12);
			}
			output[i] = points[i] + vector4;
		}
	}

	private static List<int> RentOxbowCell()
	{
		Stack<List<int>> oxbowCellPool = _oxbowCellPool;
		if (oxbowCellPool != null && oxbowCellPool.Count > 0)
		{
			List<int> list = oxbowCellPool.Pop();
			list.Clear();
			return list;
		}
		return new List<int>();
	}

	private static void ReturnOxbowGridToPool(Dictionary<long, List<int>> grid)
	{
		if (_oxbowCellPool == null)
		{
			_oxbowCellPool = new Stack<List<int>>();
		}
		foreach (List<int> value in grid.Values)
		{
			_oxbowCellPool.Push(value);
		}
		grid.Clear();
	}

	private static void DetectAndCutOxbows(Vector2[] path, ref int pathLength, int chunkPointCount, float streambedWidthAtAnchor, float minimumBedWidth, bool isBraided, int maxCuts)
	{
		if (pathLength < 4 || maxCuts <= 0)
		{
			return;
		}
		int num = pathLength;
		float[] arcLengths = ArrayPool<float>.Shared.Rent(num);
		float[] amplitudes = ArrayPool<float>.Shared.Rent(num);
		float[] wavelengths = ArrayPool<float>.Shared.Rent(num);
		bool[] removed = ArrayPool<bool>.Shared.Rent(num);
		try
		{
			Array.Clear(removed, 0, num);
			arcLengths[0] = 0f;
			for (int i = 1; i < num; i++)
			{
				arcLengths[i] = arcLengths[i - 1] + Vector2.Distance(path[i - 1], path[i]);
			}
			float totalArcLength = arcLengths[num - 1];
			float num2 = 0f;
			float x = 0f;
			for (int j = 0; j < num; j++)
			{
				float streambedWidth = CalculateStreambedWidthFromArcLength(arcLengths[j], totalArcLength, chunkPointCount, streambedWidthAtAnchor, minimumBedWidth);
				amplitudes[j] = CalculateAmplitudeAtArcLength(arcLengths[j], totalArcLength, streambedWidth, chunkPointCount, isBraided);
				wavelengths[j] = CalculateWavelengthAtArcLength(arcLengths[j], totalArcLength, streambedWidth, chunkPointCount, isBraided);
				num2 = MathF.Max(num2, amplitudes[j]);
				if (j > 0)
				{
					float y = Vector2.DistanceSquared(path[j - 1], path[j]);
					x = MathF.Max(x, y);
				}
			}
			float oxbowProximityThreshold = (isBraided ? WatershedsConfigAccess.BRAIDED_OXBOW_PROXIMITY_THRESHOLD : WatershedsConfigAccess.MEANDERING_OXBOW_PROXIMITY_THRESHOLD);
			float num3 = oxbowProximityThreshold * num2;
			float num4 = MathF.Sqrt(x);
			float num5 = num3 + num4 * 2f;
			float areaCuttingDistanceSq = num5 * num5;
			float minArcLengthFraction = (isBraided ? WatershedsConfigAccess.BRAIDED_MIN_WAVELENGTH_ARC_LENGTH_FRACTION_FOR_OXBOW_CUTOFF : WatershedsConfigAccess.MEANDERING_MIN_WAVELENGTH_ARC_LENGTH_FRACTION_FOR_OXBOW_CUTOFF);
			float num6 = ((num5 > 0.001f) ? num5 : 1f);
			float inverseCellSize = 1f / num6;
			Dictionary<long, List<int>> grid = _oxbowGridScratch ?? (_oxbowGridScratch = new Dictionary<long, List<int>>());
			for (int k = 0; k < num - 1; k++)
			{
				long key = CellKeyFor(path[k]);
				if (!grid.TryGetValue(key, out var value))
				{
					value = RentOxbowCell();
					grid[key] = value;
				}
				value.Add(k);
			}
			Dictionary<int, int> bridgeEnds = new Dictionary<int, int>();
			List<int> arcCorrectionIndices = new List<int>();
			List<float> arcCorrectionCumulatives = new List<float>();
			int num7 = 0;
			for (int l = 2; l < num - 1; l++)
			{
				if (!removed[l] && TryFindOxbowPartner(l, out var segJ, out var cutPoint))
				{
					CutOxbowBulb(segJ, l, cutPoint);
					num7++;
					if (num7 >= maxCuts)
					{
						break;
					}
					l = Math.Max(2, segJ) - 1;
				}
			}
			if (num7 <= 0)
			{
				return;
			}
			int num8 = 0;
			for (int m = 0; m < num; m++)
			{
				if (!removed[m])
				{
					path[num8++] = path[m];
				}
			}
			pathLength = num8;
			void AddArcCorrection(int pointIndex, float removedArc)
			{
				int num9 = arcCorrectionIndices.BinarySearch(pointIndex);
				if (num9 < 0)
				{
					num9 = ~num9;
					arcCorrectionIndices.Insert(num9, pointIndex);
					arcCorrectionCumulatives.Insert(num9, (num9 > 0) ? arcCorrectionCumulatives[num9 - 1] : 0f);
				}
				for (int n = num9; n < arcCorrectionCumulatives.Count; n++)
				{
					arcCorrectionCumulatives[n] += removedArc;
				}
			}
			long CellKeyFor(Vector2 position)
			{
				int num9 = (int)MathF.Floor(position.X * inverseCellSize);
				int num10 = (int)MathF.Floor(position.Y * inverseCellSize);
				return ((long)num9 << 32) | (uint)num10;
			}
			void CutOxbowBulb(int num10, int segI, Vector2 vector)
			{
				int num9 = EndOf(num10);
				int num11 = EndOf(segI);
				float num12 = EffectiveArcAt(num10);
				float num13 = EffectiveArcAt(num9) - num12;
				float num14 = EffectiveArcAt(num11);
				MoveGridEntry(num9, path[num9], vector);
				path[num9] = vector;
				for (int n = num9 + 1; n <= segI; n++)
				{
					removed[n] = true;
				}
				bridgeEnds[num9] = num11;
				float num15 = Vector2.Distance(path[num10], vector);
				float num16 = Vector2.Distance(vector, path[num11]);
				float num17 = num13 - num15;
				AddArcCorrection(num9, num17);
				AddArcCorrection(num11, num14 - num17 - (num12 + num15 + num16));
			}
			float EffectiveArcAt(int pointIndex)
			{
				int num9 = arcCorrectionIndices.BinarySearch(pointIndex);
				if (num9 < 0)
				{
					num9 = ~num9 - 1;
				}
				if (num9 >= 0)
				{
					return arcLengths[pointIndex] - arcCorrectionCumulatives[num9];
				}
				return arcLengths[pointIndex];
			}
			int EndOf(int segmentStart)
			{
				if (!removed[segmentStart + 1])
				{
					return segmentStart + 1;
				}
				return bridgeEnds[segmentStart];
			}
			void MoveGridEntry(int segmentStart, Vector2 oldPosition, Vector2 newPosition)
			{
				long num9 = CellKeyFor(oldPosition);
				long num10 = CellKeyFor(newPosition);
				if (num9 != num10)
				{
					if (grid.TryGetValue(num9, out var value2))
					{
						value2.Remove(segmentStart);
					}
					if (!grid.TryGetValue(num10, out var value3))
					{
						value3 = RentOxbowCell();
						grid[num10] = value3;
					}
					value3.Add(segmentStart);
				}
			}
			bool TryFindOxbowPartner(int segI, out int reference, out Vector2 reference2)
			{
				Vector2 vector = path[segI];
				Vector2 vector2 = path[EndOf(segI)];
				int num9 = (int)MathF.Floor(vector.X * inverseCellSize);
				int num10 = (int)MathF.Floor(vector.Y * inverseCellSize);
				for (int n = -1; n <= 1; n++)
				{
					for (int num11 = -1; num11 <= 1; num11++)
					{
						long key2 = ((long)(num9 + n) << 32) | (uint)(num10 + num11);
						if (grid.TryGetValue(key2, out var value2))
						{
							for (int num12 = 0; num12 < value2.Count; num12++)
							{
								int num13 = value2[num12];
								if (!removed[num13])
								{
									int num14 = EndOf(num13);
									if (num14 < segI)
									{
										float num15 = vector.X - path[num13].X;
										float num16 = vector.Y - path[num13].Y;
										if (!(num15 * num15 + num16 * num16 > areaCuttingDistanceSq))
										{
											float num17 = EffectiveArcAt(segI) - EffectiveArcAt(num13);
											float num18 = (wavelengths[segI] + wavelengths[num13]) * 0.5f;
											float num19 = num18 * minArcLengthFraction;
											if (!(num17 < num19))
											{
												Vector2 vector3 = path[num13];
												Vector2 vector4 = path[num14];
												float num20 = MathF.Max(amplitudes[segI], amplitudes[num13]);
												float num21 = oxbowProximityThreshold * num20;
												float num22 = SegmentToSegmentDistance(vector, vector2, vector3, vector4);
												if (num22 <= num21)
												{
													reference = num13;
													reference2 = (LineSegmentsIntersect(vector, vector2, vector3, vector4, out var intersection) ? intersection : ClosestApproachMidpoint(vector, vector2, vector3, vector4));
													return true;
												}
											}
										}
									}
								}
							}
						}
					}
				}
				reference = -1;
				reference2 = default;
				return false;
			}
		}
		finally
		{
			ArrayPool<float>.Shared.Return(arcLengths);
			ArrayPool<float>.Shared.Return(amplitudes);
			ArrayPool<float>.Shared.Return(wavelengths);
			ArrayPool<bool>.Shared.Return(removed);
			if (_oxbowGridScratch != null)
			{
				ReturnOxbowGridToPool(_oxbowGridScratch);
			}
		}
	}

	private static float PositionRatioAtArcLength(float arcLength, float totalArcLength)
	{
		if (!(totalArcLength > 0.0001f))
		{
			return 0f;
		}
		return arcLength / totalArcLength;
	}

	private static float CalculateWavelengthAtArcLength(float arcLength, float totalArcLength, float streambedWidth, int chunkPointCount, bool isBraided)
	{
		float distanceFromSourceScalar = DistanceFromSourceScalar(PositionRatioAtArcLength(arcLength, totalArcLength), chunkPointCount);
		return streambedWidth * LocalWavelengthMultiplierAt(distanceFromSourceScalar, isBraided);
	}

	private static float CalculateAmplitudeAtArcLength(float arcLength, float totalArcLength, float streambedWidth, int chunkPointCount, bool isBraided)
	{
		float distanceFromSourceScalar = DistanceFromSourceScalar(PositionRatioAtArcLength(arcLength, totalArcLength), chunkPointCount);
		float localOmega = MeanderingMath.DeriveOmegaFromSinuosity(LocalSinuosityAt(distanceFromSourceScalar, isBraided));
		float wavelength = streambedWidth * LocalWavelengthMultiplierAt(distanceFromSourceScalar, isBraided);
		return MeanderAmplitude(wavelength, localOmega);
	}

	private static float CalculateStreambedWidthFromArcLength(float arcLengthFromMouth, float totalArcLength, int chunkPointCount, float streambedWidthAtAnchor, float minimumBedWidth)
	{
		float distanceFromSourceScalar = DistanceFromSourceScalar(PositionRatioAtArcLength(arcLengthFromMouth, totalArcLength), chunkPointCount);
		return StreambedWidthAt(distanceFromSourceScalar, streambedWidthAtAnchor, minimumBedWidth);
	}

	public static bool LineSegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, out Vector2 intersection)
	{
		intersection = Vector2.Zero;
		float num = (p4.Y - p3.Y) * (p2.X - p1.X) - (p4.X - p3.X) * (p2.Y - p1.Y);
		if (Math.Abs(num) < 0.0001f)
		{
			return false;
		}
		float num2 = ((p4.X - p3.X) * (p1.Y - p3.Y) - (p4.Y - p3.Y) * (p1.X - p3.X)) / num;
		float num3 = ((p2.X - p1.X) * (p1.Y - p3.Y) - (p2.Y - p1.Y) * (p1.X - p3.X)) / num;
		if (num2 >= 0f && num2 <= 1f && num3 >= 0f && num3 <= 1f)
		{
			intersection = new Vector2(p1.X + num2 * (p2.X - p1.X), p1.Y + num2 * (p2.Y - p1.Y));
			return true;
		}
		return false;
	}

	public static float SegmentToSegmentDistance(Vector2 seg1Start, Vector2 seg1End, Vector2 seg2Start, Vector2 seg2End)
	{
		if (LineSegmentsIntersect(seg1Start, seg1End, seg2Start, seg2End, out var _))
		{
			return 0f;
		}
		float x = PointToSegmentDistance(seg1Start, seg2Start, seg2End);
		float y = PointToSegmentDistance(seg1End, seg2Start, seg2End);
		float x2 = PointToSegmentDistance(seg2Start, seg1Start, seg1End);
		float y2 = PointToSegmentDistance(seg2End, seg1Start, seg1End);
		return MathF.Min(MathF.Min(x, y), MathF.Min(x2, y2));
	}

	private static float PointToSegmentDistance(Vector2 point, Vector2 segStart, Vector2 segEnd)
	{
		Vector2 vector = segEnd - segStart;
		Vector2 value = point - segStart;
		float num = vector.LengthSquared();
		if (num < 0.0001f)
		{
			return Vector2.Distance(point, segStart);
		}
		float value2 = Vector2.Dot(value, vector) / num;
		value2 = Math.Clamp(value2, 0f, 1f);
		Vector2 value3 = segStart + value2 * vector;
		return Vector2.Distance(point, value3);
	}

	private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 segStart, Vector2 segEnd)
	{
		Vector2 vector = segEnd - segStart;
		float num = vector.LengthSquared();
		if (num < 0.0001f)
		{
			return segStart;
		}
		float num2 = Math.Clamp(Vector2.Dot(point - segStart, vector) / num, 0f, 1f);
		return segStart + num2 * vector;
	}

	private static Vector2 ClosestApproachMidpoint(Vector2 seg1Start, Vector2 seg1End, Vector2 seg2Start, Vector2 seg2End)
	{
		Vector2 bestOnFirst = seg1Start;
		Vector2 bestOnSecond = seg2Start;
		float bestDistanceSquared = float.MaxValue;
		Consider(seg1Start, ClosestPointOnSegment(seg1Start, seg2Start, seg2End));
		Consider(seg1End, ClosestPointOnSegment(seg1End, seg2Start, seg2End));
		Consider(ClosestPointOnSegment(seg2Start, seg1Start, seg1End), seg2Start);
		Consider(ClosestPointOnSegment(seg2End, seg1Start, seg1End), seg2End);
		return (bestOnFirst + bestOnSecond) * 0.5f;
		void Consider(Vector2 pointOnFirst, Vector2 pointOnSecond)
		{
			float num = Vector2.DistanceSquared(pointOnFirst, pointOnSecond);
			if (num < bestDistanceSquared)
			{
				bestDistanceSquared = num;
				bestOnFirst = pointOnFirst;
				bestOnSecond = pointOnSecond;
			}
		}
	}

	public static void SmoothPathInto(Vector2[] path, int pathLength, Vector2[] outputBuffer, int windowRadius, float strength)
	{
		if (pathLength < 3 || windowRadius < 1 || strength <= 0f)
		{
			Array.Copy(path, outputBuffer, pathLength);
			return;
		}
		strength = Math.Clamp(strength, 0f, 1f);
		outputBuffer[0] = path[0];
		outputBuffer[pathLength - 1] = path[pathLength - 1];
		for (int i = 1; i < pathLength - 1; i++)
		{
			Vector2 zero = Vector2.Zero;
			float num = 0f;
			for (int j = -windowRadius; j <= windowRadius; j++)
			{
				int num2 = i + j;
				if (num2 >= 0 && num2 < pathLength)
				{
					float num3 = MathF.Abs(j);
					float num4 = 1f / (1f + num3);
					zero += path[num2] * num4;
					num += num4;
				}
			}
			Vector2 value = zero / num;
			outputBuffer[i] = Vector2.Lerp(path[i], value, strength);
		}
	}

	private static void BlendToReferenceInSteepTerrain(Vector2[] meanderedPoints, int pointsLength, Vector2[] output, Vector2[] referencePathPoints, Func<Vector2, float> heightDifferenceCallback, bool isBraided)
	{
		float num = (isBraided ? WatershedsConfigAccess.BRAIDED_STEEP_TERRAIN_BLEND_STRENGTH : WatershedsConfigAccess.MEANDERING_STEEP_TERRAIN_STRAIGHTENING_STRENGTH);
		float num2 = (isBraided ? WatershedsConfigAccess.BRAIDED_STEEP_TERRAIN_HEIGHT_THRESHOLD : WatershedsConfigAccess.MEANDERING_STEEP_TERRAIN_STRAIGHTENING_HEIGHT_THRESHOLD);
		if (num <= 0f || num2 <= 0f || heightDifferenceCallback == null || referencePathPoints == null || referencePathPoints.Length < 2)
		{
			Array.Copy(meanderedPoints, output, pointsLength);
			return;
		}
		int num3 = referencePathPoints.Length;
		float[] array = ArrayPool<float>.Shared.Rent(num3);
		try
		{
			ComputeCumulativeArcLengths(referencePathPoints, num3, array);
			int cursor = 0;
			float num4 = 0f;
			output[0] = meanderedPoints[0];
			output[pointsLength - 1] = meanderedPoints[pointsLength - 1];
			for (int i = 1; i < pointsLength - 1; i++)
			{
				float num5 = Vector2.Distance(meanderedPoints[i - 1], meanderedPoints[i]);
				num4 += num5;
				float num6 = heightDifferenceCallback(meanderedPoints[i]);
				float num7 = Math.Clamp(num6 / num2, 0f, 1f);
				float num8 = num7 * num;
				if (num8 > 0.001f)
				{
					Vector2 value = SampleAlongPath(referencePathPoints, num3, array, ref cursor, num4);
					output[i] = Vector2.Lerp(meanderedPoints[i], value, num8);
				}
				else
				{
					output[i] = meanderedPoints[i];
				}
			}
		}
		finally
		{
			ArrayPool<float>.Shared.Return(array);
		}
	}

	private static void BlendToOriginalNearMouth(Vector2[] meanderedPoints, int pointsLength, Vector2[] output, Vector2[] originalBezierPoints, float fadeDistance, bool isBraided, float pixelScaleFactor, bool allowDrainMigration, Func<Vector2, float> drainTerrainHeightCallback, float seaLevel, Func<Vector2, Vector2?> shoreTangentCallback, CoastlinePolyline drainCoastline)
	{
		if (fadeDistance <= 0f || originalBezierPoints == null || originalBezierPoints.Length < 2)
		{
			Array.Copy(meanderedPoints, output, pointsLength);
			return;
		}
		Vector2 vector = originalBezierPoints[0];
		float num = (isBraided ? WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS : WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS);
		bool flag = allowDrainMigration && num > 0f;
		Vector2 vector2 = vector;
		if (flag)
		{
			vector2 = FindMigratedDrainPosition(meanderedPoints, pointsLength, originalBezierPoints, fadeDistance, isBraided, pixelScaleFactor, drainTerrainHeightCallback, seaLevel, shoreTangentCallback, drainCoastline);
		}
		output[0] = vector2;
		if (flag)
		{
			Vector2 vector3 = vector2 - meanderedPoints[0];
			float num2 = Math.Clamp(isBraided ? WatershedsConfigAccess.BRAIDED_MOUTH_STRAIGHTENING_STRENGTH : WatershedsConfigAccess.MEANDERING_MOUTH_STRAIGHTENING_STRENGTH, 0f, 1f);
			Vector2 vector4 = vector2 - vector;
			float num3 = 0f;
			for (int i = 1; i < pointsLength; i++)
			{
				num3 += Vector2.Distance(meanderedPoints[i - 1], meanderedPoints[i]);
				if (num3 < fadeDistance)
				{
					float num4 = num3 / fadeDistance;
					float num5 = 1f - num4 * num4 * (3f - 2f * num4);
					Vector2 vector5 = meanderedPoints[i] + vector3 * num5;
					if (num2 > 0f)
					{
						Vector2 value = FindPointAtArcLength(originalBezierPoints, num3) + vector4 * num5;
						output[i] = Vector2.Lerp(vector5, value, num2 * num5);
					}
					else
					{
						output[i] = vector5;
					}
				}
				else
				{
					output[i] = meanderedPoints[i];
				}
			}
			return;
		}
		float num6 = 0f;
		for (int j = 1; j < pointsLength; j++)
		{
			float num7 = Vector2.Distance(meanderedPoints[j - 1], meanderedPoints[j]);
			num6 += num7;
			if (num6 < fadeDistance)
			{
				Vector2 value2 = FindPointAtArcLength(originalBezierPoints, num6);
				float num8 = num6 / fadeDistance;
				float amount = num8 * num8 * (3f - 2f * num8);
				output[j] = Vector2.Lerp(value2, meanderedPoints[j], amount);
			}
			else
			{
				output[j] = meanderedPoints[j];
			}
		}
	}

	private static Vector2 FindMigratedDrainPosition(Vector2[] meanderedPoints, int pointsLength, Vector2[] originalBezierPoints, float fadeDistance, bool isBraided, float pixelScaleFactor, Func<Vector2, float> terrainHeightCallback, float seaLevel, Func<Vector2, Vector2?> shoreTangentCallback, CoastlinePolyline drainCoastline)
	{
		float x = (isBraided ? WatershedsConfigAccess.BRAIDED_DRAIN_MIGRATE_RADIUS : WatershedsConfigAccess.MEANDERING_DRAIN_MIGRATE_RADIUS) * pixelScaleFactor;
		float value = (isBraided ? WatershedsConfigAccess.BRAIDED_SLOWDOWN_INNER_MIGRATE_RADIUS_FRACTION : WatershedsConfigAccess.MEANDERING_SLOWDOWN_INNER_MIGRATE_RADIUS_FRACTION);
		Vector2 vector = originalBezierPoints[0];
		Vector2 vector2 = meanderedPoints[0];
		float num = MathF.Min(x, fadeDistance * 0.8f);
		if (num <= 0.0001f)
		{
			return vector;
		}
		float num2 = num * Math.Clamp(value, 0f, 1f);
		Vector2 vector3 = FindPointAtArcLength(meanderedPoints, pointsLength, fadeDistance);
		Vector2 vector4 = FindPointAtArcLength(originalBezierPoints, fadeDistance);
		Vector2 vector5 = vector + (vector3 - vector4);
		Vector2 vector6 = vector5 - vector2;
		if (drainCoastline != null)
		{
			return MigrateAlongCoast(drainCoastline, vector2, vector6, num, num2, isBraided, terrainHeightCallback, seaLevel);
		}
		if (!TryResolveShoreFrame(vector2, meanderedPoints, pointsLength, fadeDistance, shoreTangentCallback, out var tangent, out var _))
		{
			return vector2;
		}
		float num3 = Vector2.Dot(vector6, tangent);
		Vector2 vector7 = num3 * tangent;
		Vector2 vector8 = vector2 - vector;
		float num4 = vector8.Length();
		if (num4 > 0.0001f)
		{
			Vector2 vector9 = vector8 / num4;
			float num5 = Vector2.Dot(vector7, vector9);
			if (num5 > 0f)
			{
				float num6 = 1f - Smoothstep(num2, num, num4);
				Vector2 vector10 = vector7 - num5 * vector9;
				vector7 = vector10 + num5 * num6 * vector9;
			}
		}
		Vector2 vector11 = vector2 + vector7;
		if (!isBraided && terrainHeightCallback != null && terrainHeightCallback(vector11) > seaLevel)
		{
			vector11 = vector2;
		}
		Vector2 vector12 = vector11 - vector;
		float num7 = vector12.Length();
		if (num7 > num && num7 > 0.0001f)
		{
			vector11 = vector + vector12 / num7 * num;
		}
		return vector11;
	}

	private static Vector2 MigrateAlongCoast(CoastlinePolyline coast, Vector2 currentEndpoint, Vector2 rawMove, float maxArc, float innerArc, bool isBraided, Func<Vector2, float> terrainHeightCallback, float seaLevel)
	{
		float num = coast.ProjectToArcLength(currentEndpoint, out var onCoast, out var tangent);
		float value = Vector2.Dot(value2: new Vector2(0f - tangent.Y, tangent.X), value1: currentEndpoint - onCoast);
		float num2 = Vector2.Dot(rawMove, tangent);
		if (MathF.Abs(num) < 0.0001f || num2 > 0f == num > 0f)
		{
			num2 *= 1f - Smoothstep(innerArc, maxArc, MathF.Abs(num));
		}
		float signedArc = Math.Clamp(num + num2, 0f - maxArc, maxArc);
		float num3 = Math.Clamp(value, 0f - maxArc, maxArc);
		Vector2 vector = coast.PositionAt(signedArc, out var tangent2);
		Vector2 vector2 = new Vector2(0f - tangent2.Y, tangent2.X);
		Vector2 vector3 = vector + vector2 * num3;
		if (!isBraided && terrainHeightCallback != null && terrainHeightCallback(vector3) > seaLevel)
		{
			vector3 = vector;
		}
		return vector3;
	}

	private static bool TryResolveShoreFrame(Vector2 mouth, Vector2[] meanderedPoints, int pointsLength, float fadeDistance, Func<Vector2, Vector2?> shoreTangentCallback, out Vector2 tangent, out Vector2 normal)
	{
		Vector2? vector = shoreTangentCallback?.Invoke(mouth);
		if (vector.HasValue && vector.Value.LengthSquared() > 1E-06f)
		{
			tangent = Vector2.Normalize(vector.Value);
			normal = new Vector2(0f - tangent.Y, tangent.X);
			return true;
		}
		Vector2 value = ComputeNearMouthHeading(meanderedPoints, pointsLength, fadeDistance);
		if (value.LengthSquared() > 1E-06f)
		{
			normal = Vector2.Normalize(value);
			tangent = new Vector2(0f - normal.Y, normal.X);
			return true;
		}
		tangent = Vector2.Zero;
		normal = Vector2.Zero;
		return false;
	}

	private static Vector2 ComputeNearMouthHeading(Vector2[] meanderedPoints, int pointsLength, float lookAhead)
	{
		if (pointsLength < 2)
		{
			return Vector2.Zero;
		}
		Vector2 vector = meanderedPoints[0];
		Vector2 vector2 = FindPointAtArcLength(meanderedPoints, pointsLength, lookAhead);
		return vector2 - vector;
	}

	private static float Smoothstep(float edge0, float edge1, float x)
	{
		if (edge1 - edge0 < 0.0001f)
		{
			if (!(x >= edge1))
			{
				return 0f;
			}
			return 1f;
		}
		float num = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
		return num * num * (3f - 2f * num);
	}

	private static void BlendToOriginalNearSource(Vector2[] meanderedPoints, int pointsLength, Vector2[] output, Vector2[] originalBezierPoints, float fadeDistance)
	{
		if (fadeDistance <= 0f || originalBezierPoints == null || originalBezierPoints.Length < 2)
		{
			Array.Copy(meanderedPoints, output, pointsLength);
			return;
		}
		float num = 0f;
		for (int num2 = pointsLength - 1; num2 > 0; num2--)
		{
			num += Vector2.Distance(meanderedPoints[num2], meanderedPoints[num2 - 1]);
		}
		output[pointsLength - 1] = originalBezierPoints[^1];
		float num3 = 0f;
		for (int num4 = pointsLength - 2; num4 >= 0; num4--)
		{
			float num5 = Vector2.Distance(meanderedPoints[num4 + 1], meanderedPoints[num4]);
			num3 += num5;
			if (num3 < fadeDistance)
			{
				Vector2 value = FindPointAtArcLengthFromEnd(originalBezierPoints, num3);
				float num6 = num3 / fadeDistance;
				float amount = num6 * num6 * (3f - 2f * num6);
				output[num4] = Vector2.Lerp(value, meanderedPoints[num4], amount);
			}
			else
			{
				output[num4] = meanderedPoints[num4];
			}
		}
	}

	private static Vector2 FindPointAtArcLengthFromEnd(Vector2[] points, float targetArcLength)
	{
		if (points.Length < 2)
		{
			return points[^1];
		}
		float num = 0f;
		for (int num2 = points.Length - 1; num2 > 0; num2--)
		{
			float num3 = Vector2.Distance(points[num2], points[num2 - 1]);
			float num4 = num + num3;
			if (num4 >= targetArcLength)
			{
				float num5 = targetArcLength - num;
				float amount = ((num3 > 0.0001f) ? (num5 / num3) : 0f);
				return Vector2.Lerp(points[num2], points[num2 - 1], amount);
			}
			num = num4;
		}
		return points[0];
	}

	private static void ComputeCumulativeArcLengths(Vector2[] points, int length, float[] cumulative)
	{
		cumulative[0] = 0f;
		for (int i = 1; i < length; i++)
		{
			cumulative[i] = cumulative[i - 1] + Vector2.Distance(points[i - 1], points[i]);
		}
	}

	private static Vector2 SampleAlongPath(Vector2[] points, int length, float[] cumulative, ref int cursor, float targetArcLength)
	{
		if (length < 2)
		{
			return points[0];
		}
		while (cursor < length - 1 && cumulative[cursor + 1] < targetArcLength)
		{
			cursor++;
		}
		if (cursor >= length - 1)
		{
			return points[length - 1];
		}
		float num = cumulative[cursor];
		float num2 = cumulative[cursor + 1] - num;
		float amount = ((num2 > 0.0001f) ? ((targetArcLength - num) / num2) : 0f);
		return Vector2.Lerp(points[cursor], points[cursor + 1], amount);
	}

	private static Vector2 FindPointAtArcLength(Vector2[] points, int pointsLength, float targetArcLength)
	{
		if (pointsLength < 2)
		{
			return points[0];
		}
		float num = 0f;
		for (int i = 1; i < pointsLength; i++)
		{
			float num2 = Vector2.Distance(points[i - 1], points[i]);
			float num3 = num + num2;
			if (num3 >= targetArcLength)
			{
				float num4 = targetArcLength - num;
				float amount = ((num2 > 0.0001f) ? (num4 / num2) : 0f);
				return Vector2.Lerp(points[i - 1], points[i], amount);
			}
			num = num3;
		}
		return points[pointsLength - 1];
	}

	private static Vector2 FindPointAtArcLength(Vector2[] points, float targetArcLength)
	{
		if (points.Length < 2)
		{
			return points[0];
		}
		float num = 0f;
		for (int i = 1; i < points.Length; i++)
		{
			float num2 = Vector2.Distance(points[i - 1], points[i]);
			float num3 = num + num2;
			if (num3 >= targetArcLength)
			{
				float num4 = targetArcLength - num;
				float amount = ((num2 > 0.0001f) ? (num4 / num2) : 0f);
				return Vector2.Lerp(points[i - 1], points[i], amount);
			}
			num = num3;
		}
		return points[^1];
	}
}
