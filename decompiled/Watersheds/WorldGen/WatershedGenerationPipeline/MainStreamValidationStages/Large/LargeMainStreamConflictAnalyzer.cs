using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Large;

public class LargeMainStreamConflictAnalyzer : MainStreamConflictAnalyzer<LargeChunkMapCoordinate, LargeWatershedChunk, StreamSystem<LargeChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate>>
{
	public LargeMainStreamConflictAnalyzer(WatershedGeneration watershedGeneration, Stopwatch stopwatch)
		: base(watershedGeneration, stopwatch)
	{
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(LargeChunkMapCoordinate coordinate, out LargeWatershedChunk chunk)
	{
		chunk = watershedGeneration.chunkStorage.GetLarge((X: coordinate.X, Z: coordinate.Z));
		if (chunk == null)
		{
			return FindOrGenerateChunkResult.OutOfBounds;
		}
		return FindOrGenerateChunkResult.Found;
	}

	protected override StreamSystem<LargeChunkMapCoordinate> GetStreamSystem(LargeChunkMapCoordinate drainCoordinate)
	{
		return watershedGeneration.chunkStorage.GetLargeStreamSystem(drainCoordinate);
	}

	protected override ConcurrentHashSet<LargeChunkMapCoordinate> GetPotentialMainStreamPath(LargeWatershedChunk chunk)
	{
		return chunk.LargeMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
	}

	protected override MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> GetMainStreamContainer(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<LargeChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> GetConflictingStreams(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<LargeChunkMapCoordinate> stream, Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override LargeChunkMapCoordinate GetDrainCoordinate(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override double GetTotalFlow(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.TotalFlow;
	}

	protected override int GetStrongerStreamChainDepth(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.StrongerStreamChainDepth;
	}

	protected override void SetStrongerStreamChainDepth(StreamSystem<LargeChunkMapCoordinate> stream, int depth)
	{
		stream.StrongerStreamChainDepth = depth;
	}
}
