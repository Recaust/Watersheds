using System;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public static class CrossScaleStreamDrains
{
	public static bool MassiveBranchingAvailable
	{
		get
		{
			if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
			{
				return !WorkUnitDefinitions.Layout(ChunkScale.Massive).IsEmpty;
			}
			return false;
		}
	}

	public static ChunkType GetEffectiveType(ChunkType rawType, int chunkX, int chunkZ, ChunkScale scale, WatershedChunkStorage storage)
	{
		if (rawType != ChunkType.LAND)
		{
			return rawType;
		}
		if (!GetStreamDrainInfo(chunkX, chunkZ, scale, storage).HasValue)
		{
			return rawType;
		}
		return ChunkType.STREAM_DRAIN;
	}

	public static StreamDrainInfo? GetStreamDrainInfo(int chunkX, int chunkZ, ChunkScale scale, WatershedChunkStorage storage)
	{
		if (storage == null || scale == ChunkScale.Massive)
		{
			return null;
		}
		if (storage.TryGetCachedStreamDrainInfo((X: chunkX, Z: chunkZ), scale, out var info))
		{
			return info;
		}
		bool flag = true;
		StreamDrainInfo? streamDrainInfo = null;
		if (scale == ChunkScale.Small)
		{
			int num = ChunkScale.Large.BlockSize() / ChunkScale.Small.BlockSize();
			streamDrainInfo = FindLargeParentAt(chunkX / num, chunkZ / num, scale, chunkX, chunkZ, storage, out var settled);
			flag &= settled;
		}
		if (!streamDrainInfo.HasValue && MassiveBranchingAvailable)
		{
			int num2 = ChunkScale.Massive.BlockSize() / scale.BlockSize();
			streamDrainInfo = FindMassiveParentAt(chunkX / num2, chunkZ / num2, scale, chunkX, chunkZ, storage, out var settled2);
			flag &= settled2;
		}
		if (flag)
		{
			storage.SetCachedStreamDrainInfo((X: chunkX, Z: chunkZ), scale, streamDrainInfo);
		}
		return streamDrainInfo;
	}

	public static float ParentBedWidthAtConnection(in StreamDrainInfo info)
	{
		float num = UpstreamCurvePointBlocks(in info) / 32f;
		float num2 = Math.Max(1, WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH);
		float num3 = num / num2;
		StreamType type = EffectiveStreamTypeFor(info.ParentDrain.X, info.ParentDrain.Z, info.ParentScale);
		float num4 = WatershedsConfigAccess.STREAM_MINIMUM_BED_WIDTH(type);
		float num5 = WatershedsConfigAccess.STREAM_BED_WIDTH_AT_ANCHOR(type);
		return Math.Max(num4, num4 + (num5 - num4) * num3);
	}

	public static int MaxChildStreamLength(in StreamDrainInfo info, ChunkScale childScale)
	{
		int val = (int)(UpstreamCurvePointBlocks(in info) / (float)childScale.BlockSize());
		return Math.Min(val, WatershedsConfigAccess.MAX_STREAM_LENGTH);
	}

	private static float UpstreamCurvePointBlocks(in StreamDrainInfo info)
	{
		int num = Math.Max(0, info.ParentCurvePointCount - 1 - info.ConnectionCurvePointIndex);
		return (float)num * WatershedsConfigAccess.CURVE_POINT_SPACING;
	}

	private static StreamType EffectiveStreamTypeFor(int drainX, int drainZ, ChunkScale scale)
	{
		WatershedChunkStorage watershedChunkStorage = WatershedsMod.Instance?.watershedGeneration?.chunkStorage;
		int drainX2 = drainX;
		int drainZ2 = drainZ;
		if (watershedChunkStorage != null)
		{
			(drainX2, drainZ2) = watershedChunkStorage.ResolveStreamTypeSourceDrain(drainX, drainZ, scale);
		}
		if (!WatershedsConfigAccess.IsMeanderingEnabled(drainX2, drainZ2))
		{
			return StreamType.Straight;
		}
		if (!WatershedsConfigAccess.IsBraidedStreamEnabled(drainX2, drainZ2))
		{
			return StreamType.Meandering;
		}
		return StreamType.Braided;
	}

	private static int FinalPrepWorkUnit(ChunkScale parentScale)
	{
		return parentScale switch
		{
			ChunkScale.Large => WorkUnitDefinitions.LARGE_FINAL_PREPARATION, 
			ChunkScale.Massive => WorkUnitDefinitions.MASSIVE_FINAL_PREPARATION, 
			_ => throw new ArgumentOutOfRangeException("parentScale", parentScale, "Only Large and Massive can parent branches"), 
		};
	}

	private static StreamDrainInfo? FindMassiveParentAt(int parentX, int parentZ, ChunkScale childScale, int childX, int childZ, WatershedChunkStorage storage, out bool settled)
	{
		MassiveWatershedChunk massive = storage.GetMassive((X: parentX, Z: parentZ));
		settled = massive != null && massive.CompletedWorkUnit >= FinalPrepWorkUnit(ChunkScale.Massive);
		if (massive == null)
		{
			return null;
		}
		ConcurrentHashSet<MassiveChunkMapCoordinate> concurrentHashSet = massive.MassiveMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
		if (concurrentHashSet == null)
		{
			return null;
		}
		StreamDrainInfo? best = null;
		foreach (MassiveChunkMapCoordinate item in concurrentHashSet)
		{
			StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = storage.GetMassiveStreamSystem(item);
			if (massiveStreamSystem != null && massiveStreamSystem.Validation.Status == StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
			{
				MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = storage.GetCachedMassiveStreamMapAsync((X: item.X, Z: item.Z)).Result?.MainStreamOfStreamSystem;
				int value;
				if (mainStreamMap?.CurvePoints == null)
				{
					settled = false;
				}
				else if (mainStreamMap.GetFinalCourseChildDrainCells(childScale).TryGetValue((childX, childZ), out value))
				{
					TryTakeBestCandidate(ref best, ChunkScale.Massive, (X: item.X, Z: item.Z), value, mainStreamMap.CurvePoints.Length);
				}
			}
		}
		return best;
	}

	private static StreamDrainInfo? FindLargeParentAt(int parentX, int parentZ, ChunkScale childScale, int childX, int childZ, WatershedChunkStorage storage, out bool settled)
	{
		LargeWatershedChunk large = storage.GetLarge((X: parentX, Z: parentZ));
		settled = large != null && large.CompletedWorkUnit >= FinalPrepWorkUnit(ChunkScale.Large);
		if (large == null)
		{
			return null;
		}
		ConcurrentHashSet<LargeChunkMapCoordinate> concurrentHashSet = large.LargeMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
		if (concurrentHashSet == null)
		{
			return null;
		}
		StreamDrainInfo? best = null;
		foreach (LargeChunkMapCoordinate item in concurrentHashSet)
		{
			StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = storage.GetLargeStreamSystem(item);
			if (largeStreamSystem != null && largeStreamSystem.Validation.Status == StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
			{
				MainStreamMap<LargeChunkMapCoordinate> mainStreamMap = storage.GetCachedLargeStreamMapAsync((X: item.X, Z: item.Z)).Result?.MainStreamOfStreamSystem;
				int value;
				if (mainStreamMap?.CurvePoints == null)
				{
					settled = false;
				}
				else if (mainStreamMap.GetFinalCourseChildDrainCells(childScale).TryGetValue((childX, childZ), out value))
				{
					TryTakeBestCandidate(ref best, ChunkScale.Large, (X: item.X, Z: item.Z), value, mainStreamMap.CurvePoints.Length);
				}
			}
		}
		return best;
	}

	private static void TryTakeBestCandidate(ref StreamDrainInfo? best, ChunkScale parentScale, (int X, int Z) drain, int connectionCurvePointIndex, int parentCurvePointCount)
	{
		if (best.HasValue)
		{
			var (num, num2) = best.Value.ParentDrain;
			if (drain.X > num || (drain.X == num && drain.Z >= num2))
			{
				return;
			}
		}
		best = new StreamDrainInfo(parentScale, drain, connectionCurvePointIndex, parentCurvePointCount);
	}
}
