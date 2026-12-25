using System.Collections.Generic;
using ProtoBuf;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class InheritableSampleData
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public Dictionary<QuadrantIndex, List<SamplePosition>> AllPositionsByQuadrant { get; init; }

	[ProtoMember(3)]
	public Dictionary<SamplePosition, int> SampledHeights { get; init; }

	internal InheritableSampleData()
	{
		Version = 11;
	}
}
