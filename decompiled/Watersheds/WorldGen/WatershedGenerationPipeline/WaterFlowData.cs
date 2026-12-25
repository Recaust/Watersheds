using System;
using System.Collections.Concurrent;
using ProtoBuf;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

[ProtoContract]
public class WaterFlowData
{
	[ProtoMember(2)]
	private readonly ConcurrentDictionary<int, WaterFlowCommon.FlowStage> _flowStages = new ConcurrentDictionary<int, WaterFlowCommon.FlowStage>();

	[ProtoMember(1)]
	public int Version { get; set; }

	public int FlowStageCount => _flowStages.Count;

	public int CurrentFlowStageIterationIndex => FlowStageCount - 1;

	public int PreviousFlowStageIterationIndex => CurrentFlowStageIterationIndex - 1;

	public WaterFlowCommon.FlowStage CurrentLastFlowStage
	{
		get
		{
			if (!_flowStages.TryGetValue(CurrentFlowStageIterationIndex, out var value))
			{
				return null;
			}
			return value;
		}
	}

	internal WaterFlowData()
	{
		Version = 11;
	}

	public WaterFlowData(bool initialize)
	{
		Version = 11;
	}

	public bool TryGetFlowStage(int iteration, out WaterFlowCommon.FlowStage stage)
	{
		return _flowStages.TryGetValue(iteration, out stage);
	}

	public bool HasFlowStage(int iteration)
	{
		return _flowStages.ContainsKey(iteration);
	}

	internal void AddFlowStage(int iteration, WaterFlowCommon.FlowStage stage)
	{
		if (!_flowStages.TryAdd(iteration, stage))
		{
			throw new InvalidOperationException($"FlowStage {iteration} already exists - each iteration can only be created once");
		}
	}
}
