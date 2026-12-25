using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.WorldGen.Storage.ProtoBufContainers;

[ProtoContract]
public class PendingWaterSpreadsContainer
{
	[ProtoMember(2)]
	private List<WaterSpreadPositionProto> _pendingWaterSpreads = new List<WaterSpreadPositionProto>();

	[ProtoMember(1)]
	public int Version { get; set; }

	public List<WaterSpreadPositionProto> PendingWaterSpreads
	{
		get
		{
			return _pendingWaterSpreads ?? (_pendingWaterSpreads = new List<WaterSpreadPositionProto>());
		}
		set
		{
			_pendingWaterSpreads = value ?? new List<WaterSpreadPositionProto>();
		}
	}

	public PendingWaterSpreadsContainer()
	{
		Version = 11;
	}

	public void AddPendingSpread(WaterSpreadPositionProto spread)
	{
		PendingWaterSpreads.Add(spread);
	}

	public void Clear()
	{
		PendingWaterSpreads.Clear();
	}
}
