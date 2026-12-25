using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems;

[ProtoContract]
public class StreamChunkSection<TCoordinate> where TCoordinate : IChunkCoordinate
{
	[ProtoMember(1)]
	public readonly TCoordinate worldChunkCoordinate;

	[ProtoMember(2)]
	public readonly float heightRange;

	[ProtoMember(3)]
	public PixelMapCoordinate? streamMapCoordinate;

	[ProtoMember(4)]
	public readonly double flow;

	public StreamChunkSection()
	{
	}

	public StreamChunkSection(TCoordinate worldChunkCoordinate, float heightRange, double flow, PixelMapCoordinate? streamMapCoordinate = null)
	{
		this.worldChunkCoordinate = worldChunkCoordinate;
		this.heightRange = heightRange;
		this.flow = flow;
		this.streamMapCoordinate = streamMapCoordinate;
	}

	public virtual bool Equals(StreamChunkSection<TCoordinate> other)
	{
		if (other != null)
		{
			return worldChunkCoordinate.Equals(other.worldChunkCoordinate);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return worldChunkCoordinate.GetHashCode();
	}
}
