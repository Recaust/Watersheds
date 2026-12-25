using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ProtoBuf;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class MainStreamChunkCoordinatesContainer<TCoordinate> : LockAble<MainStreamChunkCoordinatesContainer<TCoordinate>> where TCoordinate : struct, IChunkCoordinate
{
	private ReaderWriterLockSlim _parentLock;

	[ProtoMember(2)]
	private readonly List<StreamChunkSection<TCoordinate>> _serializedStreamChunkCoordinates = new List<StreamChunkSection<TCoordinate>>();

	private List<StreamChunkSection<TCoordinate>> _orderedList = new List<StreamChunkSection<TCoordinate>>();

	private HashSet<TCoordinate> _uniqueSet = new HashSet<TCoordinate>();

	private readonly object _valueLock = new object();

	[ProtoMember(1)]
	public int Version { get; set; }

	public int Count => WithLock(_valueLock, () => _orderedList.Count);

	internal void SetParentLock(ReaderWriterLockSlim parentLock)
	{
		_parentLock = parentLock;
	}

	public MainStreamChunkCoordinatesContainer()
	{
		Version = 11;
	}

	public bool TryAdd(StreamChunkSection<TCoordinate> section)
	{
		return WithLock(_valueLock, () =>
		{
			if (_uniqueSet.Add(section.worldChunkCoordinate))
			{
				_orderedList.Add(section);
				return true;
			}
			return false;
		});
	}

	public bool Contains(TCoordinate coordinate)
	{
		return WithLock(_valueLock, () => _uniqueSet.Contains(coordinate));
	}

	public StreamChunkSection<TCoordinate> GetAt(int index)
	{
		return WithLock(_valueLock, () =>
		{
			if (index < 0 || index >= _orderedList.Count)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			return _orderedList[index];
		});
	}

	public IReadOnlyList<StreamChunkSection<TCoordinate>> GetOrderedSections()
	{
		return WithLock(_valueLock, () => new List<StreamChunkSection<TCoordinate>>(_orderedList));
	}

	public IReadOnlyList<TCoordinate> GetOrderedCoordinates()
	{
		return WithLock(_valueLock, () => _orderedList.Select((StreamChunkSection<TCoordinate> s) => s.worldChunkCoordinate).ToList());
	}

	public ConcurrentHashSet<StreamChunkSection<TCoordinate>> ToConcurrentHashSet()
	{
		return WithLock(_valueLock, () =>
		{
			ConcurrentHashSet<StreamChunkSection<TCoordinate>> concurrentHashSet = new ConcurrentHashSet<StreamChunkSection<TCoordinate>>();
			foreach (StreamChunkSection<TCoordinate> ordered in _orderedList)
			{
				concurrentHashSet.TryAdd(ordered);
			}
			return concurrentHashSet;
		});
	}

	public void TruncateAt(int lastIndexToKeep)
	{
		WithLock(_valueLock, () =>
		{
			if (lastIndexToKeep < 0 || lastIndexToKeep >= _orderedList.Count)
			{
				throw new ArgumentOutOfRangeException("lastIndexToKeep");
			}
			int num = _orderedList.Count - lastIndexToKeep - 1;
			if (num > 0)
			{
				for (int num2 = _orderedList.Count - 1; num2 > lastIndexToKeep; num2--)
				{
					_uniqueSet.Remove(_orderedList[num2].worldChunkCoordinate);
					_orderedList.RemoveAt(num2);
				}
			}
		});
	}

	[ProtoBeforeSerialization]
	private void BeforeSerialization()
	{
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, () =>
			{
				_serializedStreamChunkCoordinates.Clear();
				_serializedStreamChunkCoordinates.AddRange(_orderedList);
			});
		}
		else
		{
			_serializedStreamChunkCoordinates.Clear();
			_serializedStreamChunkCoordinates.AddRange(_orderedList);
		}
	}

	[ProtoAfterDeserialization]
	private void AfterDeserialization()
	{
		if (_orderedList == null)
		{
			_orderedList = new List<StreamChunkSection<TCoordinate>>();
		}
		if (_uniqueSet == null)
		{
			_uniqueSet = new HashSet<TCoordinate>();
		}
		if (_serializedStreamChunkCoordinates == null)
		{
			return;
		}
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, () =>
			{
				_orderedList.Clear();
				_uniqueSet.Clear();
				foreach (StreamChunkSection<TCoordinate> serializedStreamChunkCoordinate in _serializedStreamChunkCoordinates)
				{
					if (_uniqueSet.Add(serializedStreamChunkCoordinate.worldChunkCoordinate))
					{
						_orderedList.Add(serializedStreamChunkCoordinate);
					}
				}
				TrimSerializationBuffer();
			});
			return;
		}
		_orderedList.Clear();
		_uniqueSet.Clear();
		foreach (StreamChunkSection<TCoordinate> serializedStreamChunkCoordinate2 in _serializedStreamChunkCoordinates)
		{
			if (_uniqueSet.Add(serializedStreamChunkCoordinate2.worldChunkCoordinate))
			{
				_orderedList.Add(serializedStreamChunkCoordinate2);
			}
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
		_serializedStreamChunkCoordinates.Clear();
		_serializedStreamChunkCoordinates.TrimExcess();
	}
}
