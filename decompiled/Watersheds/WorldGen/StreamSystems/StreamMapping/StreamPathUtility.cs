using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public static class StreamPathUtility
{
	public static PixelMapCoordinate ApplyChunkPointWobble(PixelMapCoordinate baseCoordinate, IChunkCoordinate chunkCoordinate, int maxOffsetPixels)
	{
		int seed = chunkCoordinate.X * 31 + chunkCoordinate.Z;
		Random random = new Random(seed);
		double num = random.NextDouble() * 2.0 * Math.PI;
		double num2 = random.NextDouble() * (double)maxOffsetPixels;
		float num3 = (float)(Math.Cos(num) * num2);
		float num4 = (float)(Math.Sin(num) * num2);
		return new PixelMapCoordinate(baseCoordinate.X + num3, baseCoordinate.Z + num4);
	}

	private static TCoordinate OffsetCoordinate<TCoordinate>(TCoordinate coordinate, int offsetX, int offsetZ) where TCoordinate : IChunkCoordinate
	{
		if (!(coordinate is SmallChunkMapCoordinate smallChunkMapCoordinate))
		{
			if (!(coordinate is LargeChunkMapCoordinate largeChunkMapCoordinate))
			{
				if (coordinate is MassiveChunkMapCoordinate massiveChunkMapCoordinate)
				{
					return (TCoordinate)(object)new MassiveChunkMapCoordinate(massiveChunkMapCoordinate.X + offsetX, massiveChunkMapCoordinate.Z + offsetZ);
				}
				throw new NotSupportedException($"Coordinate type {typeof(TCoordinate)} not supported");
			}
			return (TCoordinate)(object)new LargeChunkMapCoordinate(largeChunkMapCoordinate.X + offsetX, largeChunkMapCoordinate.Z + offsetZ);
		}
		return (TCoordinate)(object)new SmallChunkMapCoordinate(smallChunkMapCoordinate.X + offsetX, smallChunkMapCoordinate.Z + offsetZ);
	}

	public static StreamChunkSection<TCoordinate>[] OrderChunkSections<TCoordinate>(TCoordinate startCoordinate, ConcurrentHashSet<StreamChunkSection<TCoordinate>> streamChunkCoordinates) where TCoordinate : IChunkCoordinate
	{
		Dictionary<TCoordinate, StreamChunkSection<TCoordinate>> dictionary = new Dictionary<TCoordinate, StreamChunkSection<TCoordinate>>();
		foreach (StreamChunkSection<TCoordinate> streamChunkCoordinate in streamChunkCoordinates)
		{
			if (!dictionary.ContainsKey(streamChunkCoordinate.worldChunkCoordinate))
			{
				dictionary[streamChunkCoordinate.worldChunkCoordinate] = streamChunkCoordinate;
			}
		}
		if (!dictionary.TryGetValue(startCoordinate, out var value))
		{
			return Array.Empty<StreamChunkSection<TCoordinate>>();
		}
		int num = 1;
		List<StreamChunkSection<TCoordinate>> list = new List<StreamChunkSection<TCoordinate>>(num);
		CollectionsMarshal.SetCount(list, num);
		CollectionsMarshal.AsSpan(list)[0] = value;
		List<StreamChunkSection<TCoordinate>> list2 = list;
		HashSet<TCoordinate> hashSet = new HashSet<TCoordinate> { startCoordinate };
		TCoordinate coordinate = startCoordinate;
		bool flag;
		do
		{
			flag = false;
			TCoordinate[] array = new TCoordinate[4]
			{
				OffsetCoordinate(coordinate, 1, 0),
				OffsetCoordinate(coordinate, -1, 0),
				OffsetCoordinate(coordinate, 0, 1),
				OffsetCoordinate(coordinate, 0, -1)
			};
			TCoordinate[] array2 = array;
			foreach (TCoordinate val in array2)
			{
				if (!hashSet.Contains(val) && dictionary.TryGetValue(val, out var value2))
				{
					list2.Add(value2);
					hashSet.Add(val);
					coordinate = val;
					flag = true;
					break;
				}
			}
		}
		while (flag);
		return list2.ToArray();
	}

	public static StreamChunkSection<TCoordinate>[] TransformToChunkPoints<TCoordinate>(StreamChunkSection<TCoordinate>[] orderedSections, WorldMapCoordinate? lowestPointWorldCoordinate, Func<TCoordinate, PixelMapCoordinate> worldChunkToStreamMapCoordinate, Func<WorldMapCoordinate, PixelMapCoordinate?> worldToPixelCoordinate, int blockColumnsPerPixel = 1) where TCoordinate : IChunkCoordinate
	{
		if (orderedSections.Length == 0)
		{
			return Array.Empty<StreamChunkSection<TCoordinate>>();
		}
		int maxWobblePixels = orderedSections[0].worldChunkCoordinate.Scale switch
		{
			ChunkScale.Small => 32, 
			ChunkScale.Large => 64, 
			ChunkScale.Massive => 128, 
			_ => 64, 
		} / 3 / blockColumnsPerPixel;
		PixelMapCoordinate? pixelMapCoordinate = (lowestPointWorldCoordinate.HasValue ? worldToPixelCoordinate(lowestPointWorldCoordinate.Value) : ((PixelMapCoordinate?)null));
		List<StreamChunkSection<TCoordinate>> list;
		if (pixelMapCoordinate.HasValue)
		{
			list = orderedSections.Skip(2).Select((StreamChunkSection<TCoordinate> s) =>
			{
				PixelMapCoordinate baseCoordinate = worldChunkToStreamMapCoordinate(s.worldChunkCoordinate);
				PixelMapCoordinate value = ApplyChunkPointWobble(baseCoordinate, s.worldChunkCoordinate, maxWobblePixels);
				return new StreamChunkSection<TCoordinate>(s.worldChunkCoordinate, s.heightRange, s.flow, value);
			}).ToList();
			StreamChunkSection<TCoordinate> item = new StreamChunkSection<TCoordinate>(orderedSections[0].worldChunkCoordinate, orderedSections[0].heightRange, orderedSections[0].flow, pixelMapCoordinate.Value);
			list.Insert(0, item);
		}
		else
		{
			list = new List<StreamChunkSection<TCoordinate>>();
			for (int num = 0; num < orderedSections.Length; num++)
			{
				StreamChunkSection<TCoordinate> streamChunkSection = orderedSections[num];
				PixelMapCoordinate pixelMapCoordinate2 = worldChunkToStreamMapCoordinate(streamChunkSection.worldChunkCoordinate);
				list.Add(new StreamChunkSection<TCoordinate>(streamMapCoordinate: (num != 0) ? ApplyChunkPointWobble(pixelMapCoordinate2, streamChunkSection.worldChunkCoordinate, maxWobblePixels) : pixelMapCoordinate2, worldChunkCoordinate: streamChunkSection.worldChunkCoordinate, heightRange: streamChunkSection.heightRange, flow: streamChunkSection.flow));
			}
		}
		return list.ToArray();
	}

	public static PixelMapCoordinate ChunkSectionToStreamMapPixelCoordinate(SmallStreamCoordinateTransformer coordinateTransformer, StreamChunkSection<SmallChunkMapCoordinate> streamMapChunkSection)
	{
		return coordinateTransformer.WorldChunkToStreamMapCoordinate(streamMapChunkSection.worldChunkCoordinate);
	}
}
