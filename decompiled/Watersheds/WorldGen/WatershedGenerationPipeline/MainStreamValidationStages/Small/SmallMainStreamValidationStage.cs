using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages.Small;

public class SmallMainStreamValidationStage : WatershedGenStage<SmallChunkMapCoordinate, SmallWatershedChunk>
{
	private WatershedGeneration watershedGeneration;

	private SmallMainStreamConflictAnalyzer conflictAnalyzer;

	private SmallMainStreamConflictResolver conflictHandler;

	public override TryCompleteStageResult TryCompleteStage(SmallChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration)
	{
		this.watershedGeneration = watershedGeneration;
		conflictAnalyzer = new SmallMainStreamConflictAnalyzer(watershedGeneration, null);
		conflictHandler = new SmallMainStreamConflictResolver(watershedGeneration, null);
		WatershedChunk watershedChunk;
		switch (LoadChunk(chunkCoordinate, watershedGeneration, out watershedChunk))
		{
		case FindOrGenerateChunkResult.Failure:
			throw new Exception("Failed to retrieve chunk");
		case FindOrGenerateChunkResult.OutOfBounds:
			return TryCompleteStageResult.OutOfBounds;
		default:
		{
			SmallWatershedChunk smallWatershedChunk = watershedChunk as SmallWatershedChunk;
			if (smallWatershedChunk.MainStreamPathingData != null)
			{
				ConcurrentHashSet<SmallChunkMapCoordinate> value = smallWatershedChunk.MainStreamPathingData.PotentialFinalMainStreamPath.Value;
				if (value != null && value.Count > 0)
				{
					foreach (SmallChunkMapCoordinate item in value)
					{
						StreamSystem<SmallChunkMapCoordinate> drainChunksStream = this.watershedGeneration.chunkStorage.GetDrainChunksStream(item);
						if (drainChunksStream != null)
						{
							ValidateMainStream(drainChunksStream);
						}
					}
				}
			}
			return TryCompleteStageResult.Completed;
		}
		}
	}

