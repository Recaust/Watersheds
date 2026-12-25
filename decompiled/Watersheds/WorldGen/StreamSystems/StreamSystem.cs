using System;
using System.Collections.Generic;
using System.Threading;
using ProtoBuf;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;

namespace Watersheds.WorldGen.StreamSystems;

[ProtoContract]
public class StreamSystem<TCoordinate> : LockAble<StreamSystem<TCoordinate>> where TCoordinate : struct, IChunkCoordinate
{
	[ProtoContract]
	public class ValidToGenerate : LockAble<ValidToGenerate>
	{
		[ProtoContract]
		public enum OverrideType
		{
			[ProtoEnum(Name = "ByLargerStream")]
			ByLargerStream,
			[ProtoEnum(Name = "TooShort")]
			TooShort,
			[ProtoEnum(Name = "Valid")]
			Valid,
			[ProtoEnum(Name = "NotYetDetermined")]
			NotYetDetermined,
			[ProtoEnum(Name = "InvalidStream")]
			InvalidStream,
			[ProtoEnum(Name = "NearOutOfBoundsArea")]
			NearOutOfBoundsArea,
			[ProtoEnum(Name = "ByStrongerStreamChainSafeguard")]
			ByStrongerStreamChainSafeguard,
			[ProtoEnum(Name = "ByLargeScaleStream")]
			ByLargeScaleStream,
			[ProtoEnum(Name = "ByMassiveScaleStream")]
			ByMassiveScaleStream
		}

		[ProtoMember(2)]
		private OverrideType _status = OverrideType.NotYetDetermined;

		private readonly object _statusLock = new object();

		[ProtoMember(3)]
		private TCoordinate _firstOverriddenAt;

		private readonly object _firstOverriddenAtLock = new object();

		[ProtoMember(4)]
		private TCoordinate _drainCoordinateOfOverridingChunk;

		private readonly object _drainCoordinateOfOverridingChunkLock = new object();

		[ProtoMember(5)]
		private double _totalFlowOfOverridingChunk;

		private readonly object _totalFlowOfOverridingChunkLock = new object();

		[ProtoMember(1)]
		public int Version { get; set; }

		public OverrideType Status
		{
			get
			{
				return WithLock(_statusLock, () => _status);
			}
			set
			{
				WithLock(_statusLock, () => _status = value);
			}
		}

		public TCoordinate FirstOverriddenAt
		{
			get
			{
				return WithLock(_firstOverriddenAtLock, () => _firstOverriddenAt);
			}
			set
			{
				WithLock(_firstOverriddenAtLock, () => _firstOverriddenAt = value);
			}
		}

		public TCoordinate DrainCoordinateOfOverridingChunk
		{
			get
			{
				return WithLock(_drainCoordinateOfOverridingChunkLock, () => _drainCoordinateOfOverridingChunk);
			}
			set
			{
				WithLock(_drainCoordinateOfOverridingChunkLock, () => _drainCoordinateOfOverridingChunk = value);
			}
		}

		public double TotalFlowOfOverridingChunk
		{
			get
			{
				return WithLock(_totalFlowOfOverridingChunkLock, () => _totalFlowOfOverridingChunk);
			}
			set
			{
				WithLock(_totalFlowOfOverridingChunkLock, () => _totalFlowOfOverridingChunk = value);
			}
		}

		public ValidToGenerate()
		{
			Version = 11;
		}
	}

	private ReaderWriterLockSlim _parentLock;

	[ProtoMember(2)]
	private double _totalFlow;

	private readonly object _totalFlowLock = new object();

	[ProtoMember(4)]
	private readonly MainStreamChunkCoordinatesContainer<TCoordinate> _mainStreamChunkCoordinatesContainer = new MainStreamChunkCoordinatesContainer<TCoordinate>();

	private readonly object _mainStreamChunkCoordinatesContainerLock = new object();

	private readonly object _topOfMainStreamCoordinateLock = new object();

	[ProtoMember(6)]
	public volatile bool validationComplete;

	public readonly object influenceAdditionLock = new object();

	[ProtoMember(7)]
	public ValidToGenerate _validToGenerate = new ValidToGenerate();

	private readonly object _validToGenerateLock = new object();

	[ProtoMember(8)]
	private int _strongerStreamChainDepth = -1;

	private readonly object _strongerStreamChainDepthLock = new object();

	private Dictionary<StreamSystem<TCoordinate>, TCoordinate> _conflictingStreams;

	private readonly object _conflictingStreamsLock = new object();

	[ProtoMember(10)]
	private readonly List<TruncationEvent<TCoordinate>> _truncationsReceivedHistory = new List<TruncationEvent<TCoordinate>>();

	private readonly object _truncationsReceivedHistoryLock = new object();

	[ProtoMember(11)]
	private readonly List<TruncationEvent<TCoordinate>> _truncationsCausedHistory = new List<TruncationEvent<TCoordinate>>();

	private readonly object _truncationsCausedHistoryLock = new object();

	[ProtoMember(1)]
	public int Version { get; set; }

