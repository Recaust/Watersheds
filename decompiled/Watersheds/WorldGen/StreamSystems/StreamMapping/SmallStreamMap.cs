using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class SmallStreamMap : StreamMap<SmallChunkMapCoordinate>
{
	public SmallStreamMap(SmallChunkMapCoordinate drainCoordinate, MainStreamMap<SmallChunkMapCoordinate> mainStreamMap, int? mainStreamChunkCount = null)
		: base(drainCoordinate, mainStreamMap, mainStreamChunkCount)
	{
	}

	public SmallStreamMap(MainStreamMap<SmallChunkMapCoordinate> mainStreamMap)
		: base(mainStreamMap)
	{
	}

	public static SmallStreamMap FromStreamSystem(StreamSystem<SmallChunkMapCoordinate> stream, MainStreamMap<SmallChunkMapCoordinate> mainStreamMap = null)
	{
		(bool Meandering, bool Braided) tuple = StreamMap<SmallChunkMapCoordinate>.ResolveMeanderAndBraidFlags(stream.DrainCoordinate);
		bool item = tuple.Meandering;
		bool item2 = tuple.Braided;
		bool deferMeandering = item2 & item;
		if (mainStreamMap == null)
		{
			mainStreamMap = new MainStreamMap<SmallChunkMapCoordinate>(stream.DrainCoordinate, stream.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), null, 1, deferMeandering);
		}
		return new SmallStreamMap(stream.DrainCoordinate, mainStreamMap, stream.MainStreamChunkCoordinatesContainer?.Count);
	}
}
