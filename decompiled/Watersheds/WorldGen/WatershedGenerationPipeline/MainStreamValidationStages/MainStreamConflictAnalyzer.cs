using System;
using System.Collections.Generic;
using System.Diagnostics;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages;

public abstract class MainStreamConflictAnalyzer<TCoordinate, TChunk, TStreamSystem, TMainStreamContainer>(WatershedGeneration watershedGeneration, Stopwatch stopwatch) where TCoordinate : struct, IChunkCoordinate where TChunk : WatershedChunk
{
	protected readonly WatershedGeneration watershedGeneration = watershedGeneration;

	protected readonly Stopwatch stopwatch = stopwatch;

	protected abstract FindOrGenerateChunkResult FindOrGenerateChunk(TCoordinate coordinate, out TChunk chunk);

	protected abstract TStreamSystem GetStreamSystem(TCoordinate drainCoordinate);

	protected abstract ConcurrentHashSet<TCoordinate> GetPotentialMainStreamPath(TChunk chunk);

	protected abstract TMainStreamContainer GetMainStreamContainer(TStreamSystem stream);

	protected abstract IReadOnlyList<TCoordinate> GetOrderedCoordinates(TMainStreamContainer container);

	protected abstract int GetContainerCount(TMainStreamContainer container);

	protected abstract Dictionary<TStreamSystem, TCoordinate> GetConflictingStreams(TStreamSystem stream);

	protected abstract void SetConflictingStreams(TStreamSystem stream, Dictionary<TStreamSystem, TCoordinate> conflicts);

	protected abstract TCoordinate GetDrainCoordinate(TStreamSystem stream);

	protected abstract double GetTotalFlow(TStreamSystem stream);

	protected abstract int GetStrongerStreamChainDepth(TStreamSystem stream);

	protected abstract void SetStrongerStreamChainDepth(TStreamSystem stream, int depth);

	public Dictionary<TStreamSystem, TCoordinate> FindConflictingStreams(TStreamSystem stream, Action<TStreamSystem> markAsTooShort)
	{
		Dictionary<TStreamSystem, TCoordinate> conflictingStreams = GetConflictingStreams(stream);
		if (conflictingStreams != null)
		{
			return conflictingStreams;
		}
		HashSet<TCoordinate> affectedChunks = GetAffectedChunks(GetOrderedCoordinates(GetMainStreamContainer(stream)), WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS);
		Dictionary<TStreamSystem, TCoordinate> dictionary = new Dictionary<TStreamSystem, TCoordinate>();
		foreach (TCoordinate item in affectedChunks)
		{
			FindOrGenerateChunkResult findOrGenerateChunkResult = FindOrGenerateChunk(item, out var chunk);
			if ((uint)findOrGenerateChunkResult > 1u)
			{
				continue;
			}
			ConcurrentHashSet<TCoordinate> potentialMainStreamPath = GetPotentialMainStreamPath(chunk);
			if (potentialMainStreamPath == null)
			{
				continue;
			}
			foreach (TCoordinate item2 in potentialMainStreamPath)
			{
				TStreamSystem streamSystem = GetStreamSystem(item2);
				if (streamSystem != null && !dictionary.ContainsKey(streamSystem) && !EqualityComparer<TStreamSystem>.Default.Equals(stream, streamSystem))
				{
					int num = WatershedsConfigAccess.MinStreamLengthForScale(item2.Scale);
					if (GetContainerCount(GetMainStreamContainer(streamSystem)) < num)
					{
						markAsTooShort(streamSystem);
					}
					else
					{
						dictionary.Add(streamSystem, item);
					}
				}
			}
		}
		SetConflictingStreams(stream, dictionary);
		return dictionary;
	}

	public bool DoStreamsConflict(TStreamSystem stream1, TStreamSystem stream2)
	{
		HashSet<TCoordinate> affectedChunks = GetAffectedChunks(GetOrderedCoordinates(GetMainStreamContainer(stream1)), WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS);
		foreach (TCoordinate orderedCoordinate in GetOrderedCoordinates(GetMainStreamContainer(stream2)))
		{
			if (affectedChunks.Contains(orderedCoordinate))
			{
				return true;
			}
		}
		return false;
	}

