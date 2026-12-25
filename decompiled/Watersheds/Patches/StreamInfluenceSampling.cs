using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;

namespace Watersheds.Patches;

internal static class StreamInfluenceSampling
{
	[ThreadStatic]
	private static List<SmallStreamMap> ts_querySmallStreamMaps;

	[ThreadStatic]
	private static List<LargeStreamMap> ts_queryLargeStreamMaps;

	[ThreadStatic]
	private static List<MassiveStreamMap> ts_queryMassiveStreamMaps;

	public static bool IsInsideAnyStreamBed(int worldX, int worldZ)
	{
		CollectStreamMapsForQuery(worldX, worldZ, out var smallStreamMaps, out var largeStreamMaps, out var massiveStreamMaps);
		WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(worldX, worldZ);
		if (!AnyStreamBedContains(smallStreamMaps, worldCoordinate) && !AnyStreamBedContains(largeStreamMaps, worldCoordinate))
		{
			return AnyStreamBedContains(massiveStreamMaps, worldCoordinate);
		}
		return true;
	}

	public static float StrongestBankAlphaAt(int worldX, int worldZ)
	{
		CollectStreamMapsForQuery(worldX, worldZ, out var smallStreamMaps, out var largeStreamMaps, out var massiveStreamMaps);
		WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(worldX, worldZ);
		StrongestStreamInfluence strongestStreamInfluence = default;
		strongestStreamInfluence.ConsiderStreamMaps(smallStreamMaps, worldCoordinate);
		strongestStreamInfluence.ConsiderStreamMaps(largeStreamMaps, worldCoordinate);
		strongestStreamInfluence.ConsiderStreamMaps(massiveStreamMaps, worldCoordinate);
		return strongestStreamInfluence.BankAlpha;
	}

	public static void CollectStreamMapsInfluencingChunk(SmallChunkMapCoordinate chunkCoordinate, List<SmallStreamMap> smallStreamMaps, List<LargeStreamMap> largeStreamMaps, List<MassiveStreamMap> massiveStreamMaps)
	{
		smallStreamMaps.Clear();
		largeStreamMaps.Clear();
		massiveStreamMaps.Clear();
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		if (watershedChunkStorage == null)
		{
			return;
		}
		if (TerrainPassStreamMaps.TryGetForChunk(chunkCoordinate.X, chunkCoordinate.Z, out Dictionary<(int, int), SmallStreamMap> smallStreamMaps2, out Dictionary<(int, int), LargeStreamMap> largeStreamMaps2, out Dictionary<(int, int), MassiveStreamMap> massiveStreamMaps2))
		{
			if (smallStreamMaps2 != null)
			{
				smallStreamMaps.AddRange(smallStreamMaps2.Values);
			}
			if (largeStreamMaps2 != null)
			{
				largeStreamMaps.AddRange(largeStreamMaps2.Values);
			}
			if (massiveStreamMaps2 == null || !WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
			{
				return;
			}
			{
				foreach (KeyValuePair<(int, int), MassiveStreamMap> item in massiveStreamMaps2)
				{
					if (WillGenerateInTerrain(watershedChunkStorage, new MassiveChunkMapCoordinate(item.Key.Item1, item.Key.Item2)))
					{
						massiveStreamMaps.Add(item.Value);
					}
				}
				return;
			}
		}
		ConcurrentHashSet<SmallChunkMapCoordinate> concurrentHashSet = watershedChunkStorage.GetSmall(chunkCoordinate)?.StreamsInfluencingThisChunk?.Value;
		if (concurrentHashSet != null && concurrentHashSet.Count > 0)
		{
			foreach (SmallChunkMapCoordinate item2 in concurrentHashSet)
			{
				SmallStreamMap smallStreamMap = watershedChunkStorage.TryGetCachedStreamMap(item2);
				if (smallStreamMap != null)
				{
					smallStreamMaps.Add(smallStreamMap);
				}
			}
		}
		LargeChunkMapCoordinate largeChunkMapCoordinate = chunkCoordinate.ToLargeChunkCoordinate();
		ConcurrentHashSet<LargeChunkMapCoordinate> concurrentHashSet2 = watershedChunkStorage.GetLarge(largeChunkMapCoordinate)?.LargeStreamsInfluencingThisChunk?.Value;
		if (concurrentHashSet2 != null && concurrentHashSet2.Count > 0)
		{
			foreach (LargeChunkMapCoordinate item3 in concurrentHashSet2)
			{
				LargeStreamMap largeStreamMap = watershedChunkStorage.TryGetCachedLargeStreamMap(item3);
				if (largeStreamMap != null)
				{
					largeStreamMaps.Add(largeStreamMap);
				}
			}
		}
		if (!WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			return;
		}
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = largeChunkMapCoordinate.ToMassiveChunkCoordinate();
		ConcurrentHashSet<MassiveChunkMapCoordinate> concurrentHashSet3 = watershedChunkStorage.GetMassive((X: massiveChunkMapCoordinate.X, Z: massiveChunkMapCoordinate.Z))?.MassiveStreamsInfluencingThisChunk?.Value;
		if (concurrentHashSet3 == null || concurrentHashSet3.Count <= 0)
		{
			return;
		}
		foreach (MassiveChunkMapCoordinate item4 in concurrentHashSet3)
		{
			if (WillGenerateInTerrain(watershedChunkStorage, item4))
			{
				MassiveStreamMap massiveStreamMap = watershedChunkStorage.TryGetCachedMassiveStreamMap((X: item4.X, Z: item4.Z));
				if (massiveStreamMap != null)
				{
					massiveStreamMaps.Add(massiveStreamMap);
				}
			}
		}
	}

	private static void CollectStreamMapsForQuery(int worldX, int worldZ, out List<SmallStreamMap> smallStreamMaps, out List<LargeStreamMap> largeStreamMaps, out List<MassiveStreamMap> massiveStreamMaps)
	{
		smallStreamMaps = ts_querySmallStreamMaps ?? (ts_querySmallStreamMaps = new List<SmallStreamMap>(8));
		largeStreamMaps = ts_queryLargeStreamMaps ?? (ts_queryLargeStreamMaps = new List<LargeStreamMap>(8));
		massiveStreamMaps = ts_queryMassiveStreamMaps ?? (ts_queryMassiveStreamMaps = new List<MassiveStreamMap>(8));
		SmallChunkMapCoordinate chunkCoordinate = new SmallChunkMapCoordinate(worldX >> 5, worldZ >> 5);
		CollectStreamMapsInfluencingChunk(chunkCoordinate, smallStreamMaps, largeStreamMaps, massiveStreamMaps);
	}

	private static bool AnyStreamBedContains<TCoordinate>(IReadOnlyList<StreamMap<TCoordinate>> streamMaps, WorldMapCoordinate worldCoordinate) where TCoordinate : IChunkCoordinate
	{
		for (int i = 0; i < streamMaps.Count; i++)
		{
			if (streamMaps[i].TrySampleAtWorldPosition(worldCoordinate, out var sample) && sample.bedAlpha > 0f)
			{
				return true;
			}
		}
		return false;
	}

	private static bool WillGenerateInTerrain(WatershedChunkStorage chunkStorage, MassiveChunkMapCoordinate massiveStreamDrainCoordinate)
	{
		StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = chunkStorage.GetMassiveStreamSystem(massiveStreamDrainCoordinate);
		if (massiveStreamSystem != null)
		{
			return massiveStreamSystem.Validation.Status == StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid;
		}
		return true;
	}
}
