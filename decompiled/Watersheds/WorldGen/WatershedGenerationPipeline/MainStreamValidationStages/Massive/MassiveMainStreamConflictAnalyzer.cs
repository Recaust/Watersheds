using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.GenMapsReplacement;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Massive;

public class MassiveMainStreamConflictAnalyzer : MainStreamConflictAnalyzer<MassiveChunkMapCoordinate, MassiveWatershedChunk, StreamSystem<MassiveChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate>>
{
	public MassiveMainStreamConflictAnalyzer(WatershedGeneration watershedGeneration, Stopwatch stopwatch)
		: base(watershedGeneration, stopwatch)
	{
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(MassiveChunkMapCoordinate coordinate, out MassiveWatershedChunk chunk)
	{
		chunk = watershedGeneration.chunkStorage.GetMassive((X: coordinate.X, Z: coordinate.Z));
		if (chunk != null)
		{
			return FindOrGenerateChunkResult.Found;
		}
		return FindOrGenerateChunkResult.OutOfBounds;
	}

	protected override StreamSystem<MassiveChunkMapCoordinate> GetStreamSystem(MassiveChunkMapCoordinate drainCoordinate)
	{
		return watershedGeneration.chunkStorage.GetMassiveStreamSystem(drainCoordinate);
	}

	protected override ConcurrentHashSet<MassiveChunkMapCoordinate> GetPotentialMainStreamPath(MassiveWatershedChunk chunk)
	{
		return chunk.MassiveMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
	}

	protected override MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> GetMainStreamContainer(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<MassiveChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> GetConflictingStreams(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<MassiveChunkMapCoordinate> stream, Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override MassiveChunkMapCoordinate GetDrainCoordinate(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override double GetTotalFlow(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer.Count;
	}

	protected override int GetStrongerStreamChainDepth(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.StrongerStreamChainDepth;
	}

	protected override void SetStrongerStreamChainDepth(StreamSystem<MassiveChunkMapCoordinate> stream, int depth)
	{
		stream.StrongerStreamChainDepth = depth;
	}

	protected override bool TiebreakStreamStrength(StreamSystem<MassiveChunkMapCoordinate> stream1, StreamSystem<MassiveChunkMapCoordinate> stream2)
	{
		MassiveChunkMapCoordinate drainCoordinate = GetDrainCoordinate(stream1);
		MassiveChunkMapCoordinate drainCoordinate2 = GetDrainCoordinate(stream2);
		long num = DrainPriorityKey(drainCoordinate);
		long num2 = DrainPriorityKey(drainCoordinate2);
		if (num != num2)
		{
			return num > num2;
		}
		if (drainCoordinate.X == drainCoordinate2.X)
		{
			return drainCoordinate.Z > drainCoordinate2.Z;
		}
		return drainCoordinate.X > drainCoordinate2.X;
	}

	private long DrainPriorityKey(MassiveChunkMapCoordinate drain)
	{
		long mapGenSeed = PositionalLcgRng.DeriveMapGenSeed(watershedGeneration.api.WorldManager.Seed);
		return PositionalLcgRng.ThreadLocalPositionSeed(mapGenSeed, drain.X, drain.Z);
	}
}