	public bool IsStreamStrongerThanConflict(TStreamSystem stream, TStreamSystem conflictingStream)
	{
		double totalFlow = GetTotalFlow(stream);
		double totalFlow2 = GetTotalFlow(conflictingStream);
		if (!(totalFlow > totalFlow2))
		{
			if (totalFlow == totalFlow2)
			{
				return TiebreakStreamStrength(stream, conflictingStream);
			}
			return false;
		}
		return true;
	}

	public Dictionary<TStreamSystem, TCoordinate> GetStrongerStreamSystems(TStreamSystem streamSystem, Dictionary<TStreamSystem, TCoordinate> conflictingStreams)
	{
		Dictionary<TStreamSystem, TCoordinate> dictionary = new Dictionary<TStreamSystem, TCoordinate>();
		foreach (var (val3, value) in conflictingStreams)
		{
			if (!IsStreamStrongerThanConflict(streamSystem, val3))
			{
				dictionary.TryAdd(val3, value);
			}
		}
		return dictionary;
	}

	public int CalculateChainDepth(TStreamSystem stream, int maxDepth, Action<TStreamSystem> markAsTooShort)
	{
		return CalculateChainDepth(stream, maxDepth, maxDepth, markAsTooShort, new HashSet<TStreamSystem>());
	}

	private int CalculateChainDepth(TStreamSystem stream, int maxDepth, int remainingDepth, Action<TStreamSystem> markAsTooShort, HashSet<TStreamSystem> streamsInProgress)
	{
		int strongerStreamChainDepth = GetStrongerStreamChainDepth(stream);
		if (strongerStreamChainDepth >= 0)
		{
			return Math.Min(strongerStreamChainDepth, remainingDepth);
		}
		if (remainingDepth <= 1)
		{
			return remainingDepth;
		}
		if (!streamsInProgress.Add(stream))
		{
			return remainingDepth;
		}
		try
		{
			int num = 1;
			Dictionary<TStreamSystem, TCoordinate> dictionary = FindConflictingStreams(stream, markAsTooShort);
			foreach (var (val3, _) in dictionary)
			{
				if (!EqualityComparer<TStreamSystem>.Default.Equals(val3, stream) && IsStreamStrongerThanConflict(stream, val3))
				{
					if (num >= remainingDepth)
					{
						break;
					}
					int num2 = CalculateChainDepth(val3, maxDepth, remainingDepth - 1, markAsTooShort, streamsInProgress);
					num = Math.Max(num, num2 + 1);
				}
			}
			int num3 = Math.Min(num, remainingDepth);
			if (remainingDepth == maxDepth)
			{
				SetStrongerStreamChainDepth(stream, num3);
			}
			return num3;
		}
		finally
		{
			streamsInProgress.Remove(stream);
		}
	}

	protected virtual bool TiebreakStreamStrength(TStreamSystem stream1, TStreamSystem stream2)
	{
		TCoordinate drainCoordinate = GetDrainCoordinate(stream1);
		TCoordinate drainCoordinate2 = GetDrainCoordinate(stream2);
		if (drainCoordinate.X == drainCoordinate2.X)
		{
			return drainCoordinate.Z > drainCoordinate2.Z;
		}
		return drainCoordinate.X > drainCoordinate2.X;
	}

	public static HashSet<TCoordinate> GetAffectedChunks(IEnumerable<TCoordinate> streamChunkCoordinates, int radius)
	{
		HashSet<TCoordinate> hashSet = new HashSet<TCoordinate>();
		foreach (TCoordinate streamChunkCoordinate in streamChunkCoordinates)
		{
			hashSet.Add(streamChunkCoordinate);
			for (int i = -radius; i <= radius; i++)
			{
				int num = radius - Math.Abs(i);
				for (int j = -num; j <= num; j++)
				{
					TCoordinate item = (TCoordinate)streamChunkCoordinate.CreateCoordinate(streamChunkCoordinate.X + i, streamChunkCoordinate.Z + j);
					hashSet.Add(item);
				}
			}
		}
		return hashSet;
	}
}
