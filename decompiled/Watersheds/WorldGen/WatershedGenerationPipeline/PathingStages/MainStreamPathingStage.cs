using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.PathingStages;

public abstract class MainStreamPathingStage<TCoordinate, TChunk, TPathingData, TStreamSystem, TStreamSection> where TCoordinate : struct, IChunkCoordinate where TChunk : WatershedChunk where TPathingData : class where TStreamSection : class
{
	private readonly struct ParentAvoidanceContext(HashSet<(int X, int Z)> directCells, int directDivisor, bool frontierHasLeftParent, HashSet<(int X, int Z)> grandCells, int grandDivisor)
	{
		public readonly HashSet<(int X, int Z)> DirectCells = directCells;

		public readonly int DirectDivisor = directDivisor;

		public readonly bool FrontierHasLeftParent = frontierHasLeftParent;

		public readonly HashSet<(int X, int Z)> GrandCells = grandCells;

		public readonly int GrandDivisor = grandDivisor;

		public bool IsActive => DirectCells != null;
	}

	public class ChunkNeighbours(TCoordinate chunkCoordinate)
	{
		public readonly TCoordinate ChunkCoordinate = chunkCoordinate;

		public readonly TCoordinate North = (TCoordinate)chunkCoordinate.North();

		public readonly TCoordinate East = (TCoordinate)chunkCoordinate.East();

		public readonly TCoordinate South = (TCoordinate)chunkCoordinate.South();

		public readonly TCoordinate West = (TCoordinate)chunkCoordinate.West();

		public bool isOutOfBounds;

		public ConcurrentBag<(TCoordinate Coordinate, int ValidBelowIteration)> validInflowNeighboursForIteration = new ConcurrentBag<(TCoordinate, int)>();
	}

	public WatershedGeneration watershedGeneration;

	protected readonly ConcurrentDictionary<(TCoordinate coordinate, int depth, int iteration), double> pathScoreCache = new ConcurrentDictionary<(TCoordinate, int, int), double>();

	private readonly ConcurrentDictionary<(int ScaleId, int DrainX, int DrainZ), HashSet<(int X, int Z)>> parentPathCellCache = new ConcurrentDictionary<(int, int, int), HashSet<(int, int)>>();

	private const int ParentAvoidanceMarginMax = 3;

	private const double MaxInflowAngleDifferenceDegrees = 91.0;

	protected virtual int DrainAreaChunkThreshold => WatershedsConfigAccess.NUMBER_OF_DRAIN_CHUNKS_WITHIN_AREA_FOR_STREAM;

	protected abstract (FindOrGenerateChunkResult, TChunk) FindOrGenerateChunk(WatershedGeneration gen, GenerationStage stage, TCoordinate coordinate, Stopwatch sw);

	protected abstract ChunkScale GetChunkScale();

	protected abstract TPathingData GetPathingData(TChunk chunk);

	protected abstract TPathingData CreatePathingData();

	protected abstract void SetPathingData(TChunk chunk, TPathingData data);

	protected abstract TCoordinate GetChunkCoordinate(TChunk chunk);

	protected abstract TStreamSystem GetStreamSystem(TPathingData data);

	protected abstract TCoordinate GetTopOfMainStream(TStreamSystem stream);

	protected abstract TCoordinate GetDrainCoordinate(TStreamSystem stream);

	protected abstract bool MainStreamContains(TStreamSystem stream, TCoordinate coordinate);

	protected abstract ParentStreamConnection GetParentConnection(TStreamSystem stream);

	protected abstract TStreamSection CreateStreamSection(TCoordinate coordinate, float heightRange, double flow);

	protected abstract bool AddMainStreamChunkCoordinate(TStreamSystem stream, TStreamSection section);

	protected abstract bool TryAddStream(TPathingData data, int iteration, TCoordinate drainCoordinate);

	protected abstract bool TryAddToFinalPath(TPathingData data, TCoordinate drainCoordinate);

	protected abstract GenerationStage GetPathingPrerequisiteStage();

	protected abstract GenerationStage GetSlopeSampleStage();

	public abstract string GetStreamPathingKeyPrefix();

	protected abstract string GetStreamPathingDataInitKeyPrefix();

