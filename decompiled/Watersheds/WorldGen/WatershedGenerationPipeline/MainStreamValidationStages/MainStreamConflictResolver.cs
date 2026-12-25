using System;
using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages;

public abstract class MainStreamConflictResolver<TCoordinate, TStreamSystem, TStreamSection, TTruncationEvent, TMainStreamContainer>(WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate
{
	protected readonly WatershedGeneration watershedGeneration = watershedGeneration;

	protected readonly Stopwatch stopwatch = stopwatch;

	protected abstract bool AnalyzerDoStreamsConflict(TStreamSystem stream1, TStreamSystem stream2);

	protected abstract bool AnalyzerIsStreamStrongerThanConflict(TStreamSystem stream, TStreamSystem conflictingStream);

	protected abstract FindOrGenerateChunkResult FindOrGenerateChunk(TCoordinate coordinate, out WatershedChunk chunk);

	protected abstract bool AddStreamInfluence((int X, int Z) chunkCoordinate, TCoordinate streamDrainCoordinate);

	protected abstract bool RemoveStreamInfluence((int X, int Z) chunkCoordinate, TCoordinate streamDrainCoordinate);

	protected abstract TTruncationEvent CreateTruncationEvent(TCoordinate preTruncationSource, TCoordinate postTruncationSource, TCoordinate conflictCoord, TCoordinate strongerStreamDrain, TCoordinate weakerStreamDrain, double otherStreamFlow, double preTruncationFlow, double postTruncationFlow, int preTruncationLength, int postTruncationLength);

	protected abstract TCoordinate GetDrainCoordinate(TStreamSystem stream);

	protected abstract TCoordinate GetTopOfMainStreamCoordinate(TStreamSystem stream);

	protected abstract void SetTopOfMainStreamCoordinate(TStreamSystem stream, TCoordinate coordinate);

	protected abstract double GetTotalFlow(TStreamSystem stream);

	protected abstract void SetTotalFlow(TStreamSystem stream, double flow);

	protected abstract TMainStreamContainer GetMainStreamContainer(TStreamSystem stream);

	protected abstract IReadOnlyList<TCoordinate> GetOrderedCoordinates(TMainStreamContainer container);

	protected abstract int GetContainerCount(TMainStreamContainer container);

	protected abstract void TruncateContainerAt(TMainStreamContainer container, int index);

	protected abstract TStreamSection GetContainerAt(TMainStreamContainer container, int index);

	protected abstract TCoordinate GetSectionCoordinate(TStreamSection section);

	protected abstract double GetSectionFlow(TStreamSection section);

	protected abstract void AddReceivedTruncation(TStreamSystem stream, TTruncationEvent truncationEvent);

	protected abstract void AddCausedTruncation(TStreamSystem stream, TTruncationEvent truncationEvent);

	protected abstract bool GetValidationComplete(TStreamSystem stream);

	protected abstract void SetValidationComplete(TStreamSystem stream, bool value);

	protected abstract object GetValidationStatus(TStreamSystem stream);

	protected abstract void SetValidationStatus(TStreamSystem stream, object status);

	protected abstract void SetValidationFirstOverriddenAt(TStreamSystem stream, TCoordinate coordinate);

	protected abstract void SetValidationOverridingChunk(TStreamSystem stream, TCoordinate drainCoordinate, double totalFlow);

	protected abstract Dictionary<TStreamSystem, TCoordinate> GetConflictingStreams(TStreamSystem stream);

	protected abstract void SetConflictingStreams(TStreamSystem stream, Dictionary<TStreamSystem, TCoordinate> conflicts);

	public bool CheckIfStrongerBecomesIrrelevant(TStreamSystem conflictingStream, TStreamSystem streamToValidate, Func<TCoordinate, WatershedGeneration, TryCompleteStageResult> tryCompleteStage)
	{
		switch (tryCompleteStage(GetDrainCoordinate(conflictingStream), watershedGeneration))
		{
		case TryCompleteStageResult.Failed:
			throw new Exception("Conflicting stream was called for validation but was not validated.");
		case TryCompleteStageResult.OutOfBounds:
			return false;
		default:
			if (IsStatusInvalid(GetValidationStatus(conflictingStream)))
			{
				return true;
			}
			if (!AnalyzerDoStreamsConflict(streamToValidate, conflictingStream))
			{
				return true;
			}
			return AnalyzerIsStreamStrongerThanConflict(streamToValidate, conflictingStream);
		}
	}

	public ValidationResult TruncateOrOverrideStream(TStreamSystem strongerConflictingStream, TStreamSystem weakerStreamToValidate, TCoordinate conflictCoordinate)
	{
		int num = FindTruncationIndex(weakerStreamToValidate, strongerConflictingStream);
		int num2 = WatershedsConfigAccess.MinStreamLengthForScale(conflictCoordinate.Scale);
		if (num >= num2)
		{
			RecalculateStreamAfterTruncation(weakerStreamToValidate, num, strongerConflictingStream, conflictCoordinate);
			SetConflictingStreams(weakerStreamToValidate, null);
			return ValidationResult.NeedsRestart;
		}
		OverrideStream(weakerStreamToValidate, conflictCoordinate, strongerConflictingStream);
		return ValidationResult.Completed;
	}

	private int FindTruncationIndex(TStreamSystem weakerStream, TStreamSystem strongerStream)
	{
		HashSet<TCoordinate> affectedChunks = MainStreamConflictAnalyzer<TCoordinate, WatershedChunk, TStreamSystem, TMainStreamContainer>.GetAffectedChunks(GetOrderedCoordinates(GetMainStreamContainer(strongerStream)), WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS);
		IReadOnlyList<TCoordinate> orderedCoordinates = GetOrderedCoordinates(GetMainStreamContainer(weakerStream));
		int num = WatershedsConfigAccess.MinStreamLengthForScale(GetDrainCoordinate(strongerStream).Scale);
		for (int i = 0; i < orderedCoordinates.Count; i++)
		{
			if (affectedChunks.Contains(orderedCoordinates[i]))
			{
				int num2 = i - 1;
				int num3 = num2 + 1;
				if (num3 >= num)
				{
					return num2;
				}
				return -1;
			}
		}
		throw new InvalidOperationException($"No intersection found between weaker stream (drain: {GetDrainCoordinate(weakerStream)}) and stronger stream's buffer zone (drain: {GetDrainCoordinate(strongerStream)}). This indicates FindTruncationIndex was called when streams don't actually conflict.");
	}

	private void RecalculateStreamAfterTruncation(TStreamSystem weakerStreamToRecalculate, int truncateAtIndex, TStreamSystem causingStream, TCoordinate conflictCoord)
	{
		TCoordinate drainCoordinate = GetDrainCoordinate(causingStream);
		double totalFlow = GetTotalFlow(causingStream);
		TMainStreamContainer mainStreamContainer = GetMainStreamContainer(weakerStreamToRecalculate);
		int containerCount = GetContainerCount(mainStreamContainer);
		double totalFlow2 = GetTotalFlow(weakerStreamToRecalculate);
		TCoordinate topOfMainStreamCoordinate = GetTopOfMainStreamCoordinate(weakerStreamToRecalculate);
		TruncateContainerAt(mainStreamContainer, truncateAtIndex);
		TStreamSection containerAt = GetContainerAt(mainStreamContainer, truncateAtIndex);
		TCoordinate sectionCoordinate = GetSectionCoordinate(containerAt);
		SetTopOfMainStreamCoordinate(weakerStreamToRecalculate, sectionCoordinate);
		double num = SumSectionFlows(mainStreamContainer, truncateAtIndex);
		SetTotalFlow(weakerStreamToRecalculate, num);
		int postTruncationLength = truncateAtIndex + 1;
		TTruncationEvent truncationEvent = CreateTruncationEvent(topOfMainStreamCoordinate, sectionCoordinate, conflictCoord, drainCoordinate, GetDrainCoordinate(weakerStreamToRecalculate), totalFlow, totalFlow2, num, containerCount, postTruncationLength);
		AddReceivedTruncation(weakerStreamToRecalculate, truncationEvent);
		AddCausedTruncation(causingStream, truncationEvent);
		RemoveStreamFromChunks(weakerStreamToRecalculate);
	}

	private double SumSectionFlows(TMainStreamContainer container, int lastIndex)
	{
		double num = 0.0;
		for (int i = 0; i <= lastIndex; i++)
		{
			num += GetSectionFlow(GetContainerAt(container, i));
		}
		return num;
	}

	public void MarkAsTooShort(TStreamSystem stream)
	{
		SetValidationStatus(stream, GetTooShortStatus());
		SetValidationComplete(stream, value: true);
		RemoveStreamFromChunks(stream);
		ClearDrainChunkStreamReference(stream);
	}

	public void OverrideStream(TStreamSystem streamToOverride, TCoordinate? conflictCoordinate = null, TStreamSystem strongerStream = default(TStreamSystem))
	{
		if (conflictCoordinate.HasValue)
		{
			SetValidationFirstOverriddenAt(streamToOverride, conflictCoordinate.Value);
		}
		if (!EqualityComparer<TStreamSystem>.Default.Equals(strongerStream, default))
		{
			SetValidationStatus(streamToOverride, GetByLargerStreamStatus());
			SetValidationOverridingChunk(streamToOverride, GetDrainCoordinate(strongerStream), GetTotalFlow(strongerStream));
		}
		else
		{
			SetValidationStatus(streamToOverride, GetByStrongerStreamChainSafeguardStatus());
		}
		SetValidationComplete(streamToOverride, value: true);
		RemoveStreamFromChunks(streamToOverride);
		ClearDrainChunkStreamReference(streamToOverride);
	}

	public void RemoveStreamFromChunks(TStreamSystem streamToRemove)
	{
		HashSet<TCoordinate> affectedChunks = MainStreamConflictAnalyzer<TCoordinate, WatershedChunk, TStreamSystem, TMainStreamContainer>.GetAffectedChunks(GetOrderedCoordinates(GetMainStreamContainer(streamToRemove)), WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS);
		foreach (TCoordinate item in affectedChunks)
		{
			RemoveStreamInfluence((X: item.X, Z: item.Z), GetDrainCoordinate(streamToRemove));
		}
	}

	protected abstract bool IsStatusInvalid(object status);

	protected abstract object GetTooShortStatus();

	protected abstract object GetByLargerStreamStatus();

	protected abstract object GetByStrongerStreamChainSafeguardStatus();

	protected abstract void ClearDrainChunkStreamReference(TStreamSystem stream);
}
