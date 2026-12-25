using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;

[ProtoContract]
public struct ClosestDrainChunk
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public int DistanceAway { get; set; }

	[ProtoMember(3)]
	public SmallChunkMapCoordinate Coordinate { get; set; }

	public ClosestDrainChunk()
	{
		Version = 11;
		DistanceAway = 0;
		Coordinate = default;
	}

	public ClosestDrainChunk(int distanceAway, SmallChunkMapCoordinate coordinate)
	{
		Version = 11;
		DistanceAway = distanceAway;
		Coordinate = coordinate;
	}
}
