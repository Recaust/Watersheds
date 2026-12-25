using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

public class SmallSlopeSampleStage(ICoreServerAPI api, int regionSize, GenTerraSampler terrainSampler) : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	private sealed class HeightSampleAccumulator
	{
		public readonly Dictionary<MapCoordinate, int> Heights = new Dictionary<MapCoordinate, int>();

		public int LowestHeight { get; private set; } = int.MaxValue;

		public int HighestHeight { get; private set; } = int.MinValue;

		public MapCoordinate LowestPoint { get; private set; } = new MapCoordinate(0, 0);

		public int HeightRange => HighestHeight - LowestHeight;

		public void Record(MapCoordinate coordinate, int height)
		{
			Heights[coordinate] = height;
			if (height < LowestHeight)
			{
				LowestHeight = height;
				LowestPoint = coordinate;
			}
			if (height > HighestHeight)
			{
				HighestHeight = height;
			}
		}
	}

	private const double MAX_SLOPE_STEEPNESS = 15.0;

	private const int CHUNK_CENTER_OFFSET = 16;

	private readonly ICoreServerAPI api = api;

	private readonly int RegionSize = regionSize;

	private readonly GenTerraSampler terrainSampler = terrainSampler;

	private WatershedGeneration watershedGeneration;

	private SmallChunkMapCoordinate chunkCoordinate;

	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		this.chunkCoordinate = chunkCoordinate;
		if (!IsChunkInBounds())
		{
			return TryCompleteStageResult.OutOfBounds;
		}
		if (HasChunkAlreadyCompleted())
		{
			return TryCompleteStageResult.Completed;
		}
		try
		{
			return CreateAndProcessChunkSlope();
		}
		catch (Exception originalException)
		{
			throw CreateDetailedException(originalException);
		}
	}

	private bool IsChunkInBounds()
	{
		int num = api.WorldManager.MapSizeX / 32;
		int num2 = api.WorldManager.MapSizeZ / 32;
		if (chunkCoordinate.X >= 0 && chunkCoordinate.X < num && chunkCoordinate.Z >= 0)
		{
			return chunkCoordinate.Z < num2;
		}
		return false;
	}

	private bool HasChunkAlreadyCompleted()
	{
		if (watershedGeneration.TryFindChunkWithCoordinates(chunkCoordinate, out var watershedChunk) != TryFindChunkResult.Found)
		{
			return false;
		}
		watershedChunk.SkipToWorkUnit(WorkUnitDefinitions.SMALL_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return true;
	}

	private TryCompleteStageResult CreateAndProcessChunkSlope()
	{
		LargeChunkMapCoordinate largeChunkMapCoordinate = chunkCoordinate.ToLargeChunkCoordinate();
		if (watershedGeneration.TryFindLargeChunkWithCoordinates(largeChunkMapCoordinate, out var largeChunk) != TryFindChunkResult.Found || largeChunk == null)
		{
			throw new InvalidOperationException($"Parent large chunk at {largeChunkMapCoordinate} not found for small chunk {chunkCoordinate}");
		}
		if (!WatershedsMod.IsWilderlandsSeaLevelLoaded && IsSmallOceanChunk() && !CoveringLargeChunkIsLand(largeChunk))
		{
			return CreateOceanDrainChunk(largeChunk);
		}
		QuadrantIndex quadrantInLargeChunk = (QuadrantIndex)chunkCoordinate.GetQuadrantInLargeChunk();
		if (largeChunk.InheritableSampleData == null || !largeChunk.InheritableSampleData.AllPositionsByQuadrant.TryGetValue(quadrantInLargeChunk, out var value))
		{
			throw new InvalidOperationException($"No inheritable sample data found for quadrant {quadrantInLargeChunk} in large chunk {largeChunkMapCoordinate}");
		}
		HeightSampleAccumulator heightSampleAccumulator = new HeightSampleAccumulator();
		List<SamplePosition> list = new List<SamplePosition>();
		foreach (SamplePosition item3 in value)
		{
			if (largeChunk.InheritableSampleData.SampledHeights.TryGetValue(item3, out var value2))
			{
				heightSampleAccumulator.Record(new MapCoordinate(item3.WorldX, item3.WorldZ), value2);
			}
			else
			{
				list.Add(item3);
			}
		}
		SampleAndRecordHeights(list, heightSampleAccumulator);
		int num = MedianHeight(heightSampleAccumulator.Heights.Values);
		float roughnessRMSE = TerrainRoughnessCalculator.CalculateRoughnessRMSE(heightSampleAccumulator.Heights);
		bool isTerrainTooRough = TerrainRoughnessCalculator.IsTerrainTooRough(roughnessRMSE, WatershedsConfigAccess.SMALL_CHUNK_ROUGHNESS_THRESHOLD);
		WorldMapCoordinate centerWorldCoordinate = chunkCoordinate.GetCenterWorldCoordinate();
		Vec3i centreOriginVec = new Vec3i(centerWorldCoordinate.X, num, centerWorldCoordinate.Z);
		Vec2d cardinalVector = HeightSamplesToCardinalSlopeVector(heightSampleAccumulator.Heights, centreOriginVec);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		Slope slope = new Slope(polarVector.Length, polarVector.Angle, num);
		float num2 = CalculateSlopeMagnitude(slope);
		(int[] heights, MapCoordinate[] worldCoordinates) tuple = ToSampleArrays(heightSampleAccumulator.Heights);
		int[] item = tuple.heights;
		MapCoordinate[] item2 = tuple.worldCoordinates;
		SlopeSampleData slopeSampleData = ImmutableUnitCreator.CreateSlopeSampleData(heightSampleAccumulator.LowestPoint, new WaterFlowCommon.FlowStage(slope, 0, num2), isTerrainTooRough, heightSampleAccumulator.HeightRange, item, item2);
		SmallWatershedChunk smallWatershedChunk = new SmallWatershedChunk(chunkCoordinate, slope, watershedGeneration, slopeSampleData);
		smallWatershedChunk.PublishNewChunk(WorkUnitDefinitions.SMALL_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return TryCompleteStageResult.Completed;
	}

	private void SampleAndRecordHeights(List<SamplePosition> positionsNeedingSampling, HeightSampleAccumulator samples)
	{
		if (positionsNeedingSampling.Count == 0)
		{
			return;
		}
		Dictionary<SamplePosition, int> preErosionHeights = terrainSampler.SampleTerrainHeightsBatch(positionsNeedingSampling);
		preErosionHeights = terrainSampler.ApplyErosionToHeights(preErosionHeights);
		foreach (KeyValuePair<SamplePosition, int> item in preErosionHeights)
		{
			samples.Record(new MapCoordinate(item.Key.WorldX, item.Key.WorldZ), item.Value);
		}
	}

	private static (int[] heights, MapCoordinate[] worldCoordinates) ToSampleArrays(Dictionary<MapCoordinate, int> heightsByCoordinate)
	{
		int[] array = new int[heightsByCoordinate.Count];
		MapCoordinate[] array2 = new MapCoordinate[heightsByCoordinate.Count];
		int num = 0;
		foreach (KeyValuePair<MapCoordinate, int> item in heightsByCoordinate)
		{
			array[num] = item.Value;
			array2[num] = item.Key;
			num++;
		}
		return (heights: array, worldCoordinates: array2);
	}

	private static bool CoveringLargeChunkIsLand(LargeWatershedChunk largeChunk)
	{
		if (largeChunk != null)
		{
			return !largeChunk.IsDrain();
		}
		return false;
	}

	private bool IsSmallOceanChunk()
	{
		WorldMapCoordinate centerWorldCoordinate = chunkCoordinate.GetCenterWorldCoordinate();
		float num = Mapping.SampleOceanOpacity(centerWorldCoordinate.X, centerWorldCoordinate.Z);
		return num >= (float)WatershedsConfigAccess.DRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD;
	}

	private TryCompleteStageResult CreateOceanDrainChunk(LargeWatershedChunk largeChunk)
	{
		QuadrantIndex quadrantInLargeChunk = (QuadrantIndex)chunkCoordinate.GetQuadrantInLargeChunk();
		List<SamplePosition> list = largeChunk.InheritableSampleData?.AllPositionsByQuadrant?.GetValueOrDefault(quadrantInLargeChunk) ?? new List<SamplePosition>();
		int num = 1;
		WorldMapCoordinate centerWorldCoordinate = chunkCoordinate.GetCenterWorldCoordinate();
		MapCoordinate lowestSampledPoint = new MapCoordinate(centerWorldCoordinate.X, centerWorldCoordinate.Z);
		Slope slope = new Slope(0.0, 0.0, num);
		int[] array = new int[list.Count];
		MapCoordinate[] array2 = new MapCoordinate[list.Count];
		for (int i = 0; i < list.Count; i++)
		{
			array[i] = num;
			array2[i] = new MapCoordinate(list[i].WorldX, list[i].WorldZ);
		}
		SlopeSampleData slopeSampleData = ImmutableUnitCreator.CreateSlopeSampleData(lowestSampledPoint, new WaterFlowCommon.FlowStage(slope, 0, 0.0), isTerrainTooRough: false, 0, array, array2);
		SmallWatershedChunk smallWatershedChunk = new SmallWatershedChunk(chunkCoordinate, slope, watershedGeneration, slopeSampleData);
		smallWatershedChunk.PublishNewChunk(WorkUnitDefinitions.SMALL_SLOPE_SAMPLE, watershedGeneration.chunkStorage);
		return TryCompleteStageResult.Completed;
	}

	private Exception CreateDetailedException(Exception originalException)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(59, 2, stringBuilder2);
		handler.AppendLiteral("Failed to complete slope sampling stage for chunk at X:");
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

	private float CalculateSlopeMagnitude(Slope chunkSlope)
	{
		BlockPos blockPos = new BlockPos(chunkCoordinate.X * 32 + 16, chunkSlope.Height, chunkCoordinate.Z * 32 + 16);
		float num = api.World.BlockAccessor.GetClimateAt(blockPos, EnumGetClimateMode.ForSuppliedDate_TemperatureRainfallOnly)?.WorldgenRainfall ?? TerrainGenerationLib.GenerateChunkRainfall(blockPos, RegionSize);
		float num2 = Math.Clamp((float)chunkSlope.Magnitude, 0f, 15f);
		return num * num2;
	}

	public RawSlopeGenerationResult? TryGenerateRawChunkSlope()
	{
		return TryGenerateRawChunkSlope(chunkCoordinate, terrainSampler);
	}

	public static RawSlopeGenerationResult? TryGenerateRawChunkSlope(SmallChunkMapCoordinate chunkCoordinate, GenTerraSampler genTerraSampling)
	{
		ArgumentNullException.ThrowIfNull(genTerraSampling, "genTerraSampling");
		Dictionary<MapCoordinate, int> dictionary = genTerraSampling.ApplyErosionToHeights(genTerraSampling.SamplePreWatershedsChunkHeights(chunkCoordinate).HeightSamples);
		int num = MedianHeight(dictionary.Values);
		WorldMapCoordinate centerWorldCoordinate = chunkCoordinate.GetCenterWorldCoordinate();
		Vec3i centreOriginVec = new Vec3i(centerWorldCoordinate.X, num, centerWorldCoordinate.Z);
		Vec2d cardinalVector = HeightSamplesToCardinalSlopeVector(dictionary, centreOriginVec);
		PolarVector polarVector = Mapping.CardinalVectorToDegreesPolarVector(cardinalVector);
		Slope chunkSlope = new Slope(polarVector.Length, polarVector.Angle, num);
		(int[] heights, MapCoordinate[] worldCoordinates) tuple = ToSampleArrays(dictionary);
		int[] item = tuple.heights;
		MapCoordinate[] item2 = tuple.worldCoordinates;
		int num2 = int.MaxValue;
		int num3 = int.MinValue;
		MapCoordinate lowestSampledPoint = new MapCoordinate(0, 0);
		foreach (KeyValuePair<MapCoordinate, int> item3 in dictionary)
		{
			if (item3.Value < num2)
			{
				num2 = item3.Value;
				lowestSampledPoint = item3.Key;
			}
			if (item3.Value > num3)
			{
				num3 = item3.Value;
			}
		}
		int heightRange = SeaFloorClampedHeightRange(num2, num3);
		float roughnessRMSE = TerrainRoughnessCalculator.CalculateRoughnessRMSE(dictionary);
		bool isTerrainRough = TerrainRoughnessCalculator.IsTerrainTooRough(roughnessRMSE, WatershedsConfigAccess.SMALL_CHUNK_ROUGHNESS_THRESHOLD);
		return new RawSlopeGenerationResult(chunkSlope, heightRange, roughnessRMSE, isTerrainRough, lowestSampledPoint, item, item2);
	}

	public static int MedianHeight(ICollection<int> heights)
	{
		int[] array = heights.ToArray();
		Array.Sort(array);
		int num = array.Length / 2;
		if (array.Length % 2 == 0)
		{
			return (array[num - 1] + array[num]) / 2;
		}
		return array[num];
	}

	public static int SeaFloorClampedHeightRange(int lowestHeight, int highestHeight)
	{
		int val = WatershedsMod.SeaLevel - 1;
		int num = Math.Max(lowestHeight, val);
		int num2 = Math.Max(highestHeight, val);
		return num2 - num;
	}

	public static Vec2d HeightSamplesToCardinalSlopeVector(Dictionary<MapCoordinate, int> sampledHeights, Vec3i centreOriginVec)
	{
		ArgumentNullException.ThrowIfNull(sampledHeights, "sampledHeights");
		ArgumentNullException.ThrowIfNull(centreOriginVec, "centreOriginVec");
		if (sampledHeights.Count == 0)
		{
			throw new ArgumentException("Height samples dictionary cannot be empty", "sampledHeights");
		}
		Vec2d vec2d = new Vec2d();
		foreach (KeyValuePair<MapCoordinate, int> sampledHeight in sampledHeights)
		{
			double num = centreOriginVec.Y - sampledHeight.Value;
			double num2 = Math.Atan2(sampledHeight.Key.Z - centreOriginVec.Z, sampledHeight.Key.X - centreOriginVec.X);
			vec2d.X += num * Math.Cos(num2);
			vec2d.Y += num * Math.Sin(num2);
		}
		return vec2d / sampledHeights.Count;
	}
}
