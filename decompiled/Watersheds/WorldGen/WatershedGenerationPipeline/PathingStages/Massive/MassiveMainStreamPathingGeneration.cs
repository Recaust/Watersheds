using System;
using System.Diagnostics;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Massive;

public class MassiveMainStreamPathingGeneration : MainStreamPathingStage<MassiveChunkMapCoordinate, MassiveWatershedChunk, MainStreamPathingData<MassiveChunkMapCoordinate>, StreamSystem<MassiveChunkMapCoordinate>, StreamChunkSection<MassiveChunkMapCoordinate>>
{
	protected override int DrainAreaChunkThreshold => WatershedsConfigAccess.MASSIVE_NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM;

	public bool IterateStreamStartingOnThisChunk(int x, int z, int targetIterationIndex, MassiveWatershedChunk watershedChunk)
	{
		if (!watershedChunk.IsDrain() || !watershedChunk.IsOceanDrain)
		{
			return true;
		}
		MainStreamPathingData<MassiveChunkMapCoordinate> massiveMainStreamPathingData = watershedChunk.MassiveMainStreamPathingData;
		if (massiveMainStreamPathingData != null && massiveMainStreamPathingData.CurrentPathingIterationIndex >= targetIterationIndex)
		{
			return true;
		}
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = new MassiveChunkMapCoordinate(x, z);
		if (IsDrainTooCloseToWorldBorder(x, z))
		{
			return true;
		}
		if (!GetOrCacheDrainAreaLargeEnough(massiveChunkMapCoordinate))
		{
			return true;
		}
		if (targetIterationIndex == 0)
		{
			if (watershedChunk.MassiveMainStreamPathingData.CurrentPathingIterationIndex == -1)
			{
				StreamChunkSection<MassiveChunkMapCoordinate> drainSection = new StreamChunkSection<MassiveChunkMapCoordinate>(massiveChunkMapCoordinate, watershedChunk.SlopeSampleData?.HeightRange ?? 0, 0.0);
				watershedChunk.MassiveMainStreamPathingData.DrainChunkStream = new StreamSystem<MassiveChunkMapCoordinate>(drainSection);
				watershedChunk.MassiveMainStreamPathingData.PotentialFinalMainStreamPath.Value.TryAdd(massiveChunkMapCoordinate);
			}
			watershedChunk.MassiveMainStreamPathingData.CurrentPathingIterationIndex = 0;
			return true;
		}
		StreamSystem<MassiveChunkMapCoordinate> drainChunkStream = watershedChunk.MassiveMainStreamPathingData.DrainChunkStream;
		if (drainChunkStream == null || drainChunkStream.DrainCoordinate.X != x || drainChunkStream.DrainCoordinate.Z != z)
		{
			return true;
		}
		if (targetIterationIndex > WatershedsConfigAccess.MAX_STREAM_LENGTH)
		{
			return true;
		}
		base.PathMainStream(watershedChunk.MassiveMainStreamPathingData, targetIterationIndex);
		watershedChunk.MassiveMainStreamPathingData.CurrentPathingIterationIndex = targetIterationIndex;
		return true;
	}

	private bool IsDrainTooCloseToWorldBorder(int x, int z)
	{
		int num = WatershedsConfigAccess.MAX_STREAM_LENGTH * 3 / 2;
		int num2 = watershedGeneration.api.WorldManager.MapSizeX / 128;
		int num3 = watershedGeneration.api.WorldManager.MapSizeZ / 128;
		if (x > num && x < num2 - num && z > num)
		{
			return z >= num3 - num;
		}
		return true;
	}

	protected override bool HasScoreData(MassiveWatershedChunk chunk)
	{
		return chunk?.SlopeSampleData != null;
	}

	protected override double GetCandidateScore(MassiveWatershedChunk chunk)
	{
		if (chunk?.SlopeSampleData?.SlopeSampleFlowStage?.Slope == null)
		{
			return 0.0;
		}
		int height = chunk.SlopeSampleData.SlopeSampleFlowStage.Slope.Height;
		return Math.Max(0, height - WatershedsMod.SeaLevel);
	}

	protected override double GetSectionFlow(MassiveWatershedChunk chunk)
	{
		return 0.0;
	}

	protected override bool IsValidFlow(MassiveWatershedChunk adjacentChunk, MassiveWatershedChunk currentChunk, int angleTowardsCurrentChunksDirection, out int validForIterationsBelowThis)
	{
		validForIterationsBelowThis = int.MaxValue;
		if (adjacentChunk == null || currentChunk == null)
		{
			return false;
		}
		if (adjacentChunk.Type.IsBlockingType())
		{
			return false;
		}
		SlopeSampleData slopeSampleData = adjacentChunk.SlopeSampleData;
		if (slopeSampleData != null && slopeSampleData.IsTerrainTooRoughForStreams)
		{
			return false;
		}
		if (StoryStructureStreamExclusion.IsExcluded(adjacentChunk.Coordinate.X, adjacentChunk.Coordinate.Z, ChunkScale.Massive))
		{
			return false;
		}
		int num = adjacentChunk.SlopeSampleData?.SlopeSampleFlowStage?.Slope?.Height ?? int.MinValue;
		int num2 = (currentChunk.Type.IsDrainType() ? WatershedsMod.SeaLevel : (currentChunk.SlopeSampleData?.SlopeSampleFlowStage?.Slope?.Height ?? WatershedsMod.SeaLevel));
		return (float)num >= (float)num2 - WatershedsConfigAccess.MASSIVE_PATHING_DOWNHILL_STEP_TOLERANCE;
	}