	protected abstract void SetIsDrainAreaLargeEnough(TPathingData data, bool value);

	protected virtual bool HasScoreData(TChunk chunk)
	{
		return chunk?.WaterFlowData != null;
	}

	protected virtual double GetCandidateScore(TChunk chunk)
	{
		return (chunk?.WaterFlowData?.CurrentLastFlowStage?.Magnitude).GetValueOrDefault();
	}

	protected virtual double GetSectionFlow(TChunk chunk)
	{
		return chunk.WaterFlowData.CurrentLastFlowStage.Magnitude;
	}

	protected ChunkType GetEffectiveChunkType(TChunk chunk)
	{
		ChunkType rawType;
		if (chunk is SmallWatershedChunk smallWatershedChunk)
		{
			rawType = smallWatershedChunk.Type;
		}
		else
		{
			rawType = ((chunk is LargeWatershedChunk largeWatershedChunk) ? largeWatershedChunk.Type : ChunkType.OUT_OF_BOUNDS);
		}
		TCoordinate chunkCoordinate = GetChunkCoordinate(chunk);
		return CrossScaleStreamDrains.GetEffectiveType(rawType, chunkCoordinate.X, chunkCoordinate.Z, GetChunkScale(), watershedGeneration.chunkStorage);
	}

	protected virtual bool IsValidFlow(TChunk adjacentChunk, TChunk currentChunk, int angleTowardsCurrentChunksDirection, out int validForIterationsBelowThis)
	{
		validForIterationsBelowThis = int.MaxValue;
		if (adjacentChunk == null || currentChunk == null)
		{
			return false;
		}
		ThrowIfMismatchedChunkScales(adjacentChunk, currentChunk);
		ChunkType effectiveChunkType = GetEffectiveChunkType(adjacentChunk);
		ChunkType effectiveChunkType2 = GetEffectiveChunkType(currentChunk);
		if (effectiveChunkType.IsBlockingType())
		{
			return false;
		}
		SlopeSampleData slopeSampleData = adjacentChunk.SlopeSampleData;
		if (slopeSampleData != null && slopeSampleData.IsTerrainTooRoughForStreams)
		{
			return false;
		}
		TCoordinate chunkCoordinate = GetChunkCoordinate(adjacentChunk);
		if (StoryStructureStreamExclusion.IsExcluded(chunkCoordinate.X, chunkCoordinate.Z, GetChunkScale()))
		{
			return false;
		}
		WaterFlowCommon.FlowStage flowStage = adjacentChunk.WaterFlowData?.CurrentLastFlowStage;
		if (flowStage == null)
		{
			return false;
		}
		if (effectiveChunkType2.IsDrainType())
		{
			if (!FlowPointsTowardCurrentChunk(flowStage, angleTowardsCurrentChunksDirection))
			{
				return false;
			}
			validForIterationsBelowThis = DrainProximityIterationLimit(adjacentChunk);
			return true;
		}
		WaterFlowCommon.FlowStage flowStage2 = currentChunk.WaterFlowData?.CurrentLastFlowStage;
		if (flowStage2 == null)
		{
			return false;
		}
		if (AdjacentSitsTooFarBelowCurrent(flowStage, flowStage2))
		{
			return false;
		}
		if (flowStage.Slope.Magnitude < (double)WatershedsConfigAccess.MINIMUM_SLOPE_MAGNITUDE_FOR_DIRECTIONAL_INFLOW)
		{
			validForIterationsBelowThis = DrainProximityIterationLimit(adjacentChunk);
			return true;
		}
		if (!FlowPointsTowardCurrentChunk(flowStage, angleTowardsCurrentChunksDirection))
		{
			return false;
		}
		if (!CombinedFlowPointsTowardCurrentChunk(flowStage, flowStage2, angleTowardsCurrentChunksDirection))
		{
			return false;
		}
		validForIterationsBelowThis = DrainProximityIterationLimit(adjacentChunk);
		return true;
	}

