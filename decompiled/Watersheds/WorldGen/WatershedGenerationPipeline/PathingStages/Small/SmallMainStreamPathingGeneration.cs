using System.Diagnostics;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Small;

public class SmallMainStreamPathingGeneration : MainStreamPathingStage<SmallChunkMapCoordinate, SmallWatershedChunk, MainStreamPathingData<SmallChunkMapCoordinate>, StreamSystem<SmallChunkMapCoordinate>, StreamChunkSection<SmallChunkMapCoordinate>>
{
	public bool IterateStreamStartingOnThisChunk(int x, int z, int targetIterationIndex, SmallWatershedChunk watershedChunk)
	{
		bool flag = watershedChunk.Type == ChunkType.RIVER_DRAIN;
		ChunkType effectiveType = CrossScaleStreamDrains.GetEffectiveType(watershedChunk.Type, x, z, ChunkScale.Small, watershedGeneration.chunkStorage);
		bool flag2 = effectiveType == ChunkType.STREAM_DRAIN;
		if (!effectiveType.IsDrainType())
		{
			return true;
		}
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(x, z);
		if (IsDrainTooCloseToWorldBorder(x, z))
		{
			return true;
		}
		MainStreamPathingData<SmallChunkMapCoordinate> mainStreamPathingData = watershedChunk.MainStreamPathingData;
		if (mainStreamPathingData != null && mainStreamPathingData.CurrentPathingIterationIndex >= targetIterationIndex)
		{
			return true;
		}
		if (flag)
		{
			float riverWidthAtChunk = RiversCompatibility.GetRiverWidthAtChunk(x, z);
			if (riverWidthAtChunk < WatershedsConfigAccess.MIN_RIVER_WIDTH_FOR_STREAM_DRAIN)
			{
				return true;
			}
			if (RiversCompatibility.MaxStreamLengthForRiverDrainChunk(x, z) < 2)
			{
				return true;
			}
		}
		StreamDrainInfo info = default;
		if (flag2)
		{
			StreamDrainInfo? streamDrainInfo = CrossScaleStreamDrains.GetStreamDrainInfo(x, z, ChunkScale.Small, watershedGeneration.chunkStorage);
			if (!streamDrainInfo.HasValue)
			{
				return true;
			}
			info = streamDrainInfo.Value;
			if (CrossScaleStreamDrains.MaxChildStreamLength(in info, ChunkScale.Small) < 2)
			{
				return true;
			}
		}
		if (!flag && !flag2)
		{
			if (!GetOrCacheDrainAreaLargeEnough(smallChunkMapCoordinate))
			{
				return true;
			}
			if (watershedChunk.SlopeSampleData.IsTerrainTooRoughForStreams)
			{
				return true;
			}
			int height = watershedChunk.SlopeSampleData.SlopeSampleFlowStage.Slope.Height;
			if (height > WatershedsMod.SeaLevel - 3)
			{
				return true;
			}
		}
		else if (watershedChunk.MainStreamPathingData == null)
		{
			MainStreamPathingData<SmallChunkMapCoordinate> data = CreatePathingData();
			SetPathingData(watershedChunk, data);
		}
		if (targetIterationIndex == 0)
		{
			if (watershedChunk.MainStreamPathingData.CurrentPathingIterationIndex == -1)
			{
				double flow = 0.0;
				if (effectiveType == ChunkType.LAND)
				{
					flow = watershedChunk.WaterFlowData.CurrentLastFlowStage.Magnitude;
				}
				StreamChunkSection<SmallChunkMapCoordinate> drainSection = new StreamChunkSection<SmallChunkMapCoordinate>(smallChunkMapCoordinate, watershedChunk.SlopeSampleData.HeightRange, flow);
				watershedChunk.MainStreamPathingData.DrainChunkStream = new StreamSystem<SmallChunkMapCoordinate>(drainSection)
				{
					ParentConnection = (flag2 ? new ParentStreamConnection(info.ParentScale, info.ParentDrain) : null)
				};
				watershedChunk.MainStreamPathingData.PotentialFinalMainStreamPath.Value.TryAdd(smallChunkMapCoordinate);
			}
			watershedChunk.MainStreamPathingData.CurrentPathingIterationIndex = 0;
			return true;
		}
		StreamSystem<SmallChunkMapCoordinate> drainChunkStream = watershedChunk.MainStreamPathingData.DrainChunkStream;
		if (drainChunkStream == null || drainChunkStream.DrainCoordinate.X != x || drainChunkStream.DrainCoordinate.Z != z)
		{
			return true;
		}
		int num;
		if (flag)
		{
			num = RiversCompatibility.MaxStreamLengthForRiverDrainChunk(x, z);
		}
		else
		{
			num = ((!flag2) ? WatershedsConfigAccess.MAX_STREAM_LENGTH : CrossScaleStreamDrains.MaxChildStreamLength(in info, ChunkScale.Small));
		}
		if (targetIterationIndex > num)
		{
			return true;
		}
		base.PathMainStream(watershedChunk.MainStreamPathingData, targetIterationIndex);
		watershedChunk.MainStreamPathingData.CurrentPathingIterationIndex = targetIterationIndex;
		return true;
	}

