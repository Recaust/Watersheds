using System;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class CrossScaleGates
{
	private static readonly CrossScaleGate[][] gatesByScale;

	static CrossScaleGates()
	{
		gatesByScale = new CrossScaleGate[3][];
		int localPrerequisite = WorkUnitDefinitions.LARGE_MAIN_STREAM_PATH_BASE + WorkUnitDefinitions.PathingIterations - 1;
		int num = WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		int localPrerequisite2 = WorkUnitDefinitions.SMALL_MAIN_STREAM_PATH_BASE + WorkUnitDefinitions.PathingIterations - 1;
		int localPrerequisite3 = WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.ValidationRestarts - 1;
		gatesByScale[0] = Array.Empty<CrossScaleGate>();
		if (WorkUnitDefinitions.Layout(ChunkScale.Massive).IsEmpty)
		{
			gatesByScale[1] = Array.Empty<CrossScaleGate>();
		}
		else
		{
			int parentRequiredUnit = WorkUnitDefinitions.MASSIVE_MAIN_STREAM_VALIDATION_BASE + WorkUnitDefinitions.MassiveValidationRestarts - 1;
			gatesByScale[1] = new CrossScaleGate[2]
			{
				new CrossScaleGate(localPrerequisite, WorkUnitDefinitions.LARGE_MAIN_STREAM_VALIDATION_BASE, parentRequiredUnit),
				new CrossScaleGate(num, WorkUnitDefinitions.LARGE_FINAL_PREPARATION, WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION)
			};
		}
		gatesByScale[2] = new CrossScaleGate[2]
		{
			new CrossScaleGate(localPrerequisite2, WorkUnitDefinitions.SMALL_MAIN_STREAM_VALIDATION_BASE, num),
			new CrossScaleGate(localPrerequisite3, WorkUnitDefinitions.SMALL_FINAL_PREPARATION, WorkUnitDefinitions.LARGE_FINAL_PREPARATION)
		};
	}

	public static CrossScaleGate[] For(ChunkScale scale)
	{
		return gatesByScale[(int)scale];
	}
}
