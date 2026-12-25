using System.Threading;
using ProtoBuf;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class MainStreamPathingData<TCoordinate> where TCoordinate : struct, IChunkCoordinate
{
	[ProtoMember(2)]
	internal int PathingIterationRef = -1;

	[ProtoMember(1)]
	public int Version { get; set; }

	public int CurrentPathingIterationIndex
	{
		get
		{
			return Interlocked.CompareExchange(ref PathingIterationRef, 0, 0);
		}
		set
		{
			Interlocked.Exchange(ref PathingIterationRef, value);
		}
	}

	[ProtoMember(3)]
	public StreamSystem<TCoordinate> DrainChunkStream { get; set; }

	public StreamValidationOutcome<TCoordinate> DrainChunkStreamOutcome { get; set; }

	[ProtoMember(4)]
	public StreamsDrainCoordinatesContainer<TCoordinate> PotentialFinalMainStreamPath { get; } = new StreamsDrainCoordinatesContainer<TCoordinate>();

	[ProtoMember(5)]
	public MainStreamPathsContainer<TCoordinate> MainStreamPathsContainer { get; } = new MainStreamPathsContainer<TCoordinate>();

	[ProtoMember(6)]
	public bool IsDrainAreaLargeEnoughForStream { get; set; }

	internal MainStreamPathingData()
	{
		Version = 11;
	}

	public bool TryAddStream(int stage, TCoordinate streamDrainCoordinate)
	{
		ConcurrentHashSet<TCoordinate> orAdd = MainStreamPathsContainer.PotentialStreamsDrainCoordinatesByStageContainer.Value.GetOrAdd(stage, (int _) => new ConcurrentHashSet<TCoordinate>());
		return orAdd.TryAdd(streamDrainCoordinate);
	}

	public bool TryGetStreams(int stage, out ConcurrentHashSet<TCoordinate> streamsDrainCoordinates)
	{
		if (!MainStreamPathsContainer.PotentialStreamsDrainCoordinatesByStageContainer.Value.TryGetValue(stage, out var value))
		{
			streamsDrainCoordinates = null;
			return false;
		}
		streamsDrainCoordinates = value;
		return true;
	}
}
