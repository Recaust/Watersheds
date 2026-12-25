using System.Threading;
using ProtoBuf;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class MainStreamPathsContainer<TCoordinate> : LockAble<MainStreamPathsContainer<TCoordinate>> where TCoordinate : struct, IChunkCoordinate
{
	private ReaderWriterLockSlim _parentLock;

	[ProtoMember(2)]
	public readonly PotentialStreamsDrainCoordinatesByStageContainer<TCoordinate> _potentialStreamsDrainCoordinatesByStageContainer = new PotentialStreamsDrainCoordinatesByStageContainer<TCoordinate>();

	private readonly object _potentialStreamsDrainCoordinatesByStageContainerLock = new object();

	[ProtoMember(1)]
	public int Version { get; set; }

	public PotentialStreamsDrainCoordinatesByStageContainer<TCoordinate> PotentialStreamsDrainCoordinatesByStageContainer => WithLock(_potentialStreamsDrainCoordinatesByStageContainerLock, () =>
	{
		_potentialStreamsDrainCoordinatesByStageContainer.SetParentLock(_parentLock);
		return _potentialStreamsDrainCoordinatesByStageContainer;
	});

	internal void SetParentLock(ReaderWriterLockSlim parentLock)
	{
		_parentLock = parentLock;
	}

	public MainStreamPathsContainer()
	{
		Version = 11;
		for (int i = 0; i < WatershedsConfigAccess.MAIN_STREAM_PATH_ITERATION_DISTANCE; i++)
		{
			_potentialStreamsDrainCoordinatesByStageContainer.Value.TryAdd(i, new ConcurrentHashSet<TCoordinate>());
		}
	}
}
