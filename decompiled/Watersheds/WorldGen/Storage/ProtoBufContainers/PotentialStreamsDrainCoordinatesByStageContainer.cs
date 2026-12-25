using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class PotentialStreamsDrainCoordinatesByStageContainer<TCoordinate> : LockAble<PotentialStreamsDrainCoordinatesByStageContainer<TCoordinate>> where TCoordinate : struct, IChunkCoordinate
{
	[ProtoContract]
	public class StageStreamsDrainCoordinatesPair : LockAble<StageStreamsDrainCoordinatesPair>
	{
		[ProtoMember(2)]
		private int _stage;

		private readonly object _streamsDrainCoordinatesLock = new object();

		[ProtoMember(1)]
		public int Version { get; set; }

		public int Stage
		{
			get
			{
				return Interlocked.CompareExchange(ref _stage, 0, 0);
			}
			set
			{
				Interlocked.Exchange(ref _stage, value);
			}
		}

		[ProtoMember(3)]
		private List<TCoordinate> _streamsDrainCoordinates { get; set; }

		public List<TCoordinate> StreamsDrainCoordinates
		{
			get
			{
				return WithLock(_streamsDrainCoordinatesLock, () => _streamsDrainCoordinates);
			}
			set
			{
				WithLock(_streamsDrainCoordinatesLock, () => _streamsDrainCoordinates = value);
			}
		}

		public StageStreamsDrainCoordinatesPair(int stage, List<TCoordinate> streamsDrainCoordinates)
		{
			Version = 11;
			_stage = stage;
			_streamsDrainCoordinates = streamsDrainCoordinates;
		}

		public StageStreamsDrainCoordinatesPair()
		{
			Version = 11;
		}
	}

	private ReaderWriterLockSlim _parentLock;

	[ProtoMember(2)]
	private readonly List<StageStreamsDrainCoordinatesPair> _serializedPotentialStreamsByStage = new List<StageStreamsDrainCoordinatesPair>();

	private ConcurrentDictionary<int, ConcurrentHashSet<TCoordinate>> _value = new ConcurrentDictionary<int, ConcurrentHashSet<TCoordinate>>();

	private readonly object _valueLock = new object();

	[ProtoMember(1)]
	public int Version { get; set; }

	public ConcurrentDictionary<int, ConcurrentHashSet<TCoordinate>> Value
	{
		get
		{
			return WithLock(_valueLock, () =>
			{
				if (_value == null)
				{
					_value = new ConcurrentDictionary<int, ConcurrentHashSet<TCoordinate>>();
					if (_serializedPotentialStreamsByStage != null)
					{
						foreach (StageStreamsDrainCoordinatesPair item in _serializedPotentialStreamsByStage)
						{
							if (item.StreamsDrainCoordinates != null)
							{
								_value[item.Stage] = new ConcurrentHashSet<TCoordinate>(item.StreamsDrainCoordinates);
							}
							else
							{
								_value[item.Stage] = new ConcurrentHashSet<TCoordinate>();
							}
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

	public PotentialStreamsDrainCoordinatesByStageContainer()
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
				_serializedPotentialStreamsByStage.Clear();
				foreach (KeyValuePair<int, ConcurrentHashSet<TCoordinate>> item3 in _value)
				{
					StageStreamsDrainCoordinatesPair item2 = new StageStreamsDrainCoordinatesPair(item3.Key, Enumerable.ToList(item3.Value));
					_serializedPotentialStreamsByStage.Add(item2);
				}
			});
			return;
		}
		_serializedPotentialStreamsByStage.Clear();
		foreach (KeyValuePair<int, ConcurrentHashSet<TCoordinate>> item4 in _value)
		{
			StageStreamsDrainCoordinatesPair item = new StageStreamsDrainCoordinatesPair(item4.Key, Enumerable.ToList(item4.Value));
			_serializedPotentialStreamsByStage.Add(item);
		}
	}

	[ProtoAfterDeserialization]
	private void AfterDeserialization()
	{
		if (_value == null)
		{
			_value = new ConcurrentDictionary<int, ConcurrentHashSet<TCoordinate>>();
		}
		if (_serializedPotentialStreamsByStage == null)
		{
			return;
		}
		ReaderWriterLockSlim parentLock = _parentLock;
		if (parentLock == null || !parentLock.IsWriteLockHeld)
		{
			WithLock(_valueLock, () =>
			{
				_value.Clear();
				foreach (StageStreamsDrainCoordinatesPair item in _serializedPotentialStreamsByStage)
				{
					if (item.StreamsDrainCoordinates != null)
					{
						_value[item.Stage] = new ConcurrentHashSet<TCoordinate>(item.StreamsDrainCoordinates);
					}
					else
					{
						_value[item.Stage] = new ConcurrentHashSet<TCoordinate>();
					}
				}
				TrimSerializationBuffer();
			});
			return;
		}
		_value.Clear();
		foreach (StageStreamsDrainCoordinatesPair item2 in _serializedPotentialStreamsByStage)
		{
			if (item2.StreamsDrainCoordinates != null)
			{
				_value[item2.Stage] = new ConcurrentHashSet<TCoordinate>(item2.StreamsDrainCoordinates);
			}
			else
			{
				_value[item2.Stage] = new ConcurrentHashSet<TCoordinate>();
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
		_serializedPotentialStreamsByStage.Clear();
		_serializedPotentialStreamsByStage.TrimExcess();
	}

	public void ClearData()
	{
		WithLock(_valueLock, _value.Clear);
		_serializedPotentialStreamsByStage.Clear();
	}
}