	protected override int CountDrainChunksInArea(MassiveChunkMapCoordinate drainChunkCoordinate)
	{
		int dRAIN_AREA_RADIUS = WatershedsConfigAccess.DRAIN_AREA_RADIUS;
		int drainAreaChunkThreshold = DrainAreaChunkThreshold;
		WatershedGeneration watershedGeneration = base.watershedGeneration;
		WatershedChunkStorage chunkStorage = watershedGeneration.chunkStorage;
		int x = drainChunkCoordinate.X;
		int z = drainChunkCoordinate.Z;
		int num = 0;
		for (int i = -dRAIN_AREA_RADIUS; i <= dRAIN_AREA_RADIUS; i++)
		{
			int num2 = dRAIN_AREA_RADIUS - Math.Abs(i);
			int item = x + i;
			for (int j = -num2; j <= num2; j++)
			{
				int item2 = z + j;
				ChunkType cachedChunkType = chunkStorage.GetCachedChunkType((X: item, Z: item2), ChunkScale.Massive, watershedGeneration);
				if (cachedChunkType.IsDrainType())
				{
					MassiveWatershedChunk massive = chunkStorage.GetMassive((X: item, Z: item2));
					if (massive != null && massive.IsOceanDrain && ++num >= drainAreaChunkThreshold)
					{
						return num;
					}
				}
			}
		}
		return num;
	}

	protected override (FindOrGenerateChunkResult, MassiveWatershedChunk) FindOrGenerateChunk(WatershedGeneration gen, GenerationStage stage, MassiveChunkMapCoordinate coordinate, Stopwatch sw)
	{
		MassiveWatershedChunk massive = gen.chunkStorage.GetMassive((X: coordinate.X, Z: coordinate.Z));
		FindOrGenerateChunkResult item = ((massive == null) ? FindOrGenerateChunkResult.OutOfBounds : FindOrGenerateChunkResult.Found);
		return (item, massive);
	}

	protected override ChunkScale GetChunkScale()
	{
		return ChunkScale.Massive;
	}

	protected override MainStreamPathingData<MassiveChunkMapCoordinate> GetPathingData(MassiveWatershedChunk chunk)
	{
		return chunk.MassiveMainStreamPathingData;
	}

	protected override MainStreamPathingData<MassiveChunkMapCoordinate> CreatePathingData()
	{
		return new MainStreamPathingData<MassiveChunkMapCoordinate>();
	}

	protected override void SetPathingData(MassiveWatershedChunk chunk, MainStreamPathingData<MassiveChunkMapCoordinate> data)
	{
		SetOnceWithLockHelper.TrySetOnce(chunk, ref chunk.massiveMainStreamPathingData, data);
	}

	protected override MassiveChunkMapCoordinate GetChunkCoordinate(MassiveWatershedChunk chunk)
	{
		return chunk.Coordinate;
	}

	protected override StreamSystem<MassiveChunkMapCoordinate> GetStreamSystem(MainStreamPathingData<MassiveChunkMapCoordinate> data)
	{
		return data.DrainChunkStream;
	}

	protected override MassiveChunkMapCoordinate GetTopOfMainStream(StreamSystem<MassiveChunkMapCoordinate> streamSystem)
	{
		return streamSystem.TopOfMainStreamCoordinate;
	}

	protected override MassiveChunkMapCoordinate GetDrainCoordinate(StreamSystem<MassiveChunkMapCoordinate> streamSystem)
	{
		return streamSystem.DrainCoordinate;
	}

	protected override bool MainStreamContains(StreamSystem<MassiveChunkMapCoordinate> streamSystem, MassiveChunkMapCoordinate coordinate)
	{
		return streamSystem.MainStreamChunkCoordinatesContainer.Contains(coordinate);
	}

	protected override ParentStreamConnection GetParentConnection(StreamSystem<MassiveChunkMapCoordinate> streamSystem)
	{
		return streamSystem.ParentConnection;
	}

	protected override StreamChunkSection<MassiveChunkMapCoordinate> CreateStreamSection(MassiveChunkMapCoordinate coordinate, float heightRange, double flow)
	{
		return new StreamChunkSection<MassiveChunkMapCoordinate>(coordinate, heightRange, flow);
	}

	protected override bool AddMainStreamChunkCoordinate(StreamSystem<MassiveChunkMapCoordinate> streamSystem, StreamChunkSection<MassiveChunkMapCoordinate> section)
	{
		return streamSystem.AddMainStreamChunkCoord(section);
	}

	protected override bool TryAddStream(MainStreamPathingData<MassiveChunkMapCoordinate> data, int iteration, MassiveChunkMapCoordinate drainCoordinate)
	{
		return data.TryAddStream(iteration, drainCoordinate);
	}

	protected override bool TryAddToFinalPath(MainStreamPathingData<MassiveChunkMapCoordinate> data, MassiveChunkMapCoordinate drainCoordinate)
	{
		return data.PotentialFinalMainStreamPath.Value.TryAdd(drainCoordinate);
	}

	protected override GenerationStage GetPathingPrerequisiteStage()
	{
		return GenerationStage.MassiveSlopeSample;
	}

	protected override GenerationStage GetSlopeSampleStage()
	{
		return GenerationStage.MassiveSlopeSample;
	}

	public override string GetStreamPathingKeyPrefix()
	{
		return "MassiveStreamPathing_";
	}

	protected override string GetStreamPathingDataInitKeyPrefix()
	{
		return "MassiveStreamPathingDataInit";
	}

	protected override void SetIsDrainAreaLargeEnough(MainStreamPathingData<MassiveChunkMapCoordinate> data, bool value)
	{
		data.IsDrainAreaLargeEnoughForStream = value;
	}
}