	private static void ThrowIfMismatchedChunkScales(TChunk adjacentChunk, TChunk currentChunk)
	{
		bool flag = adjacentChunk is SmallWatershedChunk;
		bool flag2 = adjacentChunk is LargeWatershedChunk;
		bool flag3 = currentChunk is SmallWatershedChunk;
		bool flag4 = currentChunk is LargeWatershedChunk;
		if ((flag & flag4) || (flag2 & flag3))
		{
			throw new InvalidOperationException("IsValidFlow called with mismatched chunk scales: adjacent is " + adjacentChunk.GetType().Name + ", current is " + currentChunk.GetType().Name);
		}
	}

	private static bool AdjacentSitsTooFarBelowCurrent(WaterFlowCommon.FlowStage adjacentFlow, WaterFlowCommon.FlowStage currentFlow)
	{
		return adjacentFlow.Slope.Height <= currentFlow.Slope.Height - 2;
	}

	private static bool FlowPointsTowardCurrentChunk(WaterFlowCommon.FlowStage flow, int angleTowardsCurrentChunksDirection)
	{
		return Mapping.GetDifferenceBetweenDegreeAngles(flow.Slope.DegreesAngle, angleTowardsCurrentChunksDirection) <= 91.0;
	}

	private static bool CombinedFlowPointsTowardCurrentChunk(WaterFlowCommon.FlowStage adjacentFlow, WaterFlowCommon.FlowStage currentFlow, int angleTowardsCurrentChunksDirection)
	{
		double num = adjacentFlow.Slope.DegreesAngle * Math.PI / 180.0;
		double num2 = currentFlow.Slope.DegreesAngle * Math.PI / 180.0;
		double y = Math.Sin(num) * adjacentFlow.Magnitude + Math.Sin(num2) * currentFlow.Magnitude;
		double num3 = (0.0 - Math.Cos(num)) * adjacentFlow.Magnitude + (0.0 - Math.Cos(num2)) * currentFlow.Magnitude;
		double num4 = Math.Atan2(y, 0.0 - num3) * 180.0 / Math.PI;
		if (num4 < 0.0)
		{
			num4 += 360.0;
		}
		return Mapping.GetDifferenceBetweenDegreeAngles(num4, angleTowardsCurrentChunksDirection) <= 91.0;
	}

	private static int DrainProximityIterationLimit(WatershedChunk chunk)
	{
		ClosestDrainChunk? closestDrainChunk = chunk.DrainPressureData?.ClosestDrainChunk;
		if (!closestDrainChunk.HasValue)
		{
			return int.MaxValue;
		}
		return ProximityIterationLimit(closestDrainChunk.Value.DistanceAway);
	}

	private static int ProximityIterationLimit(int distance)
	{
		return distance switch
		{
			1 => 2, 
			2 => 4, 
			3 => 6, 
			_ => int.MaxValue, 
		};
	}

	private ParentAvoidanceContext BuildParentAvoidanceContext(TStreamSystem streamSystem, TCoordinate frontier)
	{
		ParentStreamConnection parentConnection = GetParentConnection(streamSystem);
		if (parentConnection == null)
		{
			return default;
		}
		HashSet<(int, int)> orBuildParentPathCells = GetOrBuildParentPathCells(parentConnection);
		if (orBuildParentPathCells.Count == 0)
		{
			return default;
		}
		int num = parentConnection.ParentScale.BlockSize() / GetChunkScale().BlockSize();
		if (num <= 0)
		{
			return default;
		}
		int num2 = BranchDistanceToParent(frontier.X, frontier.Z, num, orBuildParentPathCells);
		bool frontierHasLeftParent = num2 >= 1;
		HashSet<(int, int)> grandCells = null;
		int grandDivisor = 0;
		ParentStreamConnection ancestorConnection = GetAncestorConnection(parentConnection);
		if (ancestorConnection != null)
		{
			HashSet<(int, int)> orBuildParentPathCells2 = GetOrBuildParentPathCells(ancestorConnection);
			int num3 = ancestorConnection.ParentScale.BlockSize() / GetChunkScale().BlockSize();
			if (orBuildParentPathCells2.Count > 0 && num3 > 0)
			{
				grandCells = orBuildParentPathCells2;
				grandDivisor = num3;
			}
		}
		return new ParentAvoidanceContext(orBuildParentPathCells, num, frontierHasLeftParent, grandCells, grandDivisor);
	}