	public bool ValidateMainStream(StreamSystem<SmallChunkMapCoordinate> streamSystem)
	{
		if (streamSystem.Validation.Status != StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
		{
			streamSystem.validationComplete = true;
			return true;
		}
		if (streamSystem.MainStreamChunkCoordinatesContainer.Count < WatershedsConfigAccess.SMALL_SCALE_MIN_STREAM_LENGTH)
		{
			conflictHandler.MarkAsTooShort(streamSystem);
			return true;
		}
		Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> conflictingStreams = conflictAnalyzer.FindConflictingStreams(streamSystem, conflictHandler.MarkAsTooShort);
		ValidationResult validationResult = ValidateStreamSystemAgainstConflicts(streamSystem, conflictingStreams);
		if (validationResult == ValidationResult.NeedsRestart)
		{
			streamSystem.StrongerStreamChainDepth = -1;
			return ValidateMainStream(streamSystem);
		}
		return true;
	}

	private ValidationResult ValidateStreamSystemAgainstConflicts(StreamSystem<SmallChunkMapCoordinate> streamSystem, Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> conflictingStreams)
	{
		IReadOnlyList<SmallChunkMapCoordinate> orderedCoordinates = streamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates();
		bool mASSIVE_STREAMS_ENABLED = WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED;
		Dictionary<MassiveChunkMapCoordinate, MassiveChunkMapCoordinate?> dictionary = new Dictionary<MassiveChunkMapCoordinate, MassiveChunkMapCoordinate?>();
		Dictionary<LargeChunkMapCoordinate, LargeChunkMapCoordinate?> dictionary2 = new Dictionary<LargeChunkMapCoordinate, LargeChunkMapCoordinate?>();
		(MassiveChunkMapCoordinate? excludedMassiveDrain, LargeChunkMapCoordinate? excludedLargeDrain) tuple = ResolveExcludedAncestorDrains(streamSystem, mASSIVE_STREAMS_ENABLED);
		MassiveChunkMapCoordinate? item = tuple.excludedMassiveDrain;
		LargeChunkMapCoordinate? item2 = tuple.excludedLargeDrain;
		for (int i = 0; i < orderedCoordinates.Count; i++)
		{
			SmallChunkMapCoordinate conflictCoordinate = orderedCoordinates[i];
			LargeChunkMapCoordinate largeChunkMapCoordinate = conflictCoordinate.ToLargeChunkCoordinate();
			if (mASSIVE_STREAMS_ENABLED)
			{
				MassiveChunkMapCoordinate massiveChunkMapCoordinate = largeChunkMapCoordinate.ToMassiveChunkCoordinate();
				if (!dictionary.TryGetValue(massiveChunkMapCoordinate, out var value))
				{
					value = (dictionary[massiveChunkMapCoordinate] = MassiveBufferZoneScan.FindBufferingMassiveStream(watershedGeneration.chunkStorage, massiveChunkMapCoordinate, item));
				}
				if (value.HasValue)
				{
					return conflictHandler.TruncateOrOverrideByMassiveStream(streamSystem, i, conflictCoordinate, value.Value);
				}
			}
			if (!dictionary2.TryGetValue(largeChunkMapCoordinate, out var value2))
			{
				value2 = (dictionary2[largeChunkMapCoordinate] = FindBufferingLargeStream(largeChunkMapCoordinate, item2));
			}
			if (value2.HasValue)
			{
				return conflictHandler.TruncateOrOverrideByLargeStream(streamSystem, i, conflictCoordinate, value2.Value);
			}
		}
		streamSystem.ConflictingStreams = conflictingStreams;
		return ResolveConflictsAndFinalize(streamSystem, conflictingStreams);
	}

	private (MassiveChunkMapCoordinate? excludedMassiveDrain, LargeChunkMapCoordinate? excludedLargeDrain) ResolveExcludedAncestorDrains(StreamSystem<SmallChunkMapCoordinate> streamSystem, bool massiveEnabled)
	{
		ParentStreamConnection parentConnection = streamSystem.ParentConnection;
		MassiveChunkMapCoordinate? item = ((parentConnection != null && parentConnection.ParentScale == ChunkScale.Massive) ? new MassiveChunkMapCoordinate?(new MassiveChunkMapCoordinate(parentConnection.ParentDrainX, parentConnection.ParentDrainZ)) : ((MassiveChunkMapCoordinate?)null));
		LargeChunkMapCoordinate? item2 = ((parentConnection != null && parentConnection.ParentScale == ChunkScale.Large) ? new LargeChunkMapCoordinate?(new LargeChunkMapCoordinate(parentConnection.ParentDrainX, parentConnection.ParentDrainZ)) : ((LargeChunkMapCoordinate?)null));
		if (massiveEnabled && !item.HasValue && parentConnection != null && parentConnection.ParentScale == ChunkScale.Large)
		{
			LargeChunkMapCoordinate drainChunkCoordinate = new LargeChunkMapCoordinate(parentConnection.ParentDrainX, parentConnection.ParentDrainZ);
			ParentStreamConnection parentStreamConnection = watershedGeneration.chunkStorage.GetLargeStreamSystem(drainChunkCoordinate)?.ParentConnection;
			if (parentStreamConnection != null && parentStreamConnection.ParentScale == ChunkScale.Massive)
			{
				item = new MassiveChunkMapCoordinate(parentStreamConnection.ParentDrainX, parentStreamConnection.ParentDrainZ);
			}
		}
		return (excludedMassiveDrain: item, excludedLargeDrain: item2);
	}

	private LargeChunkMapCoordinate? FindBufferingLargeStream(LargeChunkMapCoordinate parentLarge, LargeChunkMapCoordinate? excludedDrain = null)
	{
		int sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS = WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS;
		HashSet<LargeChunkMapCoordinate> hashSet = new HashSet<LargeChunkMapCoordinate>();
		for (int i = -1; i < InfluenceGeometry.DiamondOffsets.Length; i++)
		{
			int item;
			int item2;
			if (i >= 0)
			{
				int num = parentLarge.X + InfluenceGeometry.DiamondOffsets[i].Dx;
				int num2 = parentLarge.Z + InfluenceGeometry.DiamondOffsets[i].Dz;
				item = num2;
				item2 = num;
			}
			else
			{
				int x = parentLarge.X;
				int num2 = parentLarge.Z;
				item = num2;
				item2 = x;
			}
			ConcurrentHashSet<LargeChunkMapCoordinate> concurrentHashSet = watershedGeneration.chunkStorage.GetLarge((X: item2, Z: item))?.LargeMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
			if (concurrentHashSet == null)
			{
				continue;
			}
			foreach (LargeChunkMapCoordinate item3 in concurrentHashSet)
			{
				if (!hashSet.Add(item3) || (excludedDrain.HasValue && item3.X == excludedDrain.Value.X && item3.Z == excludedDrain.Value.Z))
				{
					continue;
				}
				StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = watershedGeneration.chunkStorage.GetLargeStreamSystem(item3);
				if (largeStreamSystem == null || largeStreamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					continue;
				}
				foreach (LargeChunkMapCoordinate orderedCoordinate in largeStreamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
				{
					int num3 = Math.Abs(orderedCoordinate.X - parentLarge.X) + Math.Abs(orderedCoordinate.Z - parentLarge.Z);
					if (num3 <= sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS)
					{
						return item3;
					}
				}
			}
		}
		return null;
	}

	private ValidationResult ResolveConflictsAndFinalize(StreamSystem<SmallChunkMapCoordinate> streamSystem, Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> conflictingStreams)
	{
		Dictionary<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> strongerStreamSystems = conflictAnalyzer.GetStrongerStreamSystems(streamSystem, conflictingStreams);
		int sTREAM_CONFLICT_CHAIN_DEPTH = WatershedsConfigAccess.STREAM_CONFLICT_CHAIN_DEPTH;
		StreamSystem<SmallChunkMapCoordinate> key;
		SmallChunkMapCoordinate value;
		foreach (KeyValuePair<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> item in strongerStreamSystems)
		{
			item.Deconstruct(out key, out value);
			StreamSystem<SmallChunkMapCoordinate> streamSystem2 = key;
			SmallChunkMapCoordinate value2 = value;
			int num = conflictAnalyzer.CalculateChainDepth(streamSystem2, sTREAM_CONFLICT_CHAIN_DEPTH, conflictHandler.MarkAsTooShort);
			if (num >= sTREAM_CONFLICT_CHAIN_DEPTH)
			{
				conflictHandler.OverrideStream(streamSystem, value2, streamSystem2);
				return ValidationResult.Completed;
			}
		}
		foreach (KeyValuePair<StreamSystem<SmallChunkMapCoordinate>, SmallChunkMapCoordinate> item2 in strongerStreamSystems)
		{
			item2.Deconstruct(out key, out value);
			StreamSystem<SmallChunkMapCoordinate> streamSystem3 = key;
			SmallChunkMapCoordinate conflictCoordinate = value;
			if (!conflictHandler.CheckIfStrongerBecomesIrrelevant(streamSystem3, streamSystem, TryCompleteStage))
			{
				ValidationResult validationResult = conflictHandler.TruncateOrOverrideStream(streamSystem3, streamSystem, conflictCoordinate);
				if (validationResult == ValidationResult.NeedsRestart)
				{
					return ValidationResult.NeedsRestart;
				}
			}
			if (streamSystem.Validation.Status == StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.ByLargerStream)
			{
				return ValidationResult.Completed;
			}
		}
		return MarkValidAndApplyInfluence(streamSystem);
	}

	private ValidationResult MarkValidAndApplyInfluence(StreamSystem<SmallChunkMapCoordinate> streamSystem)
	{
		lock (streamSystem.influenceAdditionLock)
		{
			if (streamSystem.Validation.Status != StreamSystem<SmallChunkMapCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined)
			{
				return ValidationResult.Completed;
			}
			HashSet<SmallChunkMapCoordinate> affectedChunks = MainStreamConflictAnalyzer<SmallChunkMapCoordinate, SmallWatershedChunk, StreamSystem<SmallChunkMapCoordinate>, MainStreamChunkCoordinatesContainer<SmallChunkMapCoordinate>>.GetAffectedChunks(streamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates(), WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS);
			int num = 0;
			List<(SmallChunkMapCoordinate, FindOrGenerateChunkResult)> list = new List<(SmallChunkMapCoordinate, FindOrGenerateChunkResult)>();
			foreach (SmallChunkMapCoordinate item in affectedChunks)
			{
				SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: item.X, Z: item.Z));
				if (small == null)
				{
					list.Add((item, FindOrGenerateChunkResult.OutOfBounds));
				}
				else if (watershedGeneration.chunkStorage.AddSmallStreamInfluence((X: item.X, Z: item.Z), streamSystem.DrainCoordinate))
				{
					num++;
				}
			}
			if (list.Count > 0)
			{
				string value = string.Join(", ", list.ConvertAll(((SmallChunkMapCoordinate chunk, FindOrGenerateChunkResult result) f) => $"[X:{f.chunk.X}, Z:{f.chunk.Z} => {f.result}]"));
				throw new InvalidOperationException($"Failed to generate all affected chunks for valid stream at drain X:{streamSystem.DrainCoordinate.X}, Z:{streamSystem.DrainCoordinate.Z}. Stream details: Flow={streamSystem.TotalFlow:F2}, Length={streamSystem.MainStreamChunkCoordinatesContainer.Count} chunks. Influence additions: {num} successful, {list.Count} failed. Failed chunks: {value}");
			}
			SmallMainStreamConflictResolver.MarkAsValid(streamSystem);
			return ValidationResult.Completed;
		}
	}
}
