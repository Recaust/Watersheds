using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public record StreamMapSampleWithStream<TCoordinate> : StreamMapSample where TCoordinate : IChunkCoordinate
{
	public StreamMapBase<TCoordinate> SampledStream;

	public StreamMapSampleWithStream()
	{
	}

	public StreamMapSampleWithStream(StreamMapSample baseSample, StreamMapBase<TCoordinate> sampledStream)
		: base(baseSample)
	{
		streamType = sampledStream?.StreamType ?? StreamType.Straight;
		SampledStream = sampledStream;
	}
}
