using System.Collections.Generic;
using System.Threading;
using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class StreamsDrainCoordinatesContainer<TCoordinate> : LockAble<StreamsDrainCoordinatesContainer<TCoordinate>> where TCoordinate : struct, IChunkCoordinate
{
	private ReaderWriterLockSlim _parentLock;

	private ConcurrentHashSet<TCoordinate> _value = new ConcurrentHashSet<TCoordinate>();

	private readonly object _valueLock = new object();

	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	private List<TCoordinate> _concurrentHashSetOfStreamDrainCoordinates { get; set; } = new List<TCoordinate>();

	public ConcurrentHashSet<TCoordinate> Value
	{
		get
		{
			return WithLock(_valueLock, () =>
			{
				if (_value == null)
				{
					_value = new ConcurrentHashSet<TCoordinate>();
					if (_concurrentHashSetOfStreamDrainCoordinates != null)
					{
						foreach (TCoordinate concurrentHashSetOfStreamDrainCoordinate in _concurrentHashSetOfStreamDrainCoordinates)
						{
							_value.TryAdd(concurrentHashSetOfStreamDrainCoordinate);
						}
					}
				}
				return _value;
			});
		}
		set
		{
			WithLock(_valueLock, () => _value = value);
		}
	}

	internal void SetParentLock(ReaderWriterLockSlim parentLock)
	{
		_parentLock = parentLock;
	}

	public StreamsDrainCoordinatesContainer()
	{
		Version = 11;
	}

	[ProtoBeforeSerialization]
	private void BeforeSerialization()
	{
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, () =>
			{
				_concurrentHashSetOfStreamDrainCoordinates.Clear();
				foreach (TCoordinate item in _value)
				{
					_concurrentHashSetOfStreamDrainCoordinates.Add(item);
				}
			});
			return;
		}
		_concurrentHashSetOfStreamDrainCoordinates.Clear();
		foreach (TCoordinate item2 in _value)
		{
			_concurrentHashSetOfStreamDrainCoordinates.Add(item2);
		}
	}

	[ProtoAfterDeserialization]
	private void AfterDeserialization()
	{
		if (_value == null)
		{
			_value = new ConcurrentHashSet<TCoordinate>();
		}
		if (_concurrentHashSetOfStreamDrainCoordinates == null)
		{
			return;
		}
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, () =>
			{
				_value.Clear();
				foreach (TCoordinate concurrentHashSetOfStreamDrainCoordinate in _concurrentHashSetOfStreamDrainCoordinates)
				{
					_value.TryAdd(concurrentHashSetOfStreamDrainCoordinate);
				}
				TrimSerializationBuffer();
			});
			return;
		}
		_value.Clear();
		foreach (TCoordinate concurrentHashSetOfStreamDrainCoordinate2 in _concurrentHashSetOfStreamDrainCoordinates)
		{
			_value.TryAdd(concurrentHashSetOfStreamDrainCoordinate2);
		}
		TrimSerializationBuffer();
	}

	[ProtoAfterSerialization]
	private void AfterSerialization()
	{
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, TrimSerializationBuffer);
		}
		else
		{
			TrimSerializationBuffer();
		}
	}

	private void TrimSerializationBuffer()
	{
		List<TCoordinate> concurrentHashSetOfStreamDrainCoordinates = _concurrentHashSetOfStreamDrainCoordinates;
		if (concurrentHashSetOfStreamDrainCoordinates != null)
		{
			concurrentHashSetOfStreamDrainCoordinates.Clear();
			concurrentHashSetOfStreamDrainCoordinates.TrimExcess();
		}
	}

	public void ClearData()
	{
		WithLock(_valueLock, _value.Clear);
		_concurrentHashSetOfStreamDrainCoordinates.Clear();
	}
}
