namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public enum WorkUnitStageType
{
	Invalid = -1,
	SmallSlopeSample,
	LargeSlopeSample,
	LargeDrainPressure,
	LargeWaterFlow,
	LargeMainStreamPathing,
	LargeMainStreamValidation,
	LargeFinalPreparation,
	SmallDrainPressure,
	SmallWaterFlow,
	SmallMainStreamPathing,
	SmallMainStreamValidation,
	SmallFinalPreparation,
	MassiveSlopeSample,
	MassiveMainStreamPathing,
	MassiveMainStreamValidation,
	MassiveFinalPreparation
}
