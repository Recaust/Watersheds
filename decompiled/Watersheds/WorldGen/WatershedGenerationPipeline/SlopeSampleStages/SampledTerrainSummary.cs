using System.Collections.Generic;
using Vintagestory.API.MathTools;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

public sealed class SampledTerrainSummary
{
	public MapCoordinate LowestPoint { get; }

	public int MedianHeight { get; }

	public int HeightRange { get; }

	public float RoughnessRMSE { get; }

	public int[] SampleHeights { get; }

	public MapCoordinate[] SampleWorldCoordinates { get; }

	private SampledTerrainSummary(MapCoordinate lowestPoint, int medianHeight, int heightRange, float roughnessRMSE, int[] sampleHeights, MapCoordinate[] sampleWorldCoordinates)
	{
		LowestPoint = lowestPoint;
		MedianHeight = medianHeight;
		HeightRange = heightRange;
		RoughnessRMSE = roughnessRMSE;
		SampleHeights = sampleHeights;
		SampleWorldCoordinates = sampleWorldCoordinates;
	}

	public static SampledTerrainSummary Measure(Dictionary<SamplePosition, int> sampledHeights)
	{
		int num = int.MaxValue;
		int num2 = int.MinValue;
		MapCoordinate lowestPoint = new MapCoordinate(0, 0);
		int[] array = new int[sampledHeights.Count];
		MapCoordinate[] array2 = new MapCoordinate[sampledHeights.Count];
		int num3 = 0;
		foreach (KeyValuePair<SamplePosition, int> sampledHeight in sampledHeights)
		{
			int value = sampledHeight.Value;
			MapCoordinate mapCoordinate = new MapCoordinate(sampledHeight.Key.WorldX, sampledHeight.Key.WorldZ);
			array[num3] = value;
			array2[num3] = mapCoordinate;
			num3++;
			if (value < num)
			{
				num = value;
				lowestPoint = mapCoordinate;
			}
			if (value > num2)
			{
				num2 = value;
			}
		}
		return new SampledTerrainSummary(lowestPoint, SmallSlopeSampleStage.MedianHeight(sampledHeights.Values), SmallSlopeSampleStage.SeaFloorClampedHeightRange(num, num2), TerrainRoughnessCalculator.CalculateRoughnessRMSE(array2, array), array, array2);
	}

	public bool IsTooRough(float roughnessThreshold)
	{
		return TerrainRoughnessCalculator.IsTerrainTooRough(RoughnessRMSE, roughnessThreshold);
	}

	public Slope FitChunkSlope(WorldMapCoordinate chunkCenterWorld)
	{
		Dictionary<MapCoordinate, int> dictionary = new Dictionary<MapCoordinate, int>(SampleHeights.Length);
		for (int i = 0; i < SampleHeights.Length; i++)
		{
			dictionary[SampleWorldCoordinates[i]] = SampleHeights[i];
		}
		Vec3i centreOriginVec = new Vec3i(chunkCenterWorld.X, MedianHeight, chunkCenterWorld.Z);
		Vec2d cardinalVector = SmallSlopeSampleStage.HeightSamplesToCardinalSlopeVector(dictionary, centreOriginVec);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		return new Slope(polarVector.Length, polarVector.Angle, MedianHeight);
	}

	public RawSlopeGenerationResult ToRawSlopeResult(Slope chunkSlope, bool isRough)
	{
		return new RawSlopeGenerationResult(chunkSlope, HeightRange, RoughnessRMSE, isRough, LowestPoint, SampleHeights, SampleWorldCoordinates);
	}
}
