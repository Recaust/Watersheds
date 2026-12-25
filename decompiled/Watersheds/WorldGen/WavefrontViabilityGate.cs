using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.Profiling;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen;

public sealed class WavefrontViabilityGate(WatershedGeneration generation)
{
	private static readonly (int dx, int dz)[] CardinalOffsets = new (int, int)[4]
	{
		(1, 0),
		(-1, 0),
		(0, 1),
		(0, -1)
	};

	public int ComputeSmallCeiling(int chunkX, int chunkZ)
	{
		if (IsStreamPossible(chunkX, chunkZ, ChunkScale.Small))
		{
			return WorkUnitDefinitions.SMALL_FINAL_PREPARATION;
		}
		return SmallFloor();
	}

	private static int SmallFloor()
	{
		return WorkUnitDefinitions.GateFloor(ChunkScale.Small);
	}

	public int ComputeSmallPrefetchTarget(int chunkX, int chunkZ)
	{
		if (generation.chunkStorage.GetCachedIsStreamPossible((X: chunkX, Z: chunkZ), ChunkScale.Small) == true)
		{
			return WorkUnitDefinitions.SMALL_FINAL_PREPARATION;
		}
		return SmallFloor();
	}

	public int ComputeLargeCeiling(int chunkX, int chunkZ)
	{
		if (IsStreamPossible(chunkX, chunkZ, ChunkScale.Large))
		{
			return WorkUnitDefinitions.LARGE_FINAL_PREPARATION;
		}
		return WorkUnitDefinitions.LARGE_SLOPE_SAMPLE;
	}

	public int ComputeMassiveCeiling(int chunkX, int chunkZ)
	{
		if (IsStreamPossible(chunkX, chunkZ, ChunkScale.Massive))
		{
			return WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION;
		}
		return WorkUnitDefinitions.MASSIVE_SLOPE_SAMPLE;
	}

	public bool IsStreamPossible(int chunkX, int chunkZ, ChunkScale scale)
	{
		bool? cachedIsStreamPossible = generation.chunkStorage.GetCachedIsStreamPossible((X: chunkX, Z: chunkZ), scale);
		if (cachedIsStreamPossible.HasValue)
		{
			return cachedIsStreamPossible.Value;
		}
		try
		{
			bool flag = FloodIsStreamPossible(chunkX, chunkZ, scale);
			generation.chunkStorage.SetCachedIsStreamPossible((X: chunkX, Z: chunkZ), flag, scale);
			return flag;
		}
		finally
		{
		}
	}

	private bool FloodIsStreamPossible(int chunkX, int chunkZ, ChunkScale scale)
	{
		int sTREAM_TERRAIN_INFLUENCE_RADIUS = WatershedsConfigAccess.STREAM_TERRAIN_INFLUENCE_RADIUS;
		int pathingIterations = WorkUnitDefinitions.PathingIterations;
		Queue<(int, int, int)> queue = new Queue<(int, int, int)>();
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>();
		HashSet<(int, int)> classified = new HashSet<(int, int)>();
		Dictionary<(int, int), (int, int)> dictionary = new Dictionary<(int, int), (int, int)>();
		HashSet<(int, int)> hashSet2 = new HashSet<(int, int)>();
		bool flag = false;
		for (int i = -sTREAM_TERRAIN_INFLUENCE_RADIUS; i <= sTREAM_TERRAIN_INFLUENCE_RADIUS; i++)
		{
			for (int j = -sTREAM_TERRAIN_INFLUENCE_RADIUS; j <= sTREAM_TERRAIN_INFLUENCE_RADIUS; j++)
			{
				int num = chunkX + i;
				int num2 = chunkZ + j;
				if (IsConductive(num, num2, scale, classified))
				{
					if (hashSet.Add((num, num2)))
					{
						if (HasStreamPossibleParent(num, num2, scale))
						{
							CacheSuccessPathVerdicts((x: num, z: num2), dictionary, sTREAM_TERRAIN_INFLUENCE_RADIUS, scale);
							return true;
						}
						queue.Enqueue((num, num2, 0));
					}
				}
				else
				{
					hashSet2.Add((num, num2));
				}
			}
		}
		while (queue.Count > 0)
		{
			(int, int, int) tuple = queue.Dequeue();
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			int item3 = tuple.Item3;
			(int, int)[] cardinalOffsets = CardinalOffsets;
			for (int k = 0; k < cardinalOffsets.Length; k++)
			{
				(int, int) tuple2 = cardinalOffsets[k];
				int item4 = tuple2.Item1;
				int item5 = tuple2.Item2;
				int num3 = item + item4;
				int num4 = item2 + item5;
				Classify(num3, num4, scale, classified, out var type, out var conductive);
				if (type.IsDrainType() && IsViableDrain(num3, num4, scale))
				{
					CacheSuccessPathVerdicts((x: item, z: item2), dictionary, sTREAM_TERRAIN_INFLUENCE_RADIUS, scale);
					return true;
				}
				if (conductive)
				{
					if (item3 < pathingIterations)
					{
						if (hashSet.Add((num3, num4)))
						{
							dictionary[(num3, num4)] = (item, item2);
							if (HasStreamPossibleParent(num3, num4, scale))
							{
								CacheSuccessPathVerdicts((x: num3, z: num4), dictionary, sTREAM_TERRAIN_INFLUENCE_RADIUS, scale);
								return true;
							}
							queue.Enqueue((num3, num4, item3 + 1));
						}
					}
					else if (!hashSet.Contains((num3, num4)))
					{
						flag = true;
					}
				}
				else
				{
					hashSet2.Add((num3, num4));
				}
			}
		}
		if (!flag)
		{
			CacheExhaustedBasinVerdicts(hashSet, hashSet2, sTREAM_TERRAIN_INFLUENCE_RADIUS, scale);
		}
		return false;
	}

