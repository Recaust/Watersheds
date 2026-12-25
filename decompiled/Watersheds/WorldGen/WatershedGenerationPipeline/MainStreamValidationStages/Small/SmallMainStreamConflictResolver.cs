using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

public class SmallMainStreamConflictResolver(WatershedGeneration watershedGeneration, Stopwatch stopwatch) : MainStreamConflictResolver<SmallChunkMapCoordinate, StreamSystem<SmallChunkMapCoordinate>, StreamChunkSection<SmallChunkMapCoordinate>, TruncationEvent<SmallChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate>>(watershedGeneration, stopwatch)
{
	private readonly SmallMainStreamConflictAnalyzer analyzer = new SmallMainStreamConflictAnalyzer(watershedGeneration, stopwatch);

	protected override bool AnalyzerDoStreamsConflict(StreamSystem<SmallChunkMapCoordinate> stream1, StreamSystem<SmallChunkMapCoordinate> stream2)
	{
		return analyzer.DoStreamsConflict(stream1, stream2);
	}

	protected override bool AnalyzerIsStreamStrongerThanConflict(StreamSystem<SmallChunkMapCoordinate> stream, StreamSystem<SmallChunkMapCoordinate> conflictingStream)
	{
		return analyzer.IsStreamStrongerThanConflict(stream, conflictingStream);
	}

	protected override FindOrGenerateChunkResult FindOrGenerateChunk(SmallChunkMapCoordinate coordinate, out WatershedChunk chunk)
	{
		if ((chunk = watershedGeneration.chunkStorage.GetSmall((X: coordinate.X, Z: coordinate.Z))) != null)
		{
			return FindOrGenerateChunkResult.Found;
		}
		return FindOrGenerateChunkResult.OutOfBounds;
	}

