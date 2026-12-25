using System.Diagnostics;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Large;

public class LargeMainStreamPathingGeneration : MainStreamPathingStage<LargeChunkMapCoordinate, LargeWatershedChunk, MainStreamPathingData<LargeChunkMapCoordinate>, StreamSystem<LargeChunkMapCoordinate>, StreamChunkSection<LargeChunkMapCoordinate>>
{
	public bool IterateStreamStartingOnThisChunk(int x, int z, int targetIterationIndex, LargeWatershedChunk watershedChunk)
	{
		bool flag = watershedChunk.Type == ChunkType.RIVER_DRAIN;
		ChunkType effectiveType = CrossScaleStreamDrains.GetEffectiveType(watershedChunk.Type, x, z, ChunkScale.Large, watershedGeneration.chunkStorage);
		bool flag2 = effectiveType == ChunkType.STREAM_DRAIN;
		if (!effectiveType.IsDrainType())
		{
			return true;
		}
		LargeChunkMapCoordinate largeChunkMapCoordinate = new LargeChunkMapCoordinate(x, z);
		if (IsDrainTooCloseToWorldBorder(x, z))
		{
			return true;
		}
		MainStreamPathingData<LargeChunkMapCoordinate> largeMainStreamPathingData = watershedChunk.LargeMainStreamPathingData;
		if (largeMainStreamPathingData != null && largeMainStreamPathingData.CurrentPathingIterationIndex >= targetIterationIndex)
		{
			return true;
		}
		if (flag)
		{
			float riverWidthAtChunk = RiversCompatibility.GetRiverWidthAtChunk(x * 2, z * 2);
			if (riverWidthAtChunk < WatershedsConfigAccess.MIN_RIVER_WIDTH_FOR_STREAM_DRAIN)
			{
				return true;
			}
			if (RiversCompatibility.MaxStreamLengthForRiverDrainLargeChunk(x, z) < 2)
			{
				return true;
			}
		}
		StreamDrainInfo info = default;
		if (flag2)
		{
			StreamDrainInfo? streamDrainInfo = CrossScaleStreamDrains.GetStreamDrainInfo(x, z, ChunkScale.Large, watershedGeneration.chunkStorage);
			if (!streamDrainInfo.HasValue)
			{
				return true;
			}
			info = streamDrainInfo.Value;
			if (CrossScaleStreamDrains.MaxChildStreamLength(in info, ChunkScale.Large) < 2)
			{
				return true;
			}
		}
		if (!flag && !flag2)
		{
			if (!GetOrCacheDrainAreaLargeEnough(largeChunkMapCoordinate))
			{
				return true;
			}
		}
		else if (watershedChunk.LargeMainStreamPathingData == null)
		{
			MainStreamPathingData<LargeChunkMapCoordinate> data = CreatePathingData();
			SetPathingData(watershedChunk, data);
		}
		if (targetIterationIndex == 0)
		{
			if (watershedChunk.LargeMainStreamPathingData.CurrentPathingIterationIndex == -1)
			{
				double flow = 0.0;
				if (!flag2 && watershedChunk.WaterFlowData != null)
				{
					flow = watershedChunk.WaterFlowData.CurrentLastFlowStage.Magnitude;
				}
				StreamChunkSection<LargeChunkMapCoordinate> drainSection = new StreamChunkSection<LargeChunkMapCoordinate>(largeChunkMapCoordinate, watershedChunk.SlopeSampleData?.HeightRange ?? 0, flow);
				watershedChunk.LargeMainStreamPathingData.DrainChunkStream = new StreamSystem<LargeChunkMapCoordinate>(drainSection)
				{
					ParentConnection = (flag2 ? new ParentStreamConnection(info.ParentScale, info.ParentDrain) : null)
				};
				watershedChunk.LargeMainStreamPathingData.PotentialFinalMainStreamPath.Value.TryAdd(largeChunkMapCoordinate);
			}
			watershedChunk.LargeMainStreamPathingData.CurrentPathingIterationIndex = 0;
			return true;
		}
		StreamSystem<LargeChunkMapCoordinate> drainChunkStream = watershedChunk.LargeMainStreamPathingData.DrainChunkStream;
		if (drainChunkStream == null || drainChunkStream.DrainCoordinate.X != x || drainChunkStream.DrainCoordinate.Z != z)
		{
			return true;
		}
		int num;
		if (flag)
		{
			num = RiversCompatibility.MaxStreamLengthForRiverDrainLargeChunk(x, z);
		}
		else
		{
			num = ((!flag2) ? WatershedsConfigAccess.MAX_STREAM_LENGTH : CrossScaleStreamDrains.MaxChildStreamLength(in info, ChunkScale.Large));
		}
		if (targetIterationIndex > num)
		{
			return true;
		}
		base.PathMainStream(watershedChunk.LargeMainStreamPathingData, targetIterationIndex);
		watershedChunk.LargeMainStreamPathingData.CurrentPathingIterationIndex = targetIterationIndex;
		return true;
	}