	private void CacheSuccessPathVerdicts((int x, int z) pathEnd, Dictionary<(int x, int z), (int x, int z)> parents, int influenceRadius, ChunkScale scale)
	{
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>();
		int num = 0;
		(int, int) key = pathEnd;
		while (true)
		{
			for (int i = -influenceRadius; i <= influenceRadius; i++)
			{
				for (int j = -influenceRadius; j <= influenceRadius; j++)
				{
					(int, int) tuple = (key.Item1 + i, key.Item2 + j);
					if (hashSet.Add(tuple) && !IsOutOfBounds(tuple.Item1, tuple.Item2, scale))
					{
						generation.chunkStorage.SetCachedIsStreamPossible(tuple, isStreamPossible: true, scale);
						num++;
					}
				}
			}
			if (parents.TryGetValue(key, out (int, int) value))
			{
				key = value;
				continue;
			}
			break;
		}
	}

	private void CacheExhaustedBasinVerdicts(HashSet<(int x, int z)> conductiveReach, HashSet<(int x, int z)> knownBarriers, int influenceRadius, ChunkScale scale)
	{
		int num = int.MaxValue;
		int num2 = int.MinValue;
		int num3 = int.MaxValue;
		int num4 = int.MinValue;
		foreach (var (num5, num6) in conductiveReach)
		{
			if (num5 < num)
			{
				num = num5;
			}
			if (num5 > num2)
			{
				num2 = num5;
			}
			if (num6 < num3)
			{
				num3 = num6;
			}
			if (num6 > num4)
			{
				num4 = num6;
			}
		}
		foreach (var (num7, num8) in knownBarriers)
		{
			if (num7 < num)
			{
				num = num7;
			}
			if (num7 > num2)
			{
				num2 = num7;
			}
			if (num8 < num3)
			{
				num3 = num8;
			}
			if (num8 > num4)
			{
				num4 = num8;
			}
		}
		if (num > num2)
		{
			return;
		}
		int num9 = num2 - num + 1;
		int num10 = num4 - num3 + 1;
		if ((long)num9 * (long)num10 > 1048576)
		{
			return;
		}
		int num11 = num10 + 1;
		int[] array = new int[(num9 + 1) * num11];
		for (int i = 0; i < num9; i++)
		{
			int num12 = (i + 1) * num11;
			int num13 = i * num11;
			for (int j = 0; j < num10; j++)
			{
				(int, int) item = (num + i, num3 + j);
				int num14 = ((conductiveReach.Contains(item) || knownBarriers.Contains(item)) ? 1 : 0);
				array[num12 + j + 1] = num14 + array[num13 + j + 1] + array[num12 + j] - array[num13 + j];
			}
		}
		int num15 = 2 * influenceRadius + 1;
		int num16 = num15 * num15;
		int num17 = 0;
		for (int k = influenceRadius; k < num9 - influenceRadius; k++)
		{
			int num18 = k - influenceRadius;
			for (int l = influenceRadius; l < num10 - influenceRadius; l++)
			{
				int num19 = l - influenceRadius;
				int num20 = array[(num18 + num15) * num11 + num19 + num15] - array[num18 * num11 + num19 + num15] - array[(num18 + num15) * num11 + num19] + array[num18 * num11 + num19];
				if (num20 == num16)
				{
					int num21 = num + k;
					int num22 = num3 + l;
					if (!IsOutOfBounds(num21, num22, scale))
					{
						generation.chunkStorage.SetCachedIsStreamPossible((X: num21, Z: num22), isStreamPossible: false, scale);
						num17++;
					}
				}
			}
		}
	}

