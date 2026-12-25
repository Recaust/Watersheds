using ProtoBuf;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class SlopeSampleData
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public required MapCoordinate LowestSampledPointOnChunk { get; init; }

	[ProtoMember(3)]
	public required WaterFlowCommon.FlowStage SlopeSampleFlowStage { get; init; }

	[ProtoMember(4)]
	public required bool IsTerrainTooRoughForStreams { get; init; }

	[ProtoMember(5)]
	public required int HeightRange { get; init; }

	[ProtoMember(6)]
	public int[] SampleHeights { get; init; }

	[ProtoMember(7)]
	public MapCoordinate[] SampleWorldCoordinates { get; init; }

	internal SlopeSampleData()
	{
		Version = 11;
	}
}
