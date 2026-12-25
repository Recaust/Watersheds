using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class ProfilingData
{
	public double TotalGenerationTimeMs { get; set; }

	public double BlendLayersTimeMs { get; set; }

	public double MainStreamProcessingTimeMs { get; set; }

	public double LockstepMeanderingTimeMs { get; set; }

	public int MainStreamChunksCount { get; set; }

	public int DrainCoordinateX { get; set; }

	public int DrainCoordinateZ { get; set; }

	public bool LoadedFromDisk { get; set; }

	public CurveGeometrySummary CurveGeometry { get; set; }

	public DateTime GenerationStartTime { get; set; }

	public DateTime GenerationEndTime { get; set; }

	public BlendLayersProfilingData BlendLayersDetail { get; set; }

	public StreamProfilingData MainStreamDetail { get; set; }

	public MeanderingProfilingData LockstepMeanderingDetail { get; set; }

	public string GetProfilingReport()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("StreamMap Profiling Report:");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder2);
		handler.AppendLiteral("  Drain chunk: (");
		handler.AppendFormatted(DrainCoordinateX);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(DrainCoordinateZ);
		handler.AppendLiteral(")");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder2);
		handler.AppendLiteral("  Built: ");
		handler.AppendFormatted(LoadedFromDisk ? "loaded from disk (generation timings below are unavailable)" : "generated this session");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
		handler.AppendLiteral("  Main stream chunks: ");
		handler.AppendFormatted(MainStreamChunksCount);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(27, 1, stringBuilder2);
		handler.AppendLiteral("  Total generation time: ");
		handler.AppendFormatted(TotalGenerationTimeMs, "F2");
		handler.AppendLiteral("ms");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder2);
		handler.AppendLiteral("  Generated at: ");
		handler.AppendFormatted(GenerationStartTime, "yyyy-MM-dd HH:mm:ss.fff");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder.AppendLine();
		AppendCurveGeometry(stringBuilder);
		if (BlendLayersDetail != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 2, stringBuilder2);
			handler.AppendLiteral("  BlendLayers: ");
			handler.AppendFormatted(BlendLayersTimeMs, "F2");
			handler.AppendLiteral("ms (");
			handler.AppendFormatted(BlendLayersTimeMs / TotalGenerationTimeMs * 100.0, "F1");
			handler.AppendLiteral("%)");
			stringBuilder8.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder2);
			handler.AppendLiteral("    Parallel blending loop: ");
			handler.AppendFormatted(BlendLayersDetail.ParallelBlendingLoopTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder9.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder10 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder2);
			handler.AppendLiteral("      Main stream sampling: ");
			handler.AppendFormatted(BlendLayersDetail.MainStreamSamplingTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder10.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("    Layer creation: ");
			handler.AppendFormatted(BlendLayersDetail.LayerCreationTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder11.AppendLine(ref handler);
			stringBuilder.AppendLine();
		}
		if (MainStreamDetail != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder12 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(32, 2, stringBuilder2);
			handler.AppendLiteral("  Main Stream Processing: ");
			handler.AppendFormatted(MainStreamProcessingTimeMs, "F2");
			handler.AppendLiteral("ms (");
			handler.AppendFormatted(MainStreamProcessingTimeMs / TotalGenerationTimeMs * 100.0, "F1");
			handler.AppendLiteral("%)");
			stringBuilder12.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder13 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
			handler.AppendLiteral("    Chunk points: ");
			handler.AppendFormatted(MainStreamDetail.ChunkPointsTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder13.AppendLine(ref handler);
			if (MainStreamDetail.CurveGeneration != null)
			{
				double value = MainStreamDetail.CurveGeneration.BezierComputationTimeMs + (MainStreamDetail.CurveGeneration.Meandering?.IterationTimesMs.Sum() ?? 0.0);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder14 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
				handler.AppendLiteral("    Curve generation: ");
				handler.AppendFormatted(value, "F2");
				handler.AppendLiteral("ms");
				stringBuilder14.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder15 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
				handler.AppendLiteral("      Base Bezier: ");
				handler.AppendFormatted(MainStreamDetail.CurveGeneration.BezierComputationTimeMs, "F2");
				handler.AppendLiteral("ms");
				stringBuilder15.AppendLine(ref handler);
				if (MainStreamDetail.CurveGeneration.Meandering != null && MainStreamDetail.CurveGeneration.Meandering.IterationTimesMs.Count > 0)
				{
					double value2 = MainStreamDetail.CurveGeneration.Meandering.IterationTimesMs.Sum();
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder16 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
					handler.AppendLiteral("      Meandering: ");
					handler.AppendFormatted(value2, "F2");
					handler.AppendLiteral("ms");
					stringBuilder16.AppendLine(ref handler);
					for (int i = 0; i < MainStreamDetail.CurveGeneration.Meandering.IterationTimesMs.Count; i++)
					{
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder17 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(22, 2, stringBuilder2);
						handler.AppendLiteral("        Iteration ");
						handler.AppendFormatted(i + 1);
						handler.AppendLiteral(": ");
						handler.AppendFormatted(MainStreamDetail.CurveGeneration.Meandering.IterationTimesMs[i], "F2");
						handler.AppendLiteral("ms");
						stringBuilder17.AppendLine(ref handler);
					}
					stringBuilder.AppendLine("        --- Method breakdown (summed across iterations): ---");
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder18 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(27, 1, stringBuilder2);
					handler.AppendLiteral("        Sine generation: ");
					handler.AppendFormatted(MainStreamDetail.CurveGeneration.Meandering.SineGenerationTimeMs, "F2");
					handler.AppendLiteral("ms");
					stringBuilder18.AppendLine(ref handler);
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder19 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
					handler.AppendLiteral("        Bitangent displacement: ");
					handler.AppendFormatted(MainStreamDetail.CurveGeneration.Meandering.BitangentDisplacementTimeMs, "F2");
					handler.AppendLiteral("ms");
					stringBuilder19.AppendLine(ref handler);
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder20 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
					handler.AppendLiteral("        Oxbow cutoff: ");
					handler.AppendFormatted(MainStreamDetail.CurveGeneration.Meandering.OxbowCutoffTimeMs, "F2");
					handler.AppendLiteral("ms");
					stringBuilder20.AppendLine(ref handler);
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder21 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
					handler.AppendLiteral("        Smoothing: ");
					handler.AppendFormatted(MainStreamDetail.CurveGeneration.Meandering.SmoothingTimeMs, "F2");
					handler.AppendLiteral("ms");
					stringBuilder21.AppendLine(ref handler);
				}
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder22 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
			handler.AppendLiteral("    Distances: ");
			handler.AppendFormatted(MainStreamDetail.DistanceCalculationTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder22.AppendLine(ref handler);
			if (MainStreamDetail.LayerComputation != null)
			{
				double value3 = MainStreamDetail.LayerComputation.StampingTimeMs + MainStreamDetail.LayerComputation.StreamMouthLayerTimeMs;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder23 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
				handler.AppendLiteral("    Layer computation: ");
				handler.AppendFormatted(value3, "F2");
				handler.AppendLiteral("ms");
				stringBuilder23.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder24 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
				handler.AppendLiteral("      Stamping: ");
				handler.AppendFormatted(MainStreamDetail.LayerComputation.StampingTimeMs, "F2");
				handler.AppendLiteral("ms");
				stringBuilder24.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder25 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
				handler.AppendLiteral("      Stream mouth: ");
				handler.AppendFormatted(MainStreamDetail.LayerComputation.StreamMouthLayerTimeMs, "F2");
				handler.AppendLiteral("ms");
				stringBuilder25.AppendLine(ref handler);
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder26 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("    Terrain sampling: ");
			handler.AppendFormatted(MainStreamDetail.TerrainSamplingTimeMs, "F2");
			handler.AppendLiteral("ms");
			stringBuilder26.AppendLine(ref handler);
			stringBuilder.AppendLine();
		}
		return stringBuilder.ToString();
	}

	private void AppendCurveGeometry(StringBuilder report)
	{
		CurveGeometrySummary curveGeometry = CurveGeometry;
		if (curveGeometry == null)
		{
			report.AppendLine("  Curve geometry: unavailable (no course data captured)");
			report.AppendLine();
			return;
		}
		report.AppendLine("  Curve geometry (final course; point 0 = mouth, last point = source):");
		StringBuilder stringBuilder = report;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder);
		handler.AppendLiteral("    Curve points: ");
		handler.AppendFormatted(curveGeometry.CurvePointCount);
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(56, 2, stringBuilder);
		handler.AppendLiteral("    Map size: ");
		handler.AppendFormatted(curveGeometry.MapWidthPixels);
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(curveGeometry.MapHeightPixels);
		handler.AppendLiteral(" px (pixel (0,0) = map top-left corner)");
		stringBuilder3.AppendLine(ref handler);
		if (curveGeometry.CurvePointCount == 0)
		{
			report.AppendLine("    (empty course)");
			report.AppendLine();
			return;
		}
		stringBuilder = report;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 2, stringBuilder);
		handler.AppendLiteral("    Mouth:  World(");
		handler.AppendFormatted(curveGeometry.MouthWorld.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(curveGeometry.MouthWorld.Z);
		handler.AppendLiteral(")");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 2, stringBuilder);
		handler.AppendLiteral("    Source: World(");
		handler.AppendFormatted(curveGeometry.SourceWorld.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(curveGeometry.SourceWorld.Z);
		handler.AppendLiteral(")");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(34, 4, stringBuilder);
		handler.AppendLiteral("    Pixel bounds: X[");
		handler.AppendFormatted(curveGeometry.MinPixelX, "F1");
		handler.AppendLiteral(" .. ");
		handler.AppendFormatted(curveGeometry.MaxPixelX, "F1");
		handler.AppendLiteral("]  Z[");
		handler.AppendFormatted(curveGeometry.MinPixelZ, "F1");
		handler.AppendLiteral(" .. ");
		handler.AppendFormatted(curveGeometry.MaxPixelZ, "F1");
		handler.AppendLiteral("]");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(63, 3, stringBuilder);
		handler.AppendLiteral("    Largest jump between consecutive points: ");
		handler.AppendFormatted(curveGeometry.LargestSegmentLengthPixels, "F1");
		handler.AppendLiteral(" px ");
		handler.AppendLiteral("(point #");
		handler.AppendFormatted(curveGeometry.LargestSegmentStartIndex);
		handler.AppendLiteral(" -> #");
		handler.AppendFormatted(curveGeometry.LargestSegmentStartIndex + 1);
		handler.AppendLiteral(")");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 4, stringBuilder);
		handler.AppendLiteral("      from World(");
		handler.AppendFormatted(curveGeometry.LargestSegmentFromWorld.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(curveGeometry.LargestSegmentFromWorld.Z);
		handler.AppendLiteral(") ");
		handler.AppendLiteral("to World(");
		handler.AppendFormatted(curveGeometry.LargestSegmentToWorld.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(curveGeometry.LargestSegmentToWorld.Z);
		handler.AppendLiteral(")");
		stringBuilder8.AppendLine(ref handler);
		if (curveGeometry.NonFinitePointCount > 0)
		{
			stringBuilder = report;
			StringBuilder stringBuilder9 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder);
			handler.AppendLiteral("    Non-finite (NaN/Inf) points: ");
			handler.AppendFormatted(curveGeometry.NonFinitePointCount);
			stringBuilder9.AppendLine(ref handler);
		}
		if (curveGeometry.OffMapPointCount > 0)
		{
			stringBuilder = report;
			StringBuilder stringBuilder10 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(35, 1, stringBuilder);
			handler.AppendLiteral("    Points outside the map bounds: ");
			handler.AppendFormatted(curveGeometry.OffMapPointCount);
			stringBuilder10.AppendLine(ref handler);
		}
		if (curveGeometry.NearCornerPointCount > 0)
		{
			stringBuilder = report;
			StringBuilder stringBuilder11 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(44, 1, stringBuilder);
			handler.AppendLiteral("    Points sitting on the map corner (0,0): ");
			handler.AppendFormatted(curveGeometry.NearCornerPointCount);
			stringBuilder11.AppendLine(ref handler);
		}
		AppendCurveAnomalyVerdict(report, curveGeometry);
		report.AppendLine();
	}

	private static void AppendCurveAnomalyVerdict(StringBuilder report, CurveGeometrySummary geometry)
	{
		List<string> list = new List<string>();
		if (geometry.NonFinitePointCount > 0)
		{
			list.Add($"{geometry.NonFinitePointCount} non-finite point(s)");
		}
		if (geometry.NearCornerPointCount > 0)
		{
			list.Add($"{geometry.NearCornerPointCount} point(s) snapped to the (0,0) corner");
		}
		if (geometry.OffMapPointCount > 0)
		{
			list.Add($"{geometry.OffMapPointCount} point(s) outside the map");
		}
		float num = 0.25f * MathF.Max(geometry.MapWidthPixels, geometry.MapHeightPixels);
		if (num > 0f && geometry.LargestSegmentLengthPixels > num)
		{
			list.Add($"a {geometry.LargestSegmentLengthPixels:F0} px jump (> 1/4 of the map) at point #{geometry.LargestSegmentStartIndex}");
		}
		if (list.Count == 0)
		{
			report.AppendLine("    Verdict: course looks healthy (follows its chunk path, no stray points).");
			return;
		}
		report.AppendLine("    >>> VERDICT: course is GLITCHED -- it does not follow its chunk path: " + string.Join("; ", list) + ".");
		report.AppendLine("    >>> The course stretches away from the intended path (typically toward the (0,0) map corner).");
	}
}
