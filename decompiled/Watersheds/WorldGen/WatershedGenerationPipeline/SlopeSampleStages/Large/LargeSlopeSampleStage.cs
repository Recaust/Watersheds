using System;
using System.Collections.Generic;
using System.Text;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Large;

public class LargeSlopeSampleStage(GenTerraSampler terrainSampler, int worldSeed) : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	private const double MAX_SLOPE_STEEPNESS = 15.0;

	private WatershedGeneration watershedGeneration;

	private LargeChunkMapCoordinate chunkCoordinate;

	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		this.chunkCoordinate = chunkCoordinate;
		if (HasChunkAlreadyCompleted())
		{
			return TryCompleteStageResult.Completed;
		}
		try
		{
			return CreateAndProcessLargeChunk();
		}
		catch (Exception originalException)
		{
			throw CreateDetailedException(originalException);
		}
	}

	private bool HasChunkAlreadyCompleted()
	{
		if (watershedGeneration.TryFindLargeChunkWithCoordinates(chunkCoordinate, out var largeChunk) != TryFindChunkResult.Found)
		{
			return false;
		}
		largeChunk.SkipToWorkUnit(WorkUnitDefinitions.LARGE_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return true;
	}

	private TryCompleteStageResult CreateAndProcessLargeChunk()
	{
		if (!WatershedsMod.IsWilderlandsSeaLevelLoaded && IsLargeOceanChunk() && !CoveringMassiveChunkIsLand())
		{
			return CreateOceanDrainChunk();
		}
		DualScaleSamplePlan dualScaleSamplePlan = DualScaleSampleCoordinator.CalculateSamplePlan(chunkCoordinate, worldSeed);
		Dictionary<SamplePosition, int> sampledHeights = SampleSelectedHeightsWithInheritance(dualScaleSamplePlan.SelectedForLarge);
		SampledTerrainSummary sampledTerrainSummary = SampledTerrainSummary.Measure(sampledHeights);
		bool isTerrainTooRough = sampledTerrainSummary.IsTooRough(WatershedsConfigAccess.LARGE_CHUNK_ROUGHNESS_THRESHOLD);
		Slope slope = sampledTerrainSummary.FitChunkSlope(chunkCoordinate.GetCenterWorldCoordinate());
		float num = Math.Clamp((float)slope.Magnitude, 0f, 15f);
		SlopeSampleData slopeSampleData = ImmutableUnitCreator.CreateSlopeSampleData(sampledTerrainSummary.LowestPoint, new WaterFlowCommon.FlowStage(slope, 0, num), isTerrainTooRough, sampledTerrainSummary.HeightRange, null, null);
		InheritableSampleData inheritableSampleData = new InheritableSampleData
		{
			AllPositionsByQuadrant = new Dictionary<QuadrantIndex, List<SamplePosition>>(dualScaleSamplePlan.AllByQuadrant),
			SampledHeights = sampledHeights
		};
		LargeWatershedChunk largeWatershedChunk = new LargeWatershedChunk(chunkCoordinate, watershedGeneration, slopeSampleData)
		{
			InheritableSampleData = inheritableSampleData
		};
		largeWatershedChunk.PublishNewChunk(WorkUnitDefinitions.LARGE_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return TryCompleteStageResult.Completed;
	}

	private Dictionary<SamplePosition, int> SampleSelectedHeightsWithInheritance(IReadOnlyList<SamplePosition> positions)
	{
		Dictionary<SamplePosition, int> inheritableMassiveHeights = GetInheritableMassiveHeights();
		Dictionary<SamplePosition, int> dictionary = new Dictionary<SamplePosition, int>(positions.Count);
		List<SamplePosition> list = new List<SamplePosition>();
		foreach (SamplePosition position in positions)
		{
			if (inheritableMassiveHeights != null && inheritableMassiveHeights.TryGetValue(position, out var value))
			{
				dictionary[position] = value;
			}
			else
			{
				list.Add(position);
			}
		}
		if (list.Count > 0)
		{
			Dictionary<SamplePosition, int> preErosionHeights = terrainSampler.SampleTerrainHeightsBatch(list);
			preErosionHeights = terrainSampler.ApplyErosionToHeights(preErosionHeights);
			foreach (KeyValuePair<SamplePosition, int> item in preErosionHeights)
			{
				dictionary[item.Key] = item.Value;
			}
		}
		return dictionary;
	}

	private Dictionary<SamplePosition, int> GetInheritableMassiveHeights()
	{
		if (!WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			return null;
		}
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = chunkCoordinate.ToMassiveChunkCoordinate();
		return watershedGeneration.chunkStorage.GetMassive((X: massiveChunkMapCoordinate.X, Z: massiveChunkMapCoordinate.Z))?.InheritableSampleData?.SampledHeights;
	}

	private bool CoveringMassiveChunkIsLand()
	{
		if (!WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			return false;
		}
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = chunkCoordinate.ToMassiveChunkCoordinate();
		MassiveWatershedChunk massiveWatershedChunk = watershedGeneration.EnsureMassiveChunkAtStage(massiveChunkMapCoordinate.X, massiveChunkMapCoordinate.Z, GenerationStage.MassiveSlopeSample);
		if (massiveWatershedChunk != null)
		{
			return !massiveWatershedChunk.IsDrain();
		}
		return false;
	}

	private bool IsLargeOceanChunk()
	{
		int dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD = WatershedsConfigAccess.DRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD;
		int num = 64;
		int num2 = chunkCoordinate.X * num;
		int num3 = chunkCoordinate.Z * num;
		int worldX = num2 + num - 1;
		int worldZ = num3 + num - 1;
		int worldX2 = num2 + num / 2;
		int worldZ2 = num3 + num / 2;
		if (Mapping.SampleOceanOpacity(num2, num3) >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD && Mapping.SampleOceanOpacity(worldX, num3) >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD && Mapping.SampleOceanOpacity(num2, worldZ) >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD && Mapping.SampleOceanOpacity(worldX, worldZ) >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD)
		{
			return Mapping.SampleOceanOpacity(worldX2, worldZ2) >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD;
		}
		return false;
	}

	private TryCompleteStageResult CreateOceanDrainChunk()
	{
		DualScaleSamplePlan dualScaleSamplePlan = DualScaleSampleCoordinator.CalculateSamplePlan(chunkCoordinate, worldSeed);
		int num = 1;
		WorldMapCoordinate centerWorldCoordinate = chunkCoordinate.GetCenterWorldCoordinate();
		MapCoordinate lowestSampledPoint = new MapCoordinate(centerWorldCoordinate.X, centerWorldCoordinate.Z);
		Slope slope = new Slope(0.0, 0.0, num);
		SlopeSampleData slopeSampleData = ImmutableUnitCreator.CreateSlopeSampleData(lowestSampledPoint, new WaterFlowCommon.FlowStage(slope, 0, 0.0), isTerrainTooRough: false, 0, null, null);
		Dictionary<SamplePosition, int> dictionary = new Dictionary<SamplePosition, int>();
		foreach (KeyValuePair<QuadrantIndex, List<SamplePosition>> item in dualScaleSamplePlan.AllByQuadrant)
		{
			foreach (SamplePosition item2 in item.Value)
			{
				dictionary[item2] = num;
			}
		}
		InheritableSampleData inheritableSampleData = new InheritableSampleData
		{
			AllPositionsByQuadrant = new Dictionary<QuadrantIndex, List<SamplePosition>>(dualScaleSamplePlan.AllByQuadrant),
			SampledHeights = dictionary
		};
		LargeWatershedChunk largeWatershedChunk = new LargeWatershedChunk(chunkCoordinate, watershedGeneration, slopeSampleData)
		{
			InheritableSampleData = inheritableSampleData
		};
		largeWatershedChunk.PublishNewChunk(WorkUnitDefinitions.LARGE_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return TryCompleteStageResult.Completed;
	}

	private Exception CreateDetailedException(Exception originalException)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(65, 2, stringBuilder2);
		handler.AppendLiteral("Failed to complete large slope sampling stage for chunk at X:");
		handler.AppendFormatted(chunkCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(chunkCoordinate.Z);
		StringBuilder stringBuilder3 = stringBuilder2.AppendLine(ref handler);
		StringBuilder stringBuilder4 = stringBuilder3;
		StringBuilder.AppendInterpolatedStringHandler handler2 = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder3);
		handler2.AppendLiteral("Error: ");
		handler2.AppendFormatted(originalException.Message);
		StringBuilder stringBuilder5 = stringBuilder4.AppendLine(ref handler2);
		StringBuilder stringBuilder6 = stringBuilder5;
		StringBuilder.AppendInterpolatedStringHandler handler3 = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder5);
		handler3.AppendLiteral("Stack trace: ");
		handler3.AppendFormatted(originalException.StackTrace);
		stringBuilder6.AppendLine(ref handler3);
		if (originalException.InnerException != null)
		{
			stringBuilder3 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder3;
			handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder3);
			handler.AppendLiteral("Inner exception: ");
			handler.AppendFormatted(originalException.InnerException.Message);
			stringBuilder5 = stringBuilder7.AppendLine(ref handler);
			StringBuilder stringBuilder8 = stringBuilder5;
			handler2 = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder5);
			handler2.AppendLiteral("Inner stack trace: ");
			handler2.AppendFormatted(originalException.InnerException.StackTrace);
			stringBuilder8.AppendLine(ref handler2);
		}
		return new Exception(stringBuilder.ToString(), originalException);
	}

	public static RawSlopeGenerationResult? TryGenerateRawLargeChunkSlope(LargeChunkMapCoordinate chunkCoordinate, GenTerraSampler terrainSampler, int worldSeed)
	{
		ArgumentNullException.ThrowIfNull(terrainSampler, "terrainSampler");
		Dictionary<SamplePosition, int> preErosionHeights = terrainSampler.SampleTerrainHeightsBatch(DualScaleSampleCoordinator.CalculateSamplePlan(chunkCoordinate, worldSeed).SelectedForLarge);
		preErosionHeights = terrainSampler.ApplyErosionToHeights(preErosionHeights);
		SampledTerrainSummary sampledTerrainSummary = SampledTerrainSummary.Measure(preErosionHeights);
		bool isRough = sampledTerrainSummary.IsTooRough(WatershedsConfigAccess.LARGE_CHUNK_ROUGHNESS_THRESHOLD);
		Slope chunkSlope = sampledTerrainSummary.FitChunkSlope(chunkCoordinate.GetCenterWorldCoordinate());
		return sampledTerrainSummary.ToRawSlopeResult(chunkSlope, isRough);
	}
}
