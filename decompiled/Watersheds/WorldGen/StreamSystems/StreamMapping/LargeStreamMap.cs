using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class LargeStreamMap : StreamMap<LargeChunkMapCoordinate>
{
	public LargeStreamMap(LargeChunkMapCoordinate drainCoordinate, MainStreamMap<LargeChunkMapCoordinate> mainStreamMap, int? mainStreamChunkCount = null)
		: base(drainCoordinate, mainStreamMap, mainStreamChunkCount)
	{
	}

	public LargeStreamMap(MainStreamMap<LargeChunkMapCoordinate> mainStreamMap)
		: base(mainStreamMap)
	{
	}

	public static LargeStreamMap FromStreamSystem(StreamSystem<LargeChunkMapCoordinate> stream, MainStreamMap<LargeChunkMapCoordinate> mainStreamMap = null)
	{
		(bool Meandering, bool Braided) tuple = StreamMap<LargeChunkMapCoordinate>.ResolveMeanderAndBraidFlags(stream.DrainCoordinate);
		bool item = tuple.Meandering;
		bool item2 = tuple.Braided;
		bool deferMeandering = item2 & item;
		if (mainStreamMap == null)
		{
			mainStreamMap = new MainStreamMap<LargeChunkMapCoordinate>(stream.DrainCoordinate, stream.MainStreamChunkCoordinatesContainer.ToConcurrentHashSet(), null, 1, deferMeandering);
		}
		return new LargeStreamMap(stream.DrainCoordinate, mainStreamMap, stream.MainStreamChunkCoordinatesContainer?.Count);
	}
}
