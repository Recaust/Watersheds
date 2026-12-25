namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public enum StageKind
{
	SlopeSample,
	DrainPressure,
	WaterFlow,
	Pathing,
	Validation,
	FinalPrep
}