	private bool IsDrainTooCloseToWorldBorder(int x, int z)
	{
		int num = WatershedsConfigAccess.MAX_STREAM_LENGTH * 3;
		int num2 = watershedGeneration.api.WorldManager.MapSizeX / 32;
		int num3 = watershedGeneration.api.WorldManager.MapSizeZ / 32;
		if (x > num && x < num2 - num && z > num)
		{
			return z >= num3 - num;
		}
		return true;
	}

	protected override (FindOrGenerateChunkResult, SmallWatershedChunk) FindOrGenerateChunk(WatershedGeneration gen, GenerationStage stage, SmallChunkMapCoordinate coordinate, Stopwatch sw)
	{
		SmallWatershedChunk small = gen.chunkStorage.GetSmall((X: coordinate.X, Z: coordinate.Z));
		FindOrGenerateChunkResult item = ((small == null) ? FindOrGenerateChunkResult.OutOfBounds : FindOrGenerateChunkResult.Found);
		return (item, small);
	}

	protected override ChunkScale GetChunkScale()
	{
		return ChunkScale.Small;
	}

	protected override MainStreamPathingData<SmallChunkMapCoordinate> GetPathingData(SmallWatershedChunk chunk)
	{
		return chunk.MainStreamPathingData;
	}

	protected override MainStreamPathingData<SmallChunkMapCoordinate> CreatePathingData()
	{
		return new MainStreamPathingData<SmallChunkMapCoordinate>();
	}

	protected override void SetPathingData(SmallWatershedChunk chunk, MainStreamPathingData<SmallChunkMapCoordinate> data)
	{
		SetOnceWithLockHelper.TrySetOnce(chunk, ref chunk.mainStreamPathingData, data);
	}

	protected override SmallChunkMapCoordinate GetChunkCoordinate(SmallWatershedChunk chunk)
	{
		return chunk.Coordinate;
	}

	protected override StreamSystem<SmallChunkMapCoordinate> GetStreamSystem(MainStreamPathingData<SmallChunkMapCoordinate> data)
	{
		return data.DrainChunkStream;
	}

	protected override SmallChunkMapCoordinate GetTopOfMainStream(StreamSystem<SmallChunkMapCoordinate> streamSystem)
	{
		return streamSystem.TopOfMainStreamCoordinate;
	}

	protected override SmallChunkMapCoordinate GetDrainCoordinate(StreamSystem<SmallChunkMapCoordinate> streamSystem)
	{
		return streamSystem.DrainCoordinate;
	}

	protected override bool MainStreamContains(StreamSystem<SmallChunkMapCoordinate> streamSystem, SmallChunkMapCoordinate coordinate)
	{
		return streamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate);
	}

	protected override ParentStreamConnection GetParentConnection(StreamSystem<SmallChunkMapCoordinate> streamSystem)
	{
		return streamSystem.ParentConnection;
	}

	protected override StreamChunkSection<SmallChunkMapCoordinate> CreateStreamSection(SmallChunkMapCoordinate coordinate, float heightRange, double flow)
	{
		return new StreamChunkSection<SmallChunkMapCoordinate>(coordinate, heightRange, flow);
	}

	protected override bool AddMainStreamChunkCoordinate(StreamSystem<SmallChunkMapCoordinate> streamSystem, StreamChunkSection<SmallChunkMapCoordinate> section)
	{
		return streamSystem.AddMainStreamChunkCoord(section);
	}

	protected override bool TryAddStream(MainStreamPathingData<SmallChunkMapCoordinate> data, int iteration, SmallChunkMapCoordinate drainCoordinate)
	{
		return data.TryAddStream(iteration, drainCoordinate);
	}

	protected override bool TryAddToFinalPath(MainStreamPathingData<SmallChunkMapCoordinate> data, SmallChunkMapCoordinate drainCoordinate)
	{
		return data.PotentialFinalMainStreamPath.Value.TryAdd(drainCoordinate);
	}

	protected override GenerationStage GetPathingPrerequisiteStage()
	{
		return GenerationStage.SmallWaterFlow;
	}

	protected override GenerationStage GetSlopeSampleStage()
	{
		return GenerationStage.SmallSlopeSample;
	}

	public override string GetStreamPathingKeyPrefix()
	{
		return "StreamPathing_";
	}

	protected override string GetStreamPathingDataInitKeyPrefix()
	{
		return "StreamPathingDataInit";
	}

	protected override void SetIsDrainAreaLargeEnough(MainStreamPathingData<SmallChunkMapCoordinate> data, bool value)
	{
		data.IsDrainAreaLargeEnoughForStream = value;
	}
}
