using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Massive;

public class MassiveSlopeSampleStage(GenTerraSampler terrainSampler, int worldSeed) : WatershedGenStage<MassiveChunkMapCoordinate, MassiveWatershedChunk>
{
	private const double QuasirandomRatio = 1.324717957244746;

	private WatershedGeneration watershedGeneration;

	private MassiveChunkMapCoordinate chunkCoordinate;

	public override TryCompleteStageResult TryCompleteStage(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		this.chunkCoordinate = chunkCoordinate;
		MassiveWatershedChunk massive = watershedGeneration.chunkStorage.GetMassive((X: chunkCoordinate.X, Z: chunkCoordinate.Z));
		if (massive != null)
		{
			massive.SkipToWorkUnit(WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
			return TryCompleteStageResult.Completed;
		}
		try
		{
			return CreateAndProcessMassiveChunk();
		}
		catch (Exception originalException)
		{
			throw CreateDetailedException(originalException);
		}
	}

	private TryCompleteStageResult CreateAndProcessMassiveChunk()
	{
		MassiveSamplePlan? massiveSamplePlan = MassiveScaleSampleCoordinator.CalculateSamplePlan(chunkCoordinate, worldSeed);
		List<SamplePosition> samplePositions = ((!massiveSamplePlan.HasValue) ? GenerateMassiveSamplePositions(chunkCoordinate, worldSeed) : massiveSamplePlan.Value.SelectedForMassive.ToList());
		Dictionary<SamplePosition, int> preErosionHeights = terrainSampler.SampleTerrainHeightsBatch(samplePositions);
		preErosionHeights = terrainSampler.ApplyErosionToHeights(preErosionHeights);
		SampledTerrainSummary sampledTerrainSummary = SampledTerrainSummary.Measure(preErosionHeights);
		bool isTerrainTooRough = sampledTerrainSummary.IsTooRough(WatershedsConfigAccess.MASSIVE_CHUNK_ROUGHNESS_THRESHOLD);
		bool isOceanDrain = IsDrainInOcean(chunkCoordinate);
		Slope slope = new Slope(0.0, 0.0, sampledTerrainSummary.MedianHeight);
		SlopeSampleData slopeSampleData = ImmutableUnitCreator.CreateSlopeSampleData(sampledTerrainSummary.LowestPoint, new WaterFlowCommon.FlowStage(slope, 0, 0.0), isTerrainTooRough, sampledTerrainSummary.HeightRange, null, null);
		MassiveWatershedChunk massiveWatershedChunk = new MassiveWatershedChunk(chunkCoordinate, watershedGeneration, slopeSampleData, isOceanDrain);
		if (massiveSamplePlan.HasValue)
		{
			massiveWatershedChunk.InheritableSampleData = new InheritableSampleData
			{
				AllPositionsByQuadrant = new Dictionary<QuadrantIndex, List<SamplePosition>>(massiveSamplePlan.Value.AllByQuadrant),
				SampledHeights = preErosionHeights
			};
		}
		massiveWatershedChunk.PublishNewChunk(WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return TryCompleteStageResult.Completed;
	}

	private static List<SamplePosition> GenerateMassiveSamplePositions(MassiveChunkMapCoordinate coordinate, int seed)
	{
		int num = 128;
		double num2 = (double)num / 1.324717957244746;
		double num3 = (double)num / 1.754877666246693;
		int tERRAIN_SAMPLES_PER_CHUNK = WatershedsConfigAccess.TERRAIN_SAMPLES_PER_CHUNK;
		Random random = new Random(seed + coordinate.X + coordinate.Z);
		int num4 = random.Next(0, num - 1);
		WorldMapCoordinate worldMapCoordinate = coordinate.ToWorldCoordinate();
		List<SamplePosition> list = new List<SamplePosition>(tERRAIN_SAMPLES_PER_CHUNK);
		for (int i = 1 + num4; i <= tERRAIN_SAMPLES_PER_CHUNK + num4; i++)
		{
			int num5 = (int)((double)(num / 2) + num2 * (double)i) % num;
			int num6 = (int)((double)(num / 2) + num3 * (double)i) % num;
			list.Add(new SamplePosition(worldMapCoordinate.X + num5, worldMapCoordinate.Z + num6, QuadrantIndex.NW));
		}
		return list;
	}

	private static bool IsDrainInOcean(MassiveChunkMapCoordinate coordinate)
	{
		MapLayerBase mapLayerBase = WatershedsMod.Instance?.OceanDepthGenerator;
		if (mapLayerBase == null)
		{
			return false;
		}
		int oceanMapScale = TerraGenConfig.oceanMapScale;
		int num = 128;
		int xCoord = coordinate.X * num / oceanMapScale;
		int zCoord = coordinate.Z * num / oceanMapScale;
		int num2 = Math.Max(1, num / oceanMapScale);
		int[] array;
		lock (mapLayerBase)
		{
			array = mapLayerBase.GenLayer(xCoord, zCoord, num2, num2);
		}
		if (array.Length == 0)
		{
			return false;
		}
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] >= 1)
			{
				return true;
			}
		}
		return false;
	}

	public static RawSlopeGenerationResult? TryGenerateRawMassiveChunkSlope(MassiveChunkMapCoordinate chunkCoordinate, GenTerraSampler terrainSampler, int worldSeed)
	{
		ArgumentNullException.ThrowIfNull(terrainSampler, "terrainSampler");
		List<SamplePosition> samplePositions = GenerateMassiveSamplePositions(chunkCoordinate, worldSeed);
		Dictionary<SamplePosition, int> preErosionHeights = terrainSampler.SampleTerrainHeightsBatch(samplePositions);
		preErosionHeights = terrainSampler.ApplyErosionToHeights(preErosionHeights);
		SampledTerrainSummary sampledTerrainSummary = SampledTerrainSummary.Measure(preErosionHeights);
		bool isRough = sampledTerrainSummary.IsTooRough(WatershedsConfigAccess.MASSIVE_CHUNK_ROUGHNESS_THRESHOLD);
		Slope chunkSlope = sampledTerrainSummary.FitChunkSlope(chunkCoordinate.GetCenterWorldCoordinate());
		return sampledTerrainSummary.ToRawSlopeResult(chunkSlope, isRough);
	}

	private Exception CreateDetailedException(Exception originalException)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(67, 2, stringBuilder2);
		handler.AppendLiteral("Failed to complete massive slope sampling stage for chunk at X:");
		handler.AppendFormatted(chunkCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(chunkCoordinate.Z);
		StringBuilder stringBuilder3 = stringBuilder2.AppendLine(ref handler);
		StringBuilder.AppendInterpolatedStringHandler handler2 = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder3);
		handler2.AppendLiteral("Error: ");
		handler2.AppendFormatted(originalException.Message);
		StringBuilder stringBuilder4 = stringBuilder3.AppendLine(ref handler2);
		StringBuilder.AppendInterpolatedStringHandler handler3 = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder4);
		handler3.AppendLiteral("Stack trace: ");
		handler3.AppendFormatted(originalException.StackTrace);
		stringBuilder4.AppendLine(ref handler3);
		return new Exception(stringBuilder.ToString(), originalException);
	}
}
