using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Massive;

public class MassiveMainStreamValidationStage : WatershedGenStage<MassiveChunkMapCoordinate, MassiveWatershedChunk>
{
	private WatershedGeneration watershedGeneration;

	private MassiveMainStreamConflictAnalyzer conflictAnalyzer;

	private MassiveMainStreamConflictResolver conflictHandler;

	[ThreadStatic]
	private static HashSet<StreamSystem<MassiveChunkMapCoordinate>> _validationInProgress;

	public override TryCompleteStageResult TryCompleteStage(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		conflictAnalyzer = new MassiveMainStreamConflictAnalyzer(watershedGeneration, null);
		conflictHandler = new MassiveMainStreamConflictResolver(watershedGeneration, null);
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
		{
			MassiveWatershedChunk massiveWatershedChunk = watershedChunk as MassiveWatershedChunk;
			if (massiveWatershedChunk.MassiveMainStreamPathingData != null)
			{
				ConcurrentHashSet<MassiveChunkMapCoordinate> value = massiveWatershedChunk.MassiveMainStreamPathingData.PotentialFinalMainStreamPath.Value;
				if (value != null && value.Count > 0)
				{
					foreach (MassiveChunkMapCoordinate item in value)
					{
						StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = this.watershedGeneration.chunkStorage.GetMassiveStreamSystem(item);
						if (massiveStreamSystem != null)
						{
							ValidateMainStream(massiveStreamSystem);
						}
					}
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	public bool ValidateMainStream(StreamSystem<MassiveChunkMapCoordinate> streamSystem)
	{
		if (_validationInProgress == null)
		{
			_validationInProgress = new HashSet<StreamSystem<MassiveChunkMapCoordinate>>();
		}
		if (!_validationInProgress.Add(streamSystem))
		{
			return true;
		}
		int num = 0;
		try
		{
			while (true)
			{
				if (streamSystem.Validation.Status != StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
				{
					streamSystem.validationComplete = true;
					return true;
				}
				if (streamSystem.MainStreamChunkCoordinatesContainer.Count < WatershedsConfigAccess.MASSIVE_SCALE_MIN_STREAM_LENGTH)
				{
					conflictHandler.MarkAsTooShort(streamSystem);
					return true;
				}
				Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> conflictingStreams = conflictAnalyzer.FindConflictingStreams(streamSystem, conflictHandler.MarkAsTooShort);
				ValidationResult validationResult = ValidateStreamSystemAgainstConflicts(streamSystem, conflictingStreams);
				if (validationResult != ValidationResult.NeedsRestart)
				{
					break;
				}
				num++;
				if (num != 8)
				{
					_ = num % 32;
				}
				streamSystem.StrongerStreamChainDepth = -1;
			}
			return true;
		}
		finally
		{
			_validationInProgress.Remove(streamSystem);
		}
	}

	private ValidationResult ValidateStreamSystemAgainstConflicts(StreamSystem<MassiveChunkMapCoordinate> streamSystem, Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> conflictingStreams)
	{
		streamSystem.ConflictingStreams = conflictingStreams;
		Dictionary<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> strongerStreamSystems = conflictAnalyzer.GetStrongerStreamSystems(streamSystem, conflictingStreams);
		int sTREAM_CONFLICT_CHAIN_DEPTH = WatershedsConfigAccess.STREAM_CONFLICT_CHAIN_DEPTH;
		StreamSystem<MassiveChunkMapCoordinate> key;
		MassiveChunkMapCoordinate value;
		foreach (KeyValuePair<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> item in strongerStreamSystems)
		{
			item.Deconstruct(out key, out value);
			StreamSystem<MassiveChunkMapCoordinate> streamSystem2 = key;
			MassiveChunkMapCoordinate value2 = value;
			int num = conflictAnalyzer.CalculateChainDepth(streamSystem2, sTREAM_CONFLICT_CHAIN_DEPTH, conflictHandler.MarkAsTooShort);
			if (num >= sTREAM_CONFLICT_CHAIN_DEPTH)
			{
				conflictHandler.OverrideStream(streamSystem, value2, streamSystem2);
				return ValidationResult.Completed;
			}
		}
		foreach (KeyValuePair<StreamSystem<MassiveChunkMapCoordinate>, MassiveChunkMapCoordinate> item2 in strongerStreamSystems)
		{
			item2.Deconstruct(out key, out value);
			StreamSystem<MassiveChunkMapCoordinate> streamSystem3 = key;
			MassiveChunkMapCoordinate conflictCoordinate = value;
			if (!conflictHandler.CheckIfStrongerBecomesIrrelevant(streamSystem3, streamSystem, TryCompleteStage))
			{
				ValidationResult validationResult = conflictHandler.TruncateOrOverrideStream(streamSystem3, streamSystem, conflictCoordinate);
				if (validationResult == ValidationResult.NeedsRestart)
				{
					return ValidationResult.NeedsRestart;
				}
			}
			if (streamSystem.Validation.Status == StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream)
			{
				return ValidationResult.Completed;
			}
		}
		return MarkValidAndApplyInfluence(streamSystem);
	}

	private ValidationResult MarkValidAndApplyInfluence(StreamSystem<MassiveChunkMapCoordinate> streamSystem)
	{
		lock (streamSystem.influenceAdditionLock)
		{
			if (streamSystem.Validation.Status != StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
			{
				return ValidationResult.Completed;
			}
			HashSet<MassiveChunkMapCoordinate> affectedChunks = MainStreamConflictAnalyzer<MassiveChunkMapCoordinate, MassiveWatershedChunk, StreamSystem<MassiveChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<MassiveChunkMapCoordinate>>.GetAffectedChunks(streamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates(), WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS);
			foreach (MassiveChunkMapCoordinate item in affectedChunks)
			{
				MassiveWatershedChunk massive = watershedGeneration.chunkStorage.GetMassive((X: item.X, Z: item.Z));
				if (massive != null)
				{
					watershedGeneration.chunkStorage.AddMassiveStreamInfluence((X: item.X, Z: item.Z), streamSystem.DrainCoordinate);
				}
			}
			MassiveMainStreamConflictResolver.MarkAsValid(streamSystem);
			return ValidationResult.Completed;
		}
	}
}