	private bool HasStreamPossibleParent(int x, int z, ChunkScale scale)
	{
		switch (scale)
		{
		case ChunkScale.Small:
			return IsStreamPossible(x / 2, z / 2, ChunkScale.Large);
		case ChunkScale.Large:
			if (CrossScaleStreamDrains.MassiveBranchingAvailable)
			{
				return IsStreamPossible(x / 2, z / 2, ChunkScale.Massive);
			}
			break;
		}
		return false;
	}

	public void EnsureReachableApronsForValidationSet(int chunkX, int chunkZ, ChunkScale scale)
	{
		int finalPrepRadius = WorkUnitDefinitions.FinalPrepRadius;
		for (int i = -finalPrepRadius; i <= finalPrepRadius; i++)
		{
			for (int j = -finalPrepRadius; j <= finalPrepRadius; j++)
			{
				EnsureReachableApron(chunkX + i, chunkZ + j, scale);
			}
		}
	}

	private byte[] EnsureReachableApron(int chunkX, int chunkZ, ChunkScale scale)
	{
		if (IsOutOfBounds(chunkX, chunkZ, scale))
		{
			return null;
		}
		byte[] cachedReachableApron = generation.chunkStorage.GetCachedReachableApron((X: chunkX, Z: chunkZ), scale);
		if (cachedReachableApron != null)
		{
			return cachedReachableApron;
		}
		try
		{
			byte[] array = ComputeReachableApron(chunkX, chunkZ, scale);
			generation.chunkStorage.SetCachedReachableApron((X: chunkX, Z: chunkZ), array, scale);
			return array;
		}
		finally
		{
		}
	}

	private byte[] ComputeReachableApron(int chunkX, int chunkZ, ChunkScale scale)
	{
		int pathingIterations = WorkUnitDefinitions.PathingIterations;
		int sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS = WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS;
		HashSet<(int, int)> classified = new HashSet<(int, int)>();
		HashSet<(int, int)> hashSet = ConductiveFloodFrom(new _003C_003Ez__ReadOnlySingleElementList<(int, int)>((chunkX, chunkZ)), pathingIterations, scale, classified, markDrains: false);
		HashSet<(int, int)> hashSet2 = new HashSet<(int, int)>();
		foreach (var item4 in hashSet)
		{
			int item = item4.Item1;
			int item2 = item4.Item2;
			for (int i = -sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS; i <= sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS; i++)
			{
				int num = sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS - ((i < 0) ? (-i) : i);
				for (int j = -num; j <= num; j++)
				{
					(int, int) item3 = (item + i, item2 + j);
					if (!hashSet2.Contains(item3) && IsConductive(item3.Item1, item3.Item2, scale, classified))
					{
						hashSet2.Add(item3);
					}
				}
			}
		}
		HashSet<(int, int)> hashSet3 = ConductiveFloodFrom(hashSet2, pathingIterations, scale, classified, markDrains: true);
		byte[] array = new byte[ValidationApronGeometry.MaskByteCount];
		(short, short)[] offsets = ValidationApronGeometry.Offsets;
		for (int k = 0; k < offsets.Length; k++)
		{
			if (hashSet3.Contains((chunkX + offsets[k].Item1, chunkZ + offsets[k].Item2)))
			{
				ValidationApronGeometry.SetBit(array, k);
			}
		}
		return array;
	}

	private HashSet<(int x, int z)> ConductiveFloodFrom(IEnumerable<(int x, int z)> seeds, int budget, ChunkScale scale, HashSet<(int x, int z)> classified, bool markDrains)
	{
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>();
		Queue<(int, int, int)> queue = new Queue<(int, int, int)>();
		foreach (var seed in seeds)
		{
			if (hashSet.Add(seed))
			{
				queue.Enqueue((seed.x, seed.z, 0));
			}
		}
		while (queue.Count > 0)
		{
			var (num, num2, num3) = queue.Dequeue();
			if (num3 >= budget)
			{
				continue;
			}
			(int, int)[] cardinalOffsets = CardinalOffsets;
			for (int i = 0; i < cardinalOffsets.Length; i++)
			{
				(int, int) tuple2 = cardinalOffsets[i];
				int item = tuple2.Item1;
				int item2 = tuple2.Item2;
				int num4 = num + item;
				int num5 = num2 + item2;
				Classify(num4, num5, scale, classified, out var type, out var conductive);
				if (conductive)
				{
					if (hashSet.Add((num4, num5)))
					{
						queue.Enqueue((num4, num5, num3 + 1));
					}
				}
				else if (markDrains && type.IsDrainType())
				{
					hashSet.Add((num4, num5));
				}
			}
		}
		return hashSet;
	}

