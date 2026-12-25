using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Large;

public class LargeMainStreamConflictResolver(WatershedGeneration watershedGeneration, Stopwatch stopwatch) : MainStreamConflictResolver<LargeChunkMapCoordinate, StreamSystem<LargeChunkMapCoordinate>, StreamChunkSection<LargeChunkMapCoordinate>, TruncationEvent<LargeChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate>>(watershedGeneration, stopwatch)
{
	private readonly LargeMainStreamConflictAnalyzer analyzer = new LargeMainStreamConflictAnalyzer(watershedGeneration, stopwatch);

	protected override bool AnalyzerDoStreamsConflict(StreamSystem<LargeChunkMapCoordinate> stream1, StreamSystem<LargeChunkMapCoordinate> stream2)
	{
		return analyzer.DoStreamsConflict(stream1, stream2);
	}

	protected override bool AnalyzerIsStreamStrongerThanConflict(StreamSystem<LargeChunkMapCoordinate> stream, StreamSystem<LargeChunkMapCoordinate> conflictingStream)
	{
		return analyzer.IsStreamStrongerThanConflict(stream, conflictingStream);
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(LargeChunkMapCoordinate coordinate, out WatershedChunk chunk)
	{
		if ((chunk = watershedGeneration.chunkStorage.GetLarge((X: coordinate.X, Z: coordinate.Z))) == null)
		{
			return FindOrGenerateChunkResult.OutOfBounds;
		}
		return FindOrGenerateChunkResult.Found;
	}

	protected override bool AddStreamInfluence((int X, int Z) chunkCoordinate, LargeChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.AddLargeStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override bool RemoveStreamInfluence((int X, int Z) chunkCoordinate, LargeChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.RemoveLargeStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override TruncationEvent<LargeChunkMapCoordinate> CreateTruncationEvent(LargeChunkMapCoordinate preTruncationSource, LargeChunkMapCoordinate postTruncationSource, LargeChunkMapCoordinate conflictCoord, LargeChunkMapCoordinate strongerStreamDrain, LargeChunkMapCoordinate weakerStreamDrain, double otherStreamFlow, double preTruncationFlow, double postTruncationFlow, int preTruncationLength, int postTruncationLength)
	{
		return new TruncationEvent<LargeChunkMapCoordinate>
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

	protected override LargeChunkMapCoordinate GetDrainCoordinate(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override LargeChunkMapCoordinate GetTopOfMainStreamCoordinate(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.TopOfMainStreamCoordinate;
	}

	protected override void SetTopOfMainStreamCoordinate(StreamSystem<LargeChunkMapCoordinate> stream, LargeChunkMapCoordinate coordinate)
	{
		stream.TopOfMainStreamCoordinate = coordinate;
	}

	protected override double GetTotalFlow(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.TotalFlow;
	}

	protected override void SetTotalFlow(StreamSystem<LargeChunkMapCoordinate> stream, double flow)
	{
		stream.TotalFlow = flow;
	}

	protected override MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> GetMainStreamContainer(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<LargeChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override void TruncateContainerAt(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container, int index)
	{
		container.TruncateAt(index);
	}

	protected override StreamChunkSection<LargeChunkMapCoordinate> GetContainerAt(MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> container, int index)
	{
		return container.GetAt(index);
	}

	protected override LargeChunkMapCoordinate GetSectionCoordinate(StreamChunkSection<LargeChunkMapCoordinate> section)
	{
		return section.worldChunkCoordinate;
	}

	protected override double GetSectionFlow(StreamChunkSection<LargeChunkMapCoordinate> section)
	{
		return section.flow;
	}

	protected override void AddReceivedTruncation(StreamSystem<LargeChunkMapCoordinate> stream, TruncationEvent<LargeChunkMapCoordinate> truncationEvent)
	{
		stream.AddReceivedTruncation(truncationEvent);
	}

	protected override void AddCausedTruncation(StreamSystem<LargeChunkMapCoordinate> stream, TruncationEvent<LargeChunkMapCoordinate> truncationEvent)
	{
		stream.AddCausedTruncation(truncationEvent);
	}

	protected override bool GetValidationComplete(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.validationComplete;
	}

	protected override void SetValidationComplete(StreamSystem<LargeChunkMapCoordinate> stream, bool value)
	{
		stream.validationComplete = value;
	}

	protected override object GetValidationStatus(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.Validation.Status;
	}

	protected override void SetValidationStatus(StreamSystem<LargeChunkMapCoordinate> stream, object status)
	{
		stream.Validation.Status = (StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
	}

	protected override void SetValidationFirstOverriddenAt(StreamSystem<LargeChunkMapCoordinate> stream, LargeChunkMapCoordinate coordinate)
	{
		stream.Validation.FirstOverriddenAt = coordinate;
	}

	protected override void SetValidationOverridingChunk(StreamSystem<LargeChunkMapCoordinate> stream, LargeChunkMapCoordinate drainCoordinate, double totalFlow)
	{
		stream.Validation.DrainCoordinateOfOverridingChunk = drainCoordinate;
		stream.Validation.TotalFlowOfOverridingChunk = totalFlow;
	}

	protected override Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> GetConflictingStreams(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<LargeChunkMapCoordinate> stream, Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override bool IsStatusInvalid(object status)
	{
		StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType overrideType = default;
		int num;
		if (status is StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType)
		{
			overrideType = (StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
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
			bool flag3 = (((uint)overrideType <= 1u || overrideType == StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.ByMassiveScaleStream) ? true : false);
			flag2 = flag3;
		}
		return flag2;
	}

	protected override object GetTooShortStatus()
	{
		return StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.TooShort;
	}

	protected override object GetByLargerStreamStatus()
	{
		return StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream;
	}

	protected override object GetByStrongerStreamChainSafeguardStatus()
	{
		return StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.ByStrongerStreamChainSafeguard;
	}

	protected override void ClearDrainChunkStreamReference(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		LargeChunkMapCoordinate drainCoordinate = stream.DrainCoordinate;
		LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: drainCoordinate.X, Z: drainCoordinate.Z));
		if (large?.LargeMainStreamPathingData != null && large.LargeMainStreamPathingData.DrainChunkStream == stream)
		{
			large.LargeMainStreamPathingData.DrainChunkStreamOutcome = StreamValidationOutcome<LargeChunkMapCoordinate>.Capture(stream);
			large.LargeMainStreamPathingData.DrainChunkStream = null;
		}
	}

	public static void MarkAsValid(StreamSystem<LargeChunkMapCoordinate> stream)
	{
		stream.Validation.Status = StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid;
		stream.validationComplete = true;
	}

	public ValidationResult TruncateOrOverrideByMassiveStream(StreamSystem<LargeChunkMapCoordinate> largeStream, int conflictIndex, LargeChunkMapCoordinate conflictCoordinate, MassiveChunkMapCoordinate massiveStreamDrainCoordinate)
	{
		if (TryTruncateBeforeBufferZone(largeStream, conflictIndex))
		{
			return ValidationResult.NeedsRestart;
		}
		OverrideByMassiveStream(largeStream, conflictCoordinate, massiveStreamDrainCoordinate);
		return ValidationResult.Completed;
	}

	private bool TryTruncateBeforeBufferZone(StreamSystem<LargeChunkMapCoordinate> largeStream, int conflictIndex)
	{
		int num = conflictIndex - 1;
		int num2 = num + 1;
		if (num2 < WatershedsConfigAccess.LARGE_SCALE_MIN_STREAM_LENGTH)
		{
			return false;
		}
		MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate> mainStreamChunkCoordinatesContainer = largeStream.MainStreamChunkCoordinatesContainer;
		mainStreamChunkCoordinatesContainer.TruncateAt(num);
		largeStream.TopOfMainStreamCoordinate = mainStreamChunkCoordinatesContainer.GetAt(num).worldChunkCoordinate;
		double num3 = 0.0;
		for (int i = 0; i <= num; i++)
		{
			num3 += mainStreamChunkCoordinatesContainer.GetAt(i).flow;
		}
		largeStream.TotalFlow = num3;
		largeStream.ConflictingStreams = null;
		RemoveStreamFromChunks(largeStream);
		return true;
	}

	private void OverrideByMassiveStream(StreamSystem<LargeChunkMapCoordinate> largeStream, LargeChunkMapCoordinate conflictCoordinate, MassiveChunkMapCoordinate massiveStreamDrainCoordinate)
	{
		largeStream.Validation.Status = StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.ByMassiveScaleStream;
		largeStream.Validation.FirstOverriddenAt = conflictCoordinate;
		largeStream.Validation.DrainCoordinateOfOverridingChunk = new LargeChunkMapCoordinate(massiveStreamDrainCoordinate.X * 2, massiveStreamDrainCoordinate.Z * 2);
		largeStream.validationComplete = true;
		RemoveStreamFromChunks(largeStream);
		ClearDrainChunkStreamReference(largeStream);
	}
}
