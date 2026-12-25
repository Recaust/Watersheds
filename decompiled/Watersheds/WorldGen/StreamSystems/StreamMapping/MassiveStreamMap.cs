using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class MassiveStreamMap : StreamMap<MassiveChunkMapCoordinate>
{
	public MassiveStreamMap(MassiveChunkMapCoordinate drainCoordinate, MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap, int? mainStreamChunkCount = null)
		: base(drainCoordinate, mainStreamMap, mainStreamChunkCount)
	{
	}

	public MassiveStreamMap(MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap)
		: base(mainStreamMap)
	{
	}

	public static MassiveStreamMap FromStreamSystem(StreamSystem<MassiveChunkMapCoordinate> stream, MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = null)
	{
		(bool Meandering, bool Braided) tuple = StreamMap<MassiveChunkMapCoordinate>.ResolveMeanderAndBraidFlags(stream.DrainCoordinate);
		bool item = tuple.Meandering;
		bool item2 = tuple.Braided;
		bool deferMeandering = item2 & item;
		if (mainStreamMap == null)
		{
			mainStreamMap = new MainStreamMap<MassiveChunkMapCoordinate>(stream.DrainCoordinate, stream.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), null, WatershedsConfigAccess.STREAM_MAP_BLOCK_COLUMNS_PER_PIXEL, deferMeandering);
		}
		return new MassiveStreamMap(stream.DrainCoordinate, mainStreamMap, stream.MainStreamChunkCoordinatesContainer?.Count);
	}
}
