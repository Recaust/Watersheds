using ProtoBuf;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class FinalPreparationData
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public SmallChunkMapCoordinate? WithinFinalPreparationRadiusOfThisChunk { get; init; }

	internal FinalPreparationData()
	{
		Version = 11;
	}
}