	private ParentStreamConnection GetAncestorConnection(ParentStreamConnection parentConnection)
	{
		if (parentConnection.ParentScale == ChunkScale.Massive)
		{
			return null;
		}
		(int, int) drainChunkCoordinate = (parentConnection.ParentDrainX, parentConnection.ParentDrainZ);
		return watershedGeneration.chunkStorage.GetLargeStreamSystem(drainChunkCoordinate)?.ParentConnection;
	}

	private HashSet<(int X, int Z)> GetOrBuildParentPathCells(ParentStreamConnection parentConnection)
	{
		return parentPathCellCache.GetOrAdd((parentConnection.ParentScaleStableId, parentConnection.ParentDrainX, parentConnection.ParentDrainZ), ((int ScaleId, int DrainX, int DrainZ) _) => BuildParentPathCells(parentConnection));
	}

	private HashSet<(int X, int Z)> BuildParentPathCells(ParentStreamConnection parentConnection)
	{
		WatershedChunkStorage chunkStorage = watershedGeneration.chunkStorage;
		(int, int) drainChunkCoordinate = (parentConnection.ParentDrainX, parentConnection.ParentDrainZ);
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>();
		if (parentConnection.ParentScale == ChunkScale.Massive)
		{
			StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = chunkStorage.GetMassiveStreamSystem(drainChunkCoordinate);
			if (massiveStreamSystem != null)
			{
				foreach (MassiveChunkMapCoordinate orderedCoordinate in massiveStreamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
				{
					hashSet.Add((orderedCoordinate.X, orderedCoordinate.Z));
				}
			}
		}
		else
		{
			StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = chunkStorage.GetLargeStreamSystem(drainChunkCoordinate);
			if (largeStreamSystem != null)
			{
				foreach (LargeChunkMapCoordinate orderedCoordinate2 in largeStreamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
				{
					hashSet.Add((orderedCoordinate2.X, orderedCoordinate2.Z));
				}
			}
		}
		return hashSet;
	}

	private static int BranchDistanceToParent(int childX, int childZ, int divisor, HashSet<(int X, int Z)> parentCells)
	{
		for (int i = 0; i <= 3; i++)
		{
			for (int j = -i; j <= i; j++)
			{
				int num = i - Math.Abs(j);
				if (parentCells.Contains(((childX + j) / divisor, (childZ + num) / divisor)))
				{
					return i;
				}
				if (num != 0 && parentCells.Contains(((childX + j) / divisor, (childZ - num) / divisor)))
				{
					return i;
				}
			}
		}
		return 4;
	}

	private static bool ViolatesParentAvoidance(in ParentAvoidanceContext context, TCoordinate candidate, int streamIterationIndex)
	{
		if (!context.IsActive)
		{
			return false;
		}
		int num = BranchDistanceToParent(candidate.X, candidate.Z, context.DirectDivisor, context.DirectCells);
		if (num == 0)
		{
			if (context.FrontierHasLeftParent)
			{
				return true;
			}
		}
		else if (streamIterationIndex >= ProximityIterationLimit(num))
		{
			return true;
		}
		if (context.GrandCells != null)
		{
			int num2 = BranchDistanceToParent(candidate.X, candidate.Z, context.GrandDivisor, context.GrandCells);
			if (num2 <= 1)
			{
				return true;
			}
		}
		return false;
	}

	protected virtual float CalculateDirectionScalar(TCoordinate currentCoordinate, TCoordinate candidateCoordinate, TCoordinate drainCoordinate)
	{
		float num = drainCoordinate.X - currentCoordinate.X;
		float num2 = drainCoordinate.Z - currentCoordinate.Z;
		float num3 = (float)Math.Sqrt(num * num + num2 * num2);
		if (num3 <= 0.001f)
		{
			return 1f;
		}
		num /= num3;
		num2 /= num3;
		float num4 = candidateCoordinate.X - currentCoordinate.X;
		float num5 = candidateCoordinate.Z - currentCoordinate.Z;
		float num6 = (float)Math.Sqrt(num4 * num4 + num5 * num5);
		if (num6 <= 0.001f)
		{
			return 1f;
		}
		num4 /= num6;
		num5 /= num6;
		float value = num * num4 + num2 * num5;
		value = Math.Clamp(value, -1f, 1f);
		float num7 = (float)(Math.Acos(value) * 180.0 / Math.PI);
		if (num7 <= 90f)
		{
			return 1f;
		}
		float num8 = (num7 - 90f) / 90f;
		return 1f + (WatershedsConfigAccess.PATHING_AWAY_FROM_DRAIN_SCALAR - 1f) * num8;
	}

	protected virtual bool GetOrCacheDrainAreaLargeEnough(TCoordinate drainChunkCoordinate)
	{
		WatershedChunkStorage chunkStorage = watershedGeneration.chunkStorage;
		ChunkScale chunkScale = GetChunkScale();
		bool? cachedIsDrainAreaLargeEnough = chunkStorage.GetCachedIsDrainAreaLargeEnough((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z), chunkScale);
		if (cachedIsDrainAreaLargeEnough.HasValue)
		{
			return cachedIsDrainAreaLargeEnough.Value;
		}
		int num = CountDrainChunksInArea(drainChunkCoordinate);
		TChunk item = FindOrGenerateChunk(watershedGeneration, GetSlopeSampleStage(), drainChunkCoordinate, null).Item2;
		TPathingData orCreatePathingData = GetOrCreatePathingData(item);
		bool flag = num >= DrainAreaChunkThreshold;
		SetIsDrainAreaLargeEnough(orCreatePathingData, flag);
		chunkStorage.SetCachedIsDrainAreaLargeEnough((X: drainChunkCoordinate.X, Z: drainChunkCoordinate.Z), flag, chunkScale);
		return flag;
	}

	protected virtual int CountDrainChunksInArea(TCoordinate drainChunkCoordinate)
	{
		int dRAIN_AREA_RADIUS = WatershedsConfigAccess.DRAIN_AREA_RADIUS;
		int drainAreaChunkThreshold = DrainAreaChunkThreshold;
		WatershedGeneration watershedGeneration = this.watershedGeneration;
		WatershedChunkStorage chunkStorage = watershedGeneration.chunkStorage;
		ChunkScale chunkScale = GetChunkScale();
		int x = drainChunkCoordinate.X;
		int z = drainChunkCoordinate.Z;
		int num = 0;
		for (int i = -dRAIN_AREA_RADIUS; i <= dRAIN_AREA_RADIUS; i++)
		{
			int num2 = ((i < 0) ? (-i) : i);
			int num3 = dRAIN_AREA_RADIUS - num2;
			int item = x + i;
			for (int j = -num3; j <= num3; j++)
			{
				ChunkType cachedChunkType = chunkStorage.GetCachedChunkType((X: item, Z: z + j), chunkScale, watershedGeneration);
				if (cachedChunkType.IsDrainType() && ++num >= drainAreaChunkThreshold)
				{
					return num;
				}
			}
		}
		return num;
	}

	protected virtual double EvaluatePathWithLookahead(TCoordinate currentCoordinate, TCoordinate candidateCoordinate, TCoordinate drainCoordinate, TStreamSystem streamSystem, int streamIterationIndex, int currentDepth, HashSet<TCoordinate> visitedInPath)
	{
		(TCoordinate, int, int) key = (candidateCoordinate, currentDepth, streamIterationIndex);
		if (pathScoreCache.TryGetValue(key, out var value))
		{
			return value;
		}
		if (currentDepth >= WatershedsConfigAccess.PATHING_LOOKAHEAD_DEPTH || visitedInPath.Contains(candidateCoordinate))
		{
			return 0.0;
		}
		TChunk item = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), candidateCoordinate, null).Item2;
		if (item == null || !HasScoreData(item))
		{
			return 0.0;
		}
		double candidateScore = GetCandidateScore(item);
		float num = CalculateDirectionScalar(currentCoordinate, candidateCoordinate, drainCoordinate);
		double num2 = candidateScore * (double)num;
		if (currentDepth >= WatershedsConfigAccess.PATHING_LOOKAHEAD_DEPTH - 1 || WatershedsConfigAccess.PATHING_LOOKAHEAD_DEPTH == 0)
		{
			pathScoreCache.TryAdd(key, num2);
			return num2;
		}
		HashSet<TCoordinate> hashSet = new HashSet<TCoordinate>();
		foreach (TCoordinate item5 in visitedInPath)
		{
			hashSet.Add(item5);
		}
		hashSet.Add(candidateCoordinate);
		HashSet<TCoordinate> visitedIncludingCandidate = hashSet;
		ChunkNeighbours orCreateNeighborCache = GetOrCreateNeighborCache(candidateCoordinate, useCache: true);
		if (orCreateNeighborCache.isOutOfBounds || orCreateNeighborCache.validInflowNeighboursForIteration.IsEmpty)
		{
			pathScoreCache.TryAdd(key, num2);
			return num2;
		}
		int count = Math.Min(WatershedsConfigAccess.PATHING_LOOKAHEAD_BEAM_WIDTH, orCreateNeighborCache.validInflowNeighboursForIteration.Count);
		List<(TCoordinate, int, double)> list = (from neighbour in orCreateNeighborCache.validInflowNeighboursForIteration.Where(((TCoordinate Coordinate, int ValidBelowIteration) neighbour) => streamIterationIndex < neighbour.ValidBelowIteration && !visitedIncludingCandidate.Contains(neighbour.Coordinate)).Select(((TCoordinate Coordinate, int ValidBelowIteration) neighbour) =>
			{
				TChunk item3 = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), neighbour.Coordinate, null).Item2;
				double item4 = ((item3 == null) ? 0.0 : GetCandidateScore(item3));
				return (coordinate: neighbour.Coordinate, validBelowIteration: neighbour.ValidBelowIteration, magnitude: item4);
			})
			orderby neighbour.magnitude descending, neighbour.coordinate.X, neighbour.coordinate.Z
			select neighbour).Take(count).ToList();
		double num3 = 0.0;
		bool flag = false;
		foreach (var item6 in list)
		{
			TCoordinate item2 = item6.Item1;
			if (!WouldFoldStreamBackOntoItself(streamSystem, item2))
			{
				double num4 = EvaluatePathWithLookahead(candidateCoordinate, item2, drainCoordinate, streamSystem, streamIterationIndex, currentDepth + 1, visitedIncludingCandidate);
				num3 = (flag ? Math.Max(num3, num4) : num4);
				flag = true;
			}
		}
		double num5 = num2 + num3;
		pathScoreCache.TryAdd(key, num5);
		return num5;
	}

	protected virtual ChunkNeighbours GetOrCreateNeighborCache(TCoordinate chunkCoordinate, bool useCache)
	{
		if (useCache)
		{
			ChunkNeighbours cachedNeighbours = watershedGeneration.chunkStorage.GetCachedNeighbours<ChunkNeighbours>((X: chunkCoordinate.X, Z: chunkCoordinate.Z), GetChunkScale());
			if (cachedNeighbours != null)
			{
				return cachedNeighbours;
			}
		}
		bool isOutOfBounds = false;
		ChunkNeighbours chunkNeighbours = new ChunkNeighbours(chunkCoordinate);
		bool flag = true;
		flag &= TryLoadNeighbor(chunkNeighbours.North, out var neighbourChunk);
		flag &= TryLoadNeighbor(chunkNeighbours.East, out var neighbourChunk2);
		flag &= TryLoadNeighbor(chunkNeighbours.South, out var neighbourChunk3);
		if (!(flag & TryLoadNeighbor(chunkNeighbours.West, out var neighbourChunk4)))
		{
			throw new Exception($"Neighbour cache failed to create at X:{chunkCoordinate.X},Z:{chunkCoordinate.Z}");
		}
		if (isOutOfBounds)
		{
			return chunkNeighbours;
		}
		TChunk currentChunk = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), chunkCoordinate, null).Item2;
		chunkNeighbours.validInflowNeighboursForIteration = new ConcurrentBag<(TCoordinate, int)>();
		AddIfValidInflow(neighbourChunk, chunkNeighbours.North, 270);
		AddIfValidInflow(neighbourChunk2, chunkNeighbours.East, 0);
		AddIfValidInflow(neighbourChunk3, chunkNeighbours.South, 90);
		AddIfValidInflow(neighbourChunk4, chunkNeighbours.West, 180);
		if (useCache)
		{
			watershedGeneration.chunkStorage.SetCachedNeighbours((X: chunkCoordinate.X, Z: chunkCoordinate.Z), chunkNeighbours, GetChunkScale());
		}
		return chunkNeighbours;
		void AddIfValidInflow(TChunk adjacentChunk, TCoordinate neighbourCoordinate, int angleTowardsCurrentChunk)
		{
			if (IsValidFlow(adjacentChunk, currentChunk, angleTowardsCurrentChunk, out var validForIterationsBelowThis))
			{
				chunkNeighbours.validInflowNeighboursForIteration.Add((neighbourCoordinate, validForIterationsBelowThis));
			}
		}
		bool TryLoadNeighbor(TCoordinate coordinate, out TChunk reference)
		{
			FindOrGenerateChunkResult findOrGenerateChunkResult;
			(findOrGenerateChunkResult, reference) = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), coordinate, null);
			if (findOrGenerateChunkResult == FindOrGenerateChunkResult.OutOfBounds)
			{
				isOutOfBounds = true;
			}
			if ((uint)findOrGenerateChunkResult <= 1u || findOrGenerateChunkResult == FindOrGenerateChunkResult.OutOfBounds)
			{
				return true;
			}
			return false;
		}
	}

	protected virtual void PathMainStream(TPathingData streamPathingData, int streamIterationIndex)
	{
		TStreamSystem streamSystem = GetStreamSystem(streamPathingData);
		TCoordinate topOfMainStream = GetTopOfMainStream(streamSystem);
		TCoordinate drainCoordinate = GetDrainCoordinate(streamSystem);
		ChunkNeighbours orCreateNeighborCache = GetOrCreateNeighborCache(topOfMainStream, useCache: true);
		if (orCreateNeighborCache.isOutOfBounds || orCreateNeighborCache.validInflowNeighboursForIteration.IsEmpty)
		{
			return;
		}
		ParentAvoidanceContext context = BuildParentAvoidanceContext(streamSystem, topOfMainStream);
		bool flag = WatershedsConfigAccess.PATHING_LOOKAHEAD_DEPTH > 0;
		HashSet<TCoordinate> visitedInPath = (flag ? new HashSet<TCoordinate> { topOfMainStream } : null);
		TChunk val = null;
		double num = 0.0;
		foreach (var (val2, num2) in orCreateNeighborCache.validInflowNeighboursForIteration)
		{
			if (streamIterationIndex < num2 && !ViolatesParentAvoidance(in context, val2, streamIterationIndex) && !WouldFoldStreamBackOntoItself(streamSystem, val2))
			{
				TChunk item = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), val2, null).Item2;
				double num3 = (flag ? EvaluatePathWithLookahead(topOfMainStream, val2, drainCoordinate, streamSystem, streamIterationIndex, 0, visitedInPath) : (GetCandidateScore(item) * (double)CalculateDirectionScalar(topOfMainStream, val2, drainCoordinate)));
				if (val == null || num < num3)
				{
					val = item;
					num = num3;
				}
			}
		}
		if (val != null)
		{
			TCoordinate chunkCoordinate = GetChunkCoordinate(val);
			TPathingData orCreatePathingData = GetOrCreatePathingData(val);
			float heightRange = val.SlopeSampleData?.HeightRange ?? 0;
			double sectionFlow = GetSectionFlow(val);
			TStreamSection section = CreateStreamSection(chunkCoordinate, heightRange, sectionFlow);
			if (AddMainStreamChunkCoordinate(streamSystem, section))
			{
				TryAddStream(orCreatePathingData, streamIterationIndex, drainCoordinate);
				TryAddToFinalPath(orCreatePathingData, drainCoordinate);
			}
		}
	}

	private bool WouldFoldStreamBackOntoItself(TStreamSystem streamSystem, TCoordinate candidateCoordinate)
	{
		IChunkCoordinate chunkCoordinate = candidateCoordinate;
		int num = 0;
		if (MainStreamContains(streamSystem, candidateCoordinate))
		{
			num++;
		}
		if (MainStreamContains(streamSystem, (TCoordinate)chunkCoordinate.North()))
		{
			num++;
		}
		if (MainStreamContains(streamSystem, (TCoordinate)chunkCoordinate.East()))
		{
			num++;
		}
		if (MainStreamContains(streamSystem, (TCoordinate)chunkCoordinate.South()))
		{
			num++;
		}
		if (MainStreamContains(streamSystem, (TCoordinate)chunkCoordinate.West()))
		{
			num++;
		}
		return num >= 2;
	}

	public virtual void ProcessPathingWorkerThread(ConcurrentQueue<(int x, int z, int iteration)> processQueue, ConcurrentDictionary<(int, int), int> processedCoordinatesIterations, Func<int, int, int, TChunk, bool> iterateStream, Action<TPathingData, int> updateIterationIndex, Func<TPathingData, int> getIterationIndex, CancellationToken cancellationToken)
	{
		(int, int)[] cardinalOffsets = new (int, int)[4]
		{
			(1, 0),
			(-1, 0),
			(0, 1),
			(0, -1)
		};
		(int, int, int) current;
		while (!cancellationToken.IsCancellationRequested && TryDequeueWorkItem(processQueue, out current))
		{
			var (num, num2, num3) = current;
			if (num3 < 0 || !ShouldProcessIteration(processedCoordinatesIterations, num, num2, num3))
			{
				continue;
			}
			TCoordinate chunkCoordinate = ChunkCoordinateFactory<TCoordinate>.Create(num, num2);
			if (TryLoadChunk(chunkCoordinate, out var chunk))
			{
				TPathingData orCreatePathingData = GetOrCreatePathingData(chunk);
				if (getIterationIndex(orCreatePathingData) < num3 && iterateStream(num, num2, num3, chunk))
				{
					HandleSuccessfulIteration(chunk, num3, num, num2, getIterationIndex, updateIterationIndex, processQueue, cardinalOffsets);
				}
			}
		}
	}

	private TPathingData GetOrCreatePathingData(TChunk chunk)
	{
		TPathingData pathingData = GetPathingData(chunk);
		if (pathingData != null)
		{
			return pathingData;
		}
		SetPathingData(chunk, CreatePathingData());
		return GetPathingData(chunk);
	}

	private static bool TryDequeueWorkItem(ConcurrentQueue<(int x, int z, int iteration)> processQueue, out (int x, int z, int iteration) current)
	{
		if (processQueue.TryDequeue(out current))
		{
			return true;
		}
		if (processQueue.IsEmpty)
		{
			Thread.Yield();
		}
		current = default;
		return false;
	}

	private static bool ShouldProcessIteration(ConcurrentDictionary<(int, int), int> processedCoordinatesIterations, int x, int z, int iteration)
	{
		return processedCoordinatesIterations.AddOrUpdate((x, z), iteration, ((int, int) key, int oldValue) => Math.Max(oldValue, iteration)) == iteration;
	}

	private bool TryLoadChunk(TCoordinate chunkCoordinate, out TChunk chunk)
	{
		FindOrGenerateChunkResult findOrGenerateChunkResult;
		(findOrGenerateChunkResult, chunk) = FindOrGenerateChunk(watershedGeneration, GetPathingPrerequisiteStage(), chunkCoordinate, null);
		if ((uint)findOrGenerateChunkResult <= 1u)
		{
			return true;
		}
		return false;
	}

	private void HandleSuccessfulIteration(TChunk currentChunk, int currentIteration, int currentX, int currentZ, Func<TPathingData, int> getIterationIndex, Action<TPathingData, int> updateIterationIndex, ConcurrentQueue<(int x, int z, int iteration)> processQueue, (int x, int z)[] cardinalOffsets)
	{
		TPathingData pathingData = GetPathingData(currentChunk);
		do
		{
			int num = getIterationIndex(pathingData);
			if (num >= currentIteration)
			{
				break;
			}
			updateIterationIndex(pathingData, currentIteration);
		}
		while (getIterationIndex(pathingData) != currentIteration && getIterationIndex(pathingData) < currentIteration);
		if (currentIteration > 0)
		{
			for (int i = 0; i < cardinalOffsets.Length; i++)
			{
				var (num2, num3) = cardinalOffsets[i];
				processQueue.Enqueue((currentX + num2, currentZ + num3, currentIteration - 1));
			}
		}
	}
}
