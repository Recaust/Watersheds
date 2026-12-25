using ProtoBuf;

namespace Watersheds.WorldGen;

[ProtoContract]
public enum GenerationStage
{
	[ProtoEnum(Name = "NotStarted")]
	NotStarted = 0,
	[ProtoEnum(Name = "SmallSlopeSample")]
	SmallSlopeSample = 1,
	[ProtoEnum(Name = "LargeSlopeSample")]
	LargeSlopeSample = 2,
	[ProtoEnum(Name = "LargeDrainPressure")]
	LargeDrainPressure = 3,
	[ProtoEnum(Name = "LargeWaterFlow")]
	LargeWaterFlow = 4,
	[ProtoEnum(Name = "LargeMainStreamPathing")]
	LargeMainStreamPathing = 5,
	[ProtoEnum(Name = "LargeMainStreamValidation")]
	LargeMainStreamValidation = 6,
	[ProtoEnum(Name = "LargeFinalPreparation")]
	LargeFinalPreparation = 8,
	[ProtoEnum(Name = "SmallDrainPressure")]
	SmallDrainPressure = 9,
	[ProtoEnum(Name = "SmallWaterFlow")]
	SmallWaterFlow = 10,
	[ProtoEnum(Name = "SmallMainStreamPathing")]
	SmallMainStreamPathing = 11,
	[ProtoEnum(Name = "SmallMainStreamValidation")]
	SmallMainStreamValidation = 12,
	[ProtoEnum(Name = "SmallFinalPreparation")]
	SmallFinalPreparation = 14,
	[ProtoEnum(Name = "MassiveSlopeSample")]
	MassiveSlopeSample = 15,
	[ProtoEnum(Name = "MassiveMainStreamPathing")]
	MassiveMainStreamPathing = 16,
	[ProtoEnum(Name = "MassiveMainStreamValidation")]
	MassiveMainStreamValidation = 17,
	[ProtoEnum(Name = "MassiveFinalPreparation")]
	MassiveFinalPreparation = 18
}
