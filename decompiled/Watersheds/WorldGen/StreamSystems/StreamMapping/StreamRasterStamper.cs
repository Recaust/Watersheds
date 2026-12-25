using System;
using System.Collections.Generic;
using System.Numerics;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

internal static class StreamRasterStamper
{
	internal readonly record struct SectionBounds(int MinX, int MinY, int MaxX, int MaxY)
	{
		public bool IntersectsWindow(StreamLayerCalc.StampWindow w)
		{
			if (MaxX >= w.X0 && MinX <= w.X0 + w.Width && MaxY >= w.Y0)
			{
				return MinY <= w.Y0 + w.Height;
			}
			return false;
		}
	}

	public static void StampAllPaths<TCoordinate>(StreamMapBase<TCoordinate> map, List<(Vector2[] path, float opacity, ushort pathIndex)> pathsToRender, int numberOfWidthChangeSections, StreamLayerCalc.StampWindow window, SectionBounds[][] sectionBounds, Dictionary<ushort, StreamLayerCalc.ConsolidatedBrush> brushCache, ushort[] winnerKeyPixels, ushort[] proximityPixels, ushort[] positionRatioPixels, ushort[] pathIndexPixels) where TCoordinate : IChunkCoordinate
	{
		for (int i = 0; i < pathsToRender.Count; i++)
		{
			(Vector2[] path, float opacity, ushort pathIndex) tuple = pathsToRender[i];
			Vector2[] item = tuple.path;
			float item2 = tuple.opacity;
			ushort item3 = tuple.pathIndex;
			SectionBounds[] array = ((sectionBounds != null) ? sectionBounds[i] : null);
			for (int j = 0; j < numberOfWidthChangeSections; j++)
			{
				if (array == null || array[j].IntersectsWindow(window))
				{
					StreamMapBase<TCoordinate>.WidthChangeSection widthChangeSection = map.GetWidthChangeSection(item.Length, j, numberOfWidthChangeSections);
					float value = ((map.ChunkPointCount > 0) ? (widthChangeSection.DistanceFromSourceInChunks / (float)map.ChunkPointCount) : 0f);
					ushort num = (ushort)(Math.Clamp(value, 0f, 1f) * 65535f);
					float u = (float)(int)num / 65535f;
					StreamMapBase<TCoordinate>.SectionWidths widths = map.ComputeSectionWidths(u);
					bool isSourceEndSection = j == numberOfWidthChangeSections - 1;
					if (!brushCache.TryGetValue(num, out var value2))
					{
						value2 = (brushCache[num] = StreamMapBase<TCoordinate>.BuildConsolidatedBrush(widths, isSourceEndSection));
					}
					StreamLayerCalc.StampConsolidatedSection(item, widthChangeSection.StartIndex, widthChangeSection.Length, window, value2, num, item2, item3, winnerKeyPixels, proximityPixels, positionRatioPixels, pathIndexPixels);
				}
			}
		}
	}
}
