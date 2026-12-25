using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Large;

public class LargeMainStreamValidationStage : WatershedGenStage<LargeChunkMapCoordinate, LargeWatershedChunk>
{
	private WatershedGeneration watershedGeneration;

	private LargeMainStreamConflictAnalyzer conflictAnalyzer;

	private LargeMainStreamConflictResolver conflictHandler;

	public override TryCompleteStageResult TryCompleteStage(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		conflictAnalyzer = new LargeMainStreamConflictAnalyzer(watershedGeneration, null);
		conflictHandler = new LargeMainStreamConflictResolver(watershedGeneration, null);
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
		{
			LargeWatershedChunk largeWatershedChunk = watershedChunk as LargeWatershedChunk;
			if (largeWatershedChunk.LargeMainStreamPathingData != null)
			{
				ConcurrentHashSet<LargeChunkMapCoordinate> value = largeWatershedChunk.LargeMainStreamPathingData.PotentialFinalMainStreamPath.Value;
				if (value != null && value.Count > 0)
				{
					foreach (LargeChunkMapCoordinate item in value)
					{
						StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = this.watershedGeneration.chunkStorage.GetLargeStreamSystem(item);
						if (largeStreamSystem != null)
						{
							ValidateMainStream(largeStreamSystem);
						}
					}
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	public bool ValidateMainStream(StreamSystem<LargeChunkMapCoordinate> streamSystem)
	{
		if (streamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
		{
			streamSystem.validationComplete = true;
			return true;
		}
		if (streamSystem.MainStreamChunkCoordinatesContainer.Count < WatershedsConfigAccess.LARGE_SCALE_MIN_STREAM_LENGTH)
		{
			conflictHandler.MarkAsTooShort(streamSystem);
			return true;
		}
		Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> conflictingStreams = conflictAnalyzer.FindConflictingStreams(streamSystem, conflictHandler.MarkAsTooShort);
		ValidationResult validationResult = ValidateStreamSystemAgainstConflicts(streamSystem, conflictingStreams);
		if (validationResult == ValidationResult.NeedsRestart)
		{
			streamSystem.StrongerStreamChainDepth = -1;
			return ValidateMainStream(streamSystem);
		}
		return true;
	}

	private ValidationResult ValidateStreamSystemAgainstConflicts(StreamSystem<LargeChunkMapCoordinate> streamSystem, Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> conflictingStreams)
	{
		if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			IReadOnlyList<LargeChunkMapCoordinate> orderedCoordinates = streamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates();
			Dictionary<MassiveChunkMapCoordinate, MassiveChunkMapCoordinate?> dictionary = new Dictionary<MassiveChunkMapCoordinate, MassiveChunkMapCoordinate?>();
			ParentStreamConnection parentConnection = streamSystem.ParentConnection;
			MassiveChunkMapCoordinate? excludedDrain = ((parentConnection != null && parentConnection.ParentScale == ChunkScale.Massive) ? new MassiveChunkMapCoordinate?(new MassiveChunkMapCoordinate(parentConnection.ParentDrainX, parentConnection.ParentDrainZ)) : ((MassiveChunkMapCoordinate?)null));
			for (int i = 0; i < orderedCoordinates.Count; i++)
			{
				LargeChunkMapCoordinate conflictCoordinate = orderedCoordinates[i];
				MassiveChunkMapCoordinate massiveChunkMapCoordinate = conflictCoordinate.ToMassiveChunkCoordinate();
				if (!dictionary.TryGetValue(massiveChunkMapCoordinate, out var value))
				{
					value = (dictionary[massiveChunkMapCoordinate] = MassiveBufferZoneScan.FindBufferingMassiveStream(watershedGeneration.chunkStorage, massiveChunkMapCoordinate, excludedDrain));
				}
				if (value.HasValue)
				{
					return conflictHandler.TruncateOrOverrideByMassiveStream(streamSystem, i, conflictCoordinate, value.Value);
				}
			}
		}
		streamSystem.ConflictingStreams = conflictingStreams;
		return ResolveConflictsAndFinalize(streamSystem, conflictingStreams);
	}

	private ValidationResult ResolveConflictsAndFinalize(StreamSystem<LargeChunkMapCoordinate> streamSystem, Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> conflictingStreams)
	{
		Dictionary<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> strongerStreamSystems = conflictAnalyzer.GetStrongerStreamSystems(streamSystem, conflictingStreams);
		int sTREAM_CONFLICT_CHAIN_DEPTH = WatershedsConfigAccess.STREAM_CONFLICT_CHAIN_DEPTH;
		StreamSystem<LargeChunkMapCoordinate> key;
		LargeChunkMapCoordinate value;
		foreach (KeyValuePair<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> item in strongerStreamSystems)
		{
			item.Deconstruct(out key, out value);
			StreamSystem<LargeChunkMapCoordinate> streamSystem2 = key;
			LargeChunkMapCoordinate value2 = value;
			int num = conflictAnalyzer.CalculateChainDepth(streamSystem2, sTREAM_CONFLICT_CHAIN_DEPTH, conflictHandler.MarkAsTooShort);
			if (num >= sTREAM_CONFLICT_CHAIN_DEPTH)
			{
				conflictHandler.OverrideStream(streamSystem, value2, streamSystem2);
				return ValidationResult.Completed;
			}
		}
		foreach (KeyValuePair<StreamSystem<LargeChunkMapCoordinate>, LargeChunkMapCoordinate> item2 in strongerStreamSystems)
		{
			item2.Deconstruct(out key, out value);
			StreamSystem<LargeChunkMapCoordinate> streamSystem3 = key;
			LargeChunkMapCoordinate conflictCoordinate = value;
			if (!conflictHandler.CheckIfStrongerBecomesIrrelevant(streamSystem3, streamSystem, TryCompleteStage))
			{
				ValidationResult validationResult = conflictHandler.TruncateOrOverrideStream(streamSystem3, streamSystem, conflictCoordinate);
				if (validationResult == ValidationResult.NeedsRestart)
				{
					return ValidationResult.NeedsRestart;
				}
			}
			if (streamSystem.Validation.Status == StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream)
			{
				return ValidationResult.Completed;
			}
		}
		return MarkValidAndApplyInfluence(streamSystem);
	}

	private ValidationResult MarkValidAndApplyInfluence(StreamSystem<LargeChunkMapCoordinate> streamSystem)
	{
		lock (streamSystem.influenceAdditionLock)
		{
			if (streamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
			{
				return ValidationResult.Completed;
			}
			HashSet<LargeChunkMapCoordinate> affectedChunks = MainStreamConflictAnalyzer<LargeChunkMapCoordinate, LargeWatershedChunk, StreamSystem<LargeChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<LargeChunkMapCoordinate>>.GetAffectedChunks(streamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates(), WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS);
			foreach (LargeChunkMapCoordinate item in affectedChunks)
			{
				LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: item.X, Z: item.Z));
				if (large != null)
				{
					watershedGeneration.chunkStorage.AddLargeStreamInfluence((X: item.X, Z: item.Z), streamSystem.DrainCoordinate);
				}
			}
			LargeMainStreamConflictResolver.MarkAsValid(streamSystem);
			return ValidationResult.Completed;
		}
	}
}