	public double TotalFlow
	{
		get
		{
			return WithLock(_totalFlowLock, () => _totalFlow);
		}
		set
		{
			WithLock(_totalFlowLock, () => _totalFlow = value);
		}
	}

	[ProtoMember(3)]
	public TCoordinate DrainCoordinate { get; init; }

	public MainStreamChunkCoordinatesContainer<TCoordinate> MainStreamChunkCoordinatesContainer => WithLock(_mainStreamChunkCoordinatesContainerLock, () =>
	{
		_mainStreamChunkCoordinatesContainer.SetParentLock(_parentLock);
		return _mainStreamChunkCoordinatesContainer;
	});

	[ProtoMember(5)]
	private TCoordinate _topOfMainStreamCoordinate { get; set; } = new TCoordinate();

	public TCoordinate TopOfMainStreamCoordinate
	{
		get
		{
			return WithLock(_topOfMainStreamCoordinateLock, () => _topOfMainStreamCoordinate);
		}
		set
		{
			WithLock(_topOfMainStreamCoordinateLock, () => _topOfMainStreamCoordinate = value);
		}
	}

	public ValidToGenerate Validation
	{
		get
		{
			return WithLock(_validToGenerateLock, () => _validToGenerate);
		}
		set
		{
			WithLock(_validToGenerateLock, () => _validToGenerate = value);
		}
	}

	public int StrongerStreamChainDepth
	{
		get
		{
			return WithLock(_strongerStreamChainDepthLock, () => _strongerStreamChainDepth);
		}
		set
		{
			WithLock(_strongerStreamChainDepthLock, () => _strongerStreamChainDepth = value);
		}
	}

	public Dictionary<StreamSystem<TCoordinate>, TCoordinate> ConflictingStreams
	{
		get
		{
			return WithLock(_conflictingStreamsLock, () => _conflictingStreams);
		}
		set
		{
			WithLock(_conflictingStreamsLock, () => _conflictingStreams = value);
		}
	}

	[ProtoMember(14)]
	public ParentStreamConnection ParentConnection { get; set; }

	public List<TruncationEvent<TCoordinate>> TruncationsReceivedHistory => WithLock(_truncationsReceivedHistoryLock, () => new List<TruncationEvent<TCoordinate>>(_truncationsReceivedHistory));

	public List<TruncationEvent<TCoordinate>> TruncationsCausedHistory => WithLock(_truncationsCausedHistoryLock, () => new List<TruncationEvent<TCoordinate>>(_truncationsCausedHistory));

	internal void SetParentLock(ReaderWriterLockSlim parentLock)
	{
		_parentLock = parentLock;
	}

	public void AddReceivedTruncation(TruncationEvent<TCoordinate> truncation)
	{
		WithLock(_truncationsReceivedHistoryLock, () =>
		{
			_truncationsReceivedHistory.Add(truncation);
		});
	}

	public void AddCausedTruncation(TruncationEvent<TCoordinate> truncation)
	{
		WithLock(_truncationsCausedHistoryLock, () =>
		{
			_truncationsCausedHistory.Add(truncation);
		});
	}

	public StreamSystem(StreamChunkSection<TCoordinate> drainSection)
	{
		Version = 11;
		DrainCoordinate = drainSection.worldChunkCoordinate;
		TopOfMainStreamCoordinate = drainSection.worldChunkCoordinate;
		AddMainStreamChunkCoord(drainSection);
	}

	internal StreamSystem()
	{
		Version = 11;
	}

	public bool AddMainStreamChunkCoord(StreamChunkSection<TCoordinate> mainStreamChunkSection)
	{
		if (MainStreamChunkCoordinatesContainer.Count >= WatershedsConfigAccess.MAX_STREAM_LENGTH)
		{
			return false;
		}
		TCoordinate worldChunkCoordinate = mainStreamChunkSection.worldChunkCoordinate;
		if (MainStreamChunkCoordinatesContainer.Count == 0)
		{
			MainStreamChunkCoordinatesContainer.TryAdd(mainStreamChunkSection);
			TopOfMainStreamCoordinate = worldChunkCoordinate;
			TotalFlow += mainStreamChunkSection.flow;
			return true;
		}
		if (MainStreamChunkCoordinatesContainer.Contains(worldChunkCoordinate))
		{
			return false;
		}
		if (!AreChunksAdjacent(TopOfMainStreamCoordinate, worldChunkCoordinate))
		{
			return false;
		}
		if (!MainStreamChunkCoordinatesContainer.TryAdd(mainStreamChunkSection))
		{
			return false;
		}
		TopOfMainStreamCoordinate = worldChunkCoordinate;
		TotalFlow += mainStreamChunkSection.flow;
		return true;
	}

	private static bool AreChunksAdjacent(TCoordinate a, TCoordinate b)
	{
		int num = Math.Abs(a.X - b.X);
		int num2 = Math.Abs(a.Z - b.Z);
		return (num == 1 && num2 == 0) || (num == 0 && num2 == 1);
	}
}
