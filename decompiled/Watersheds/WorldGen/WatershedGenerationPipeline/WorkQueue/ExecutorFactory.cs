using System;
using Vintagestory.API.Server;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages.Small;
using Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Massive;
using Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages.Small;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Massive;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;
using Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Massive;
using Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages.Small;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Massive;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public class ExecutorFactory
{
	private readonly IWorkUnitExecutor[] executors;

	public ExecutorFactory(ICoreServerAPI api, int regionSize, GenTerraSampler terrainSampler)
	{
		int num = Enum.GetValues<WorkUnitStageType>().Length;
		executors = new IWorkUnitExecutor[num];
		int seed = api.WorldManager.Seed;
		executors[0] = new SmallSlopeSampleExecutor(api, regionSize, terrainSampler);
		executors[7] = new SmallDrainPressureExecutor();
		executors[8] = new SmallWaterFlowExecutor();
		executors[9] = new SmallMainStreamPathingExecutor();
		executors[10] = new SmallMainStreamValidationExecutor();
		executors[11] = new SmallFinalPreparationExecutor();
		executors[1] = new LargeSlopeSampleExecutor(terrainSampler, seed);
		executors[2] = new LargeDrainPressureExecutor();
		executors[3] = new LargeWaterFlowExecutor();
		executors[4] = new LargeMainStreamPathingExecutor();
		executors[5] = new LargeMainStreamValidationExecutor();
		executors[6] = new LargeFinalPreparationExecutor();
		executors[12] = new MassiveSlopeSampleExecutor(terrainSampler, seed);
		executors[13] = new MassiveMainStreamPathingExecutor();
		executors[14] = new MassiveMainStreamValidationExecutor();
		executors[15] = new MassiveFinalPreparationExecutor();
	}

	public IWorkUnitExecutor GetExecutor(int workUnit)
	{
		WorkUnitStageType item = WorkUnitDefinitions.ParseWorkUnit(workUnit).stageType;
		if (item == WorkUnitStageType.Invalid)
		{
			throw new ArgumentOutOfRangeException("workUnit", $"Invalid work unit: {workUnit}. Total work units: {WorkUnitDefinitions.TOTAL_WORK_UNITS_COUNT}");
		}
		return executors[(int)item] ?? throw new InvalidOperationException($"No executor registered for stage type: {item}");
	}
}
