using System;
using System.Collections.Generic;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.MainStreamValidationStages;

public static class MassiveBufferZoneScan
{
	public static MassiveChunkMapCoordinate? FindBufferingMassiveStream(WatershedChunkStorage chunkStorage, MassiveChunkMapCoordinate parentMassive, MassiveChunkMapCoordinate? excludedDrain = null)
	{
		int sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS = WatershedsConfigAccess.STREAM_GENERATION_BUFFER_BETWEEN_STREAMS;
		HashSet<MassiveChunkMapCoordinate> hashSet = new HashSet<MassiveChunkMapCoordinate>();
		for (int i = -1; i < InfluenceGeometry.DiamondOffsets.Length; i++)
		{
			int item;
			int item2;
			if (i >= 0)
			{
				int num = parentMassive.X + InfluenceGeometry.DiamondOffsets[i].Dx;
				int num2 = parentMassive.Z + InfluenceGeometry.DiamondOffsets[i].Dz;
				item = num2;
				item2 = num;
			}
			else
			{
				int x = parentMassive.X;
				int num2 = parentMassive.Z;
				item = num2;
				item2 = x;
			}
			ConcurrentHashSet<MassiveChunkMapCoordinate> concurrentHashSet = chunkStorage.GetMassive((X: item2, Z: item))?.MassiveMainStreamPathingData?.PotentialFinalMainStreamPath?.Value;
			if (concurrentHashSet == null)
			{
				continue;
			}
			foreach (MassiveChunkMapCoordinate item3 in concurrentHashSet)
			{
				if (!hashSet.Add(item3) || (excludedDrain.HasValue && item3.X == excludedDrain.Value.X && item3.Z == excludedDrain.Value.Z))
				{
					continue;
				}
				StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = chunkStorage.GetMassiveStreamSystem(item3);
				if (massiveStreamSystem == null || massiveStreamSystem.Validation.Status != StreamSystem<MassiveChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
				{
					continue;
				}
				foreach (MassiveChunkMapCoordinate orderedCoordinate in massiveStreamSystem.MainStreamChunkCoordinatesContainer.GetOrderedCoordinates())
				{
					int num3 = Math.Abs(orderedCoordinate.X - parentMassive.X) + Math.Abs(orderedCoordinate.Z - parentMassive.Z);
					if (num3 <= sTREAM_GENERATION_BUFFER_BETWEEN_STREAMS)
					{
						return item3;
					}
				}
			}
		}
		return null;
	}
}
