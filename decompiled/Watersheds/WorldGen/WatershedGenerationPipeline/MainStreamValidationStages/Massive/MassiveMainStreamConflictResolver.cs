using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Massive;

public class MassiveMainStreamConflictResolver(WatershedGeneration watershedGeneration, Stopwatch stopwatch) : MainStreamConflictResolver<MassiveChunkMapCoordinate, StreamSystem<MassiveChunkMapCoordinate>, StreamChunkSection<MassiveChunkMapCoordinate>, TruncationEvent<MassiveChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate>>(watershedGeneration, stopwatch)
{
	private readonly MassiveMainStreamConflictAnalyzer analyzer = new MassiveMainStreamConflictAnalyzer(watershedGeneration, stopwatch);

	protected override bool AnalyzerDoStreamsConflict(StreamSystem<MassiveChunkMapCoordinate> stream1, StreamSystem<MassiveChunkMapCoordinate> stream2)
	{
		return analyzer.DoStreamsConflict(stream1, stream2);
	}

	protected override bool AnalyzerIsStreamStrongerThanConflict(StreamSystem<MassiveChunkMapCoordinate> stream, StreamSystem<MassiveChunkMapCoordinate> conflictingStream)
	{
		return analyzer.IsStreamStrongerThanConflict(stream, conflictingStream);
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(MassiveChunkMapCoordinate coordinate, out WatershedChunk chunk)
	{
		if ((chunk = watershedGeneration.chunkStorage.GetMassive((X: coordinate.X, Z: coordinate.Z))) != null)
		{
			return FindOrGenerateChunkResult.Found;
		}
		return FindOrGenerateChunkResult.OutOfBounds;
	}

	protected override bool AddStreamInfluence((int X, int Z) chunkCoordinate, MassiveChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.AddMassiveStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override bool RemoveStreamInfluence((int X, int Z) chunkCoordinate, MassiveChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.RemoveMassiveStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override TruncationEvent<MassiveChunkMapCoordinate> CreateTruncationEvent(MassiveChunkMapCoordinate preTruncationSource, MassiveChunkMapCoordinate postTruncationSource, MassiveChunkMapCoordinate conflictCoord, MassiveChunkMapCoordinate strongerStreamDrain, MassiveChunkMapCoordinate weakerStreamDrain, double otherStreamFlow, double preTruncationFlow, double postTruncationFlow, int preTruncationLength, int postTruncationLength)
	{
		return new TruncationEvent<MassiveChunkMapCoordinate>
		{
			PreTruncationSourceCoordinate = preTruncationSource,
			PostTruncationSourceCoordinate = postTruncationSource,
			ConflictCoordinate = conflictCoord,
			StrongerStreamDrainCoordinate = strongerStreamDrain,
			WeakerStreamDrainCoordinate = weakerStreamDrain,
			OtherStreamTotalFlow = otherStreamFlow,
			PreTruncationTotalFlow = preTruncationFlow,
			PostTruncationTotalFlow = postTruncationFlow,
			PreTruncationLength = preTruncationLength,
			PostTruncationLength = postTruncationLength
		};
	}

	protected override MassiveChunkMapCoordinate GetDrainCoordinate(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override MassiveChunkMapCoordinate GetTopOfMainStreamCoordinate(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.TopOfMainStreamCoordinate;
	}

	protected override void SetTopOfMainStreamCoordinate(StreamSystem<MassiveChunkMapCoordinate> stream, MassiveChunkMapCoordinate coordinate)
	{
		stream.TopOfMainStreamCoordinate = coordinate;
	}

	protected override double GetTotalFlow(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.TotalFlow;
	}

	protected override void SetTotalFlow(StreamSystem<MassiveChunkMapCoordinate> stream, double flow)
	{
		stream.TotalFlow = flow;
	}

	protected override MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> GetMainStreamContainer(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<MassiveChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override void TruncateContainerAt(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container, int index)
	{
		container.TruncateAt(index);
	}

	protected override StreamChunkSection<MassiveChunkMapCoordinate> GetContainerAt(MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate> container, int index)
	{
		return container.GetAt(index);
	}

	protected override MassiveChunkMapCoordinate GetSectionCoordinate(StreamChunkSection<MassiveChunkMapCoordinate> section)
	{
		return section.worldChunkCoordinate;
	}

	protected override double GetSectionFlow(StreamChunkSection<MassiveChunkMapCoordinate> section)
	{
		return section.flow;
	}

	protected override void AddReceivedTruncation(StreamSystem<MassiveChunkMapCoordinate> stream, TruncationEvent<MassiveChunkMapCoordinate> truncationEvent)
	{
		stream.AddReceivedTruncation(truncationEvent);
	}

	protected override void AddCausedTruncation(StreamSystem<MassiveChunkMapCoordinate> stream, TruncationEvent<MassiveChunkMapCoordinate> truncationEvent)
	{
		stream.AddCausedTruncation(truncationEvent);
	}

	protected override bool GetValidationComplete(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.validationComplete;
	}

	protected override void SetValidationComplete(StreamSystem<MassiveChunkMapCoordinate> stream, bool value)
	{
		stream.validationComplete = value;
	}

	protected override object GetValidationStatus(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.Validation.Status;
	}

	protected override void SetValidationStatus(StreamSystem<MassiveChunkMapCoordinate> stream, object status)
	{
		stream.Validation.Status = (StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
	}

	protected override void SetValidationFirstOverriddenAt(StreamSystem<MassiveChunkMapCoordinate> stream, MassiveChunkMapCoordinate coordinate)
	{
		stream.Validation.FirstOverriddenAt = coordinate;
	}

	protected override void SetValidationOverridingChunk(StreamSystem<MassiveChunkMapCoordinate> stream, MassiveChunkMapCoordinate drainCoordinate, double totalFlow)
	{
		stream.Validation.DrainCoordinateOfOverridingChunk = drainCoordinate;
		stream.Validation.TotalFlowOfOverridingChunk = totalFlow;
	}

	protected override Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> GetConflictingStreams(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<MassiveChunkMapCoordinate> stream, Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override bool IsStatusInvalid(object status)
	{
		StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType overrideType = default;
		int num;
		if (status is StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType)
		{
			overrideType = (StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
			num = 1;
		}
		else
		{
			num = 0;
		}
		bool flag = (byte)num != 0;
		bool flag2 = flag;
		if (flag2)
		{
			bool flag3 = (uint)overrideType <= 1u;
			flag2 = flag3;
		}
		return flag2;
	}

	protected override object GetTooShortStatus()
	{
		return StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.TooShort;
	}

	protected override object GetByLargerStreamStatus()
	{
		return StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream;
	}

	protected override object GetByStrongerStreamChainSafeguardStatus()
	{
		return StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.ByStrongerStreamChainSafeguard;
	}

	protected override void ClearDrainChunkStreamReference(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		MassiveChunkMapCoordinate drainCoordinate = stream.DrainCoordinate;
		MassiveWatershedChunk massive = watershedGeneration.chunkStorage.GetMassive((X: drainCoordinate.X, Z: drainCoordinate.Z));
		if (massive?.MassiveMainStreamPathingData != null && massive.MassiveMainStreamPathingData.DrainChunkStream == stream)
		{
			massive.MassiveMainStreamPathingData.DrainChunkStreamOutcome = StreamValidationOutcome<MassiveChunkMapCoordinate>.Capture(stream);
			massive.MassiveMainStreamPathingData.DrainChunkStream = null;
		}
	}

	public static void MarkAsValid(StreamSystem<MassiveChunkMapCoordinate> stream)
	{
		stream.Validation.Status = StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid;
		stream.validationComplete = true;
	}
}
