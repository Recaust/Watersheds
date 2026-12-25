using ProtoBuf;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class DrainPressureData
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public required WaterFlowCommon.FlowStage DrainchunkPressureFlowStage { get; init; }

	[ProtoMember(3)]
	public ClosestDrainChunk? ClosestDrainChunk { get; init; }

	[ProtoMember(4)]
	public required int ChunkDistanceSearchedForNearbyDrain { get; init; }

	internal DrainPressureData()
	{
		Version = 11;
	}
}
