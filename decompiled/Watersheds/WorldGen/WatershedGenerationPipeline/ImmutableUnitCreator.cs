using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public static class ImmutableUnitCreator
{
	public static SlopeSampleData CreateSlopeSampleData(MapCoordinate lowestSampledPoint, WaterFlowCommon.FlowStage slopeSampleFlowStage, bool isTerrainTooRough, int heightRange, int[] sampleHeights, MapCoordinate[] sampleWorldCoordinates)
	{
		return new SlopeSampleData
		{
			LowestSampledPointOnChunk = lowestSampledPoint,
			SlopeSampleFlowStage = slopeSampleFlowStage,
			IsTerrainTooRoughForStreams = isTerrainTooRough,
			HeightRange = heightRange,
			SampleHeights = sampleHeights,
			SampleWorldCoordinates = sampleWorldCoordinates
		};
	}

	public static DrainPressureData CreateDrainPressureData(WaterFlowCommon.FlowStage drainPressureFlowStage, ClosestDrainChunk? closestDrainChunk, int chunkDistanceSearched)
	{
		return new DrainPressureData
		{
			DrainchunkPressureFlowStage = drainPressureFlowStage,
			ClosestDrainChunk = closestDrainChunk,
			ChunkDistanceSearchedForNearbyDrain = chunkDistanceSearched
		};
	}

	public static WaterFlowData CreateWaterFlowData()
	{
		return new WaterFlowData(initialize: true);
	}
}