	protected override bool AddStreamInfluence((int X, int Z) chunkCoordinate, SmallChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.AddSmallStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override bool RemoveStreamInfluence((int X, int Z) chunkCoordinate, SmallChunkMapCoordinate streamDrainCoordinate)
	{
		return watershedGeneration.chunkStorage.RemoveSmallStreamInfluence(chunkCoordinate, streamDrainCoordinate);
	}

	protected override TruncationEvent<SmallChunkMapCoordinate> CreateTruncationEvent(SmallChunkMapCoordinate preTruncationSource, SmallChunkMapCoordinate postTruncationSource, SmallChunkMapCoordinate conflictCoord, SmallChunkMapCoordinate strongerStreamDrain, SmallChunkMapCoordinate weakerStreamDrain, double otherStreamFlow, double preTruncationFlow, double postTruncationFlow, int preTruncationLength, int postTruncationLength)
	{
		return new TruncationEvent<SmallChunkMapCoordinate>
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

	protected override SmallChunkMapCoordinate GetDrainCoordinate(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.DrainCoordinate;
	}

	protected override SmallChunkMapCoordinate GetTopOfMainStreamCoordinate(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.TopOfMainStreamCoordinate;
	}

	protected override void SetTopOfMainStreamCoordinate(StreamSystem<SmallChunkMapCoordinate> stream, SmallChunkMapCoordinate coordinate)
	{
		stream.TopOfMainStreamCoordinate = coordinate;
	}

	protected override double GetTotalFlow(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.TotalFlow;
	}

	protected override void SetTotalFlow(StreamSystem<SmallChunkMapCoordinate> stream, double flow)
	{
		stream.TotalFlow = flow;
	}

	protected override MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> GetMainStreamContainer(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.MainStreamChunkCoordinatesContainer;
	}

	protected override IReadOnlyList<SmallChunkMapCoordinate> GetOrderedCoordinates(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container)
	{
		return container.GetOrderedCoordinates();
	}

	protected override int GetContainerCount(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container)
	{
		return container.Count;
	}

	protected override void TruncateContainerAt(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container, int index)
	{
		container.TruncateAt(index);
	}

	protected override StreamChunkSection<SmallChunkMapCoordinate> GetContainerAt(MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> container, int index)
	{
		return container.GetAt(index);
	}

	protected override SmallChunkMapCoordinate GetSectionCoordinate(StreamChunkSection<SmallChunkMapCoordinate> section)
	{
		return section.worldChunkCoordinate;
	}

	protected override double GetSectionFlow(StreamChunkSection<SmallChunkMapCoordinate> section)
	{
		return section.flow;
	}

	protected override void AddReceivedTruncation(StreamSystem<SmallChunkMapCoordinate> stream, TruncationEvent<SmallChunkMapCoordinate> truncationEvent)
	{
		stream.AddReceivedTruncation(truncationEvent);
	}

	protected override void AddCausedTruncation(StreamSystem<SmallChunkMapCoordinate> stream, TruncationEvent<SmallChunkMapCoordinate> truncationEvent)
	{
		stream.AddCausedTruncation(truncationEvent);
	}

	protected override bool GetValidationComplete(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.validationComplete;
	}

	protected override void SetValidationComplete(StreamSystem<SmallChunkMapCoordinate> stream, bool value)
	{
		stream.validationComplete = value;
	}

	protected override object GetValidationStatus(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.Validation.Status;
	}

	protected override void SetValidationStatus(StreamSystem<SmallChunkMapCoordinate> stream, object status)
	{
		stream.Validation.Status = (StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
	}

	protected override void SetValidationFirstOverriddenAt(StreamSystem<SmallChunkMapCoordinate> stream, SmallChunkMapCoordinate coordinate)
	{
		stream.Validation.FirstOverriddenAt = coordinate;
	}

	protected override void SetValidationOverridingChunk(StreamSystem<SmallChunkMapCoordinate> stream, SmallChunkMapCoordinate drainCoordinate, double totalFlow)
	{
		stream.Validation.DrainCoordinateOfOverridingChunk = drainCoordinate;
		stream.Validation.TotalFlowOfOverridingChunk = totalFlow;
	}

	protected override Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> GetConflictingStreams(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		return stream.ConflictingStreams;
	}

	protected override void SetConflictingStreams(StreamSystem<SmallChunkMapCoordinate> stream, Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> conflicts)
	{
		stream.ConflictingStreams = conflicts;
	}

	protected override bool IsStatusInvalid(object status)
	{
		StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType overrideType = default;
		int num;
		if (status is StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType)
		{
			overrideType = (StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType)status;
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
			bool flag3 = (((uint)overrideType <= 1u || (uint)(overrideType - 7) <= 1u) ? true : false);
			flag2 = flag3;
		}
		return flag2;
	}

	protected override object GetTooShortStatus()
	{
		return StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.TooShort;
	}

	protected override object GetByLargerStreamStatus()
	{
		return StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream;
	}

	protected override object GetByStrongerStreamChainSafeguardStatus()
	{
		return StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.ByStrongerStreamChainSafeguard;
	}

	protected override void ClearDrainChunkStreamReference(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		SmallChunkMapCoordinate drainCoordinate = stream.DrainCoordinate;
		SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: drainCoordinate.X, Z: drainCoordinate.Z));
		if (small?.MainStreamPathingData != null && small.MainStreamPathingData.DrainChunkStream == stream)
		{
			small.MainStreamPathingData.DrainChunkStreamOutcome = StreamValidationOutcome<SmallChunkMapCoordinate>.Capture(stream);
			small.MainStreamPathingData.DrainChunkStream = null;
		}
	}

	public static void MarkAsValid(StreamSystem<SmallChunkMapCoordinate> stream)
	{
		stream.Validation.Status = StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid;
		stream.validationComplete = true;
	}

	private bool TryTruncateBeforeBufferZone(StreamSystem<SmallChunkMapCoordinate> smallStream, int conflictIndex)
	{
		int num = conflictIndex - 1;
		int num2 = num + 1;
		if (num2 < WatershedsConfigAccess.SMALL_SCALE_MIN_STREAM_LENGTH)
		{
			return false;
		}
		MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate> mainStreamChunkCoordinatesContainer = smallStream.MainStreamChunkCoordinatesContainer;
		mainStreamChunkCoordinatesContainer.TruncateAt(num);
		smallStream.TopOfMainStreamCoordinate = mainStreamChunkCoordinatesContainer.GetAt(num).worldChunkCoordinate;
		double num3 = 0.0;
		for (int i = 0; i <= num; i++)
		{
			num3 += mainStreamChunkCoordinatesContainer.GetAt(i).flow;
		}
		smallStream.TotalFlow = num3;
		smallStream.ConflictingStreams = null;
		RemoveStreamFromChunks(smallStream);
		return true;
	}

	public ValidationResult TruncateOrOverrideByLargeStream(StreamSystem<SmallChunkMapCoordinate> smallStream, int conflictIndex, SmallChunkMapCoordinate conflictCoordinate, LargeChunkMapCoordinate largeStreamDrainCoordinate)
	{
		if (TryTruncateBeforeBufferZone(smallStream, conflictIndex))
		{
			return ValidationResult.NeedsRestart;
		}
		OverrideByLargeStream(smallStream, conflictCoordinate, largeStreamDrainCoordinate);
		return ValidationResult.Completed;
	}

	private void OverrideByLargeStream(StreamSystem<SmallChunkMapCoordinate> smallStream, SmallChunkMapCoordinate conflictCoordinate, LargeChunkMapCoordinate largeStreamDrainCoordinate)
	{
		smallStream.Validation.Status = StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargeScaleStream;
		smallStream.Validation.FirstOverriddenAt = conflictCoordinate;
		smallStream.Validation.DrainCoordinateOfOverridingChunk = new SmallChunkMapCoordinate(largeStreamDrainCoordinate.X * 2, largeStreamDrainCoordinate.Z * 2);
		smallStream.validationComplete = true;
		RemoveStreamFromChunks(smallStream);
		ClearDrainChunkStreamReference(smallStream);
	}

	public ValidationResult TruncateOrOverrideByMassiveStream(StreamSystem<SmallChunkMapCoordinate> smallStream, int conflictIndex, SmallChunkMapCoordinate conflictCoordinate, MassiveChunkMapCoordinate massiveStreamDrainCoordinate)
	{
		if (TryTruncateBeforeBufferZone(smallStream, conflictIndex))
		{
			return ValidationResult.NeedsRestart;
		}
		OverrideByMassiveStream(smallStream, conflictCoordinate, massiveStreamDrainCoordinate);
		return ValidationResult.Completed;
	}

	private void OverrideByMassiveStream(StreamSystem<SmallChunkMapCoordinate> smallStream, SmallChunkMapCoordinate conflictCoordinate, MassiveChunkMapCoordinate massiveStreamDrainCoordinate)
	{
		smallStream.Validation.Status = StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.ByMassiveScaleStream;
		smallStream.Validation.FirstOverriddenAt = conflictCoordinate;
		smallStream.Validation.DrainCoordinateOfOverridingChunk = new SmallChunkMapCoordinate(massiveStreamDrainCoordinate.X * 4, massiveStreamDrainCoordinate.Z * 4);
		smallStream.validationComplete = true;
		RemoveStreamFromChunks(smallStream);
		ClearDrainChunkStreamReference(smallStream);
	}
}