	private bool IsDrainTooCloseToWorldBorder(int x, int z)
	{
		int num = WatershedsConfigAccess.MAX_STREAM_LENGTH * 3 / 2;
		int num2 = watershedGeneration.api.WorldManager.MapSizeX / 64;
		int num3 = watershedGeneration.api.WorldManager.MapSizeZ / 64;
		if (x > num && x < num2 - num && z > num)
		{
			return z >= num3 - num;
		}
		return true;
	}

	protected override (FindOrGenerateChunkResult, LargeWatershedChunk) FindOrGenerateChunk(WatershedGeneration gen, GenerationStage stage, LargeChunkMapCoordinate coordinate, Stopwatch sw)
	{
		LargeWatershedChunk large = gen.chunkStorage.GetLarge((X: coordinate.X, Z: coordinate.Z));
		FindOrGenerateChunkResult item = ((large == null) ? FindOrGenerateChunkResult.OutOfBounds : FindOrGenerateChunkResult.Found);
		return (item, large);
	}

	protected override ChunkScale GetChunkScale()
	{
		return ChunkScale.Large;
	}

	protected override MainStreamPathingData<LargeChunkMapCoordinate> GetPathingData(LargeWatershedChunk chunk)
	{
		return chunk.LargeMainStreamPathingData;
	}

	protected override MainStreamPathingData<LargeChunkMapCoordinate> CreatePathingData()
	{
		return new MainStreamPathingData<LargeChunkMapCoordinate>();
	}

	protected override void SetPathingData(LargeWatershedChunk chunk, MainStreamPathingData<LargeChunkMapCoordinate> data)
	{
		SetOnceWithLockHelper.TrySetOnce(chunk, ref chunk.largeMainStreamPathingData, data);
	}

	protected override LargeChunkMapCoordinate GetChunkCoordinate(LargeWatershedChunk chunk)
	{
		return chunk.Coordinate;
	}

	protected override StreamSystem<LargeChunkMapCoordinate> GetStreamSystem(MainStreamPathingData<LargeChunkMapCoordinate> data)
	{
		return data.DrainChunkStream;
	}

	protected override LargeChunkMapCoordinate GetTopOfMainStream(StreamSystem<LargeChunkMapCoordinate> streamSystem)
	{
		return streamSystem.TopOfMainStreamCoordinate;
	}

	protected override LargeChunkMapCoordinate GetDrainCoordinate(StreamSystem<LargeChunkMapCoordinate> streamSystem)
	{
		return streamSystem.DrainCoordinate;
	}

	protected override bool MainStreamContains(StreamSystem<LargeChunkMapCoordinate> streamSystem, LargeChunkMapCoordinate coordinate)
	{
		return streamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate);
	}

	protected override ParentStreamConnection GetParentConnection(StreamSystem<LargeChunkMapCoordinate> streamSystem)
	{
		return streamSystem.ParentConnection;
	}

	protected override StreamChunkSection<LargeChunkMapCoordinate> CreateStreamSection(LargeChunkMapCoordinate coordinate, float heightRange, double flow)
	{
		return new StreamChunkSection<LargeChunkMapCoordinate>(coordinate, heightRange, flow);
	}

	protected override bool AddMainStreamChunkCoordinate(StreamSystem<LargeChunkMapCoordinate> streamSystem, StreamChunkSection<LargeChunkMapCoordinate> section)
	{
		return streamSystem.AddMainStreamChunkCoord(section);
	}

	protected override bool TryAddStream(MainStreamPathingData<LargeChunkMapCoordinate> data, int iteration, LargeChunkMapCoordinate drainCoordinate)
	{
		return data.TryAddStream(iteration, drainCoordinate);
	}

	protected override bool TryAddToFinalPath(MainStreamPathingData<LargeChunkMapCoordinate> data, LargeChunkMapCoordinate drainCoordinate)
	{
		return data.PotentialFinalMainStreamPath.Value.TryAdd(drainCoordinate);
	}

	protected override GenerationStage GetPathingPrerequisiteStage()
	{
		return GenerationStage.LargeWaterFlow;
	}

	protected override GenerationStage GetSlopeSampleStage()
	{
		return GenerationStage.LargeSlopeSample;
	}

	public override string GetStreamPathingKeyPrefix()
	{
		return "LargeStreamPathing_";
	}

	protected override string GetStreamPathingDataInitKeyPrefix()
	{
		return "LargeStreamPathingDataInit";
	}

	protected override void SetIsDrainAreaLargeEnough(MainStreamPathingData<LargeChunkMapCoordinate> data, bool value)
	{
		data.IsDrainAreaLargeEnoughForStream = value;
	}
}
