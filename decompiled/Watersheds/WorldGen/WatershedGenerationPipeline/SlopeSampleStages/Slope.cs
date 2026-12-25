using ProtoBuf;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

[ProtoContract]
public record Slope
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public double Magnitude { get; init; }

	[ProtoMember(3)]
	public double DegreesAngle { get; init; }

	[ProtoMember(4)]
	public int Height { get; init; }

	public Slope()
	{
		Version = 11;
	}

	public Slope(double magnitude, double inflowAnglePressure, int height)
	{
		Version = 11;
		Magnitude = magnitude;
		DegreesAngle = inflowAnglePressure;
		Height = height;
	}
}