	private bool IsConductive(int x, int z, ChunkScale scale, HashSet<(int x, int z)> classified)
	{
		Classify(x, z, scale, classified, out var _, out var conductive);
		return conductive;
	}

	private void Classify(int x, int z, ChunkScale scale, HashSet<(int x, int z)> classified, out ChunkType type, out bool conductive)
	{
		if (IsOutOfBounds(x, z, scale))
		{
			type = ChunkType.OUT_OF_BOUNDS;
			conductive = false;
			classified.Add((x, z));
			return;
		}
		bool flag = generation.chunkStorage.TryGetCachedChunkType((X: x, Z: z), scale, out var _);
		type = generation.chunkStorage.GetCachedChunkType((X: x, Z: z), scale, generation);
		classified.Add((x, z));
		if (type != ChunkType.LAND)
		{
			conductive = false;
		}
		else if (StoryStructureStreamExclusion.IsExcluded(x, z, scale))
		{
			conductive = false;
		}
		else
		{
			conductive = !IsTerrainTooRough(x, z, scale);
		}
	}

	private static GlobalTerrainSampleProfiler.FrontierClassification ClassifyFrontierCost(bool wasCached, ChunkType type)
	{
		if (wasCached)
		{
			return GlobalTerrainSampleProfiler.FrontierClassification.CacheHit;
		}
		return type switch
		{
			ChunkType.DRAIN => GlobalTerrainSampleProfiler.FrontierClassification.OceanMap, 
			ChunkType.RIVER_DRAIN => GlobalTerrainSampleProfiler.FrontierClassification.River, 
			_ => GlobalTerrainSampleProfiler.FrontierClassification.FullSample, 
		};
	}

	private bool IsViableDrain(int x, int z, ChunkScale scale)
	{
		bool? cachedIsDrainAreaLargeEnough = generation.chunkStorage.GetCachedIsDrainAreaLargeEnough((X: x, Z: z), scale);
		if (cachedIsDrainAreaLargeEnough.HasValue)
		{
			return cachedIsDrainAreaLargeEnough.Value;
		}
		int num = CountDrainChunksInArea(x, z, scale);
		return num >= WatershedsConfigAccess.NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM;
	}

	private int CountDrainChunksInArea(int originX, int originZ, ChunkScale scale)
	{
		int dRAIN_AREA_RADIUS = WatershedsConfigAccess.DRAIN_AREA_RADIUS;
		int nUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM = WatershedsConfigAccess.NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM;
		int num = 0;
		for (int i = -dRAIN_AREA_RADIUS; i <= dRAIN_AREA_RADIUS; i++)
		{
			int num2 = ((i < 0) ? (-i) : i);
			int num3 = dRAIN_AREA_RADIUS - num2;
			int item = originX + i;
			for (int j = -num3; j <= num3; j++)
			{
				ChunkType cachedChunkType = generation.chunkStorage.GetCachedChunkType((X: item, Z: originZ + j), scale, generation);
				if (cachedChunkType.IsDrainType() && ++num >= nUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM)
				{
					return num;
				}
			}
		}
		return num;
	}

	private bool IsTerrainTooRough(int x, int z, ChunkScale scale)
	{
		switch (scale)
		{
		case ChunkScale.Small:
		{
			SmallWatershedChunk smallWatershedChunk = generation.EnsureSmallChunkAtStage(x, z, GenerationStage.SmallSlopeSample);
			if (smallWatershedChunk == null)
			{
				return false;
			}
			return smallWatershedChunk.SlopeSampleData?.IsTerrainTooRoughForStreams == true;
		}
		case ChunkScale.Massive:
		{
			MassiveWatershedChunk massiveWatershedChunk = generation.EnsureMassiveChunkAtStage(x, z, GenerationStage.MassiveSlopeSample);
			if (massiveWatershedChunk == null)
			{
				return false;
			}
			return massiveWatershedChunk.SlopeSampleData?.IsTerrainTooRoughForStreams == true;
		}
		default:
		{
			LargeWatershedChunk largeWatershedChunk = generation.EnsureLargeChunkAtStage(x, z, GenerationStage.LargeSlopeSample);
			if (largeWatershedChunk == null)
			{
				return false;
			}
			return largeWatershedChunk.SlopeSampleData?.IsTerrainTooRoughForStreams == true;
		}
		}
	}

	private bool IsOutOfBounds(int x, int z, ChunkScale scale)
	{
		int num = generation.api.WorldManager.MapSizeX / 32;
		int num2 = generation.api.WorldManager.MapSizeZ / 32;
		int num3 = scale.SmallChunksPerAxis();
		int num4 = x * num3;
		int num5 = z * num3;
		if (num4 >= 0 && num4 + num3 - 1 < num && num5 >= 0)
		{
			return num5 + num3 - 1 >= num2;
		}
		return true;
	}
}
