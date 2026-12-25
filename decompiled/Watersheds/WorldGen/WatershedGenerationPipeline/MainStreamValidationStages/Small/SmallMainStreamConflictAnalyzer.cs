using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

public class SmallMainStreamConflictAnalyzer : MainStreamConflictAnalyzer<SmallChunkMapCoordinate, SmallWatershedChunk, StreamSystem<SmallChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate>>
{
	public SmallMainStreamConflictAnalyzer(WatershedGeneration watershedGeneration, Stopwatch stopwatch)
		: base(watershedGeneration, stopwatch)
	{
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(SmallChunkMapCoordinate coordinate, out SmallWatershedChunk chunk)
	{
		chunk = watershedGeneration.chunkStorage.GetSmall((X: coordinate.X, Z: coordinate.Z));
		if (chunk == null)
		{
			return FindOrGenerateChunkResult.OutOfBounds;
		}
		return FindOrGenerateChunkResult.Found;
	}

	protected override StreamSystem<SmallChunkMapCoordinate> GetStreamSystem(SmallChunkMapCoordinate drainCoordinate)
	{
		return watershedGeneration.chunkStorage.GetDrainChunksStream(drainCoordinate);
	}

	protected override ConcurrentHashSet<SmallChunkMapCoordinate> GetPotentialMainStreamPath(SmallWatershedChunk chunk)
	{
		return chunk.MainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
	}

	protected override MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> GetMainStreamContainer(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<SmallChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> GetConflictingStreams(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<SmallChunkMapCoordinate> stream, Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override SmallChunkMapCoordinate GetDrainCoordinate(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override double GetTotalFlow(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.TotalFlow;
	}

	protected override int GetStrongerStreamChainDepth(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.StrongerStreamChainDepth;
	}

	protected override void SetStrongerStreamChainDepth(StreamSystem<SmallChunkMapCoordinate> stream, int depth)
	{
		stream.StrongerStreamChainDepth = depth;
	}
}
