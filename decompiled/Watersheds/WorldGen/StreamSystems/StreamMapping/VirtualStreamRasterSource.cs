using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

internal sealed class VirtualStreamRasterSource<TCoordinate> : IDisposable where TCoordinate : IChunkCoordinate
{
	public enum Plane
	{
		Proximity,
		PositionRatio,
		PathIndex
	}

	private sealed class MaterializedTile
	{
		public readonly ushort[] Proximity;

		public readonly ushort[] PositionRatio;

		public readonly ushort[] PathIndex;

		public readonly int TileWidth;

		public MaterializedTile(ushort[] proximity, ushort[] positionRatio, ushort[] pathIndex, int tileWidth)
		{
			Proximity = proximity;
			PositionRatio = positionRatio;
			PathIndex = pathIndex;
			TileWidth = tileWidth;
		}
	}

	public sealed class VirtualStreamMapLayer : IStreamMapLayer, IDisposable
	{
		private readonly VirtualStreamRasterSource<TCoordinate> source;

		private readonly Plane plane;

		public int Width => source.width;

		public int Height => source.height;

		public VirtualStreamMapLayer(VirtualStreamRasterSource<TCoordinate> source, Plane plane)
		{
			this.source = source;
			this.plane = plane;
		}

		public float SamplePoint(int x, int y)
		{
			return source.SamplePoint(x, y, plane);
		}

		public float SamplePointBilinear(float x, float y)
		{
			return source.SamplePointBilinear(x, y, plane);
		}

		public void TrimDecompressedChunks()
		{
			source.TrimAllTiles();
		}

		public void Dispose()
		{
		}
	}

	private const int TileSize = 256;

	private readonly StreamMapBase<TCoordinate> map;

	private readonly List<(Vector2[] path, float opacity, ushort pathIndex)> pathsToRender;

	private readonly int numberOfWidthChangeSections;

	private readonly int width;

	private readonly int height;

	private readonly int numChunksX;

	private readonly int numChunksY;

	private readonly int totalTiles;

	private readonly bool hasPathIndexPlane;

	private readonly StreamRasterStamper.SectionBounds[][] sectionBounds;

	private readonly int[] tileEmpty;

	private readonly MaterializedTile[] slots;

	private readonly object[] tileLocks;

	private volatile bool disposed;

	public int Width => width;

	public int Height => height;

	public bool HasPathIndexPlane => hasPathIndexPlane;

	public VirtualStreamRasterSource(StreamMapBase<TCoordinate> map)
	{
		this.map = map;
		width = map.WidthPixels;
		height = map.HeightPixels;
		numberOfWidthChangeSections = map.ChunkPointCount * 8;
		hasPathIndexPlane = (map.HistoricalCurvePoints?.Count ?? 0) > 0;
		pathsToRender = map.BuildPathsToRender();
		numChunksX = (width + 256 - 1) / 256;
		numChunksY = (height + 256 - 1) / 256;
		totalTiles = numChunksX * numChunksY;
		tileEmpty = new int[totalTiles];
		slots = new MaterializedTile[totalTiles];
		tileLocks = new object[totalTiles];
		for (int i = 0; i < totalTiles; i++)
		{
			tileLocks[i] = new object();
		}
		sectionBounds = BuildSectionBounds();
		BuildEmptyMask();
	}

	public IStreamMapLayer CreateFacade(Plane plane)
	{
		return new VirtualStreamMapLayer(this, plane);
	}

	private StreamRasterStamper.SectionBounds[][] BuildSectionBounds()
	{
		StreamRasterStamper.SectionBounds[][] array = new StreamRasterStamper.SectionBounds[pathsToRender.Count][];
		for (int i = 0; i < pathsToRender.Count; i++)
		{
			Vector2[] item = pathsToRender[i].path;
			StreamRasterStamper.SectionBounds[] array2 = new StreamRasterStamper.SectionBounds[numberOfWidthChangeSections];
			for (int j = 0; j < numberOfWidthChangeSections; j++)
			{
				StreamMapBase<TCoordinate>.WidthChangeSection widthChangeSection = map.GetWidthChangeSection(item.Length, j, numberOfWidthChangeSections);
				float value = ((map.ChunkPointCount > 0) ? (widthChangeSection.DistanceFromSourceInChunks / (float)map.ChunkPointCount) : 0f);
				ushort num = (ushort)(Math.Clamp(value, 0f, 1f) * 65535f);
				float u = (float)(int)num / 65535f;
				int num2 = (int)MathF.Ceiling(map.ComputeSectionWidths(u).UnionRadius) + 1;
				float num3 = float.MaxValue;
				float num4 = float.MaxValue;
				float num5 = float.MinValue;
				float num6 = float.MinValue;
				int num7 = widthChangeSection.StartIndex + widthChangeSection.Length;
				for (int k = widthChangeSection.StartIndex; k < num7; k++)
				{
					Vector2 vector = item[k];
					if (vector.X < num3)
					{
						num3 = vector.X;
					}
					if (vector.X > num5)
					{
						num5 = vector.X;
					}
					if (vector.Y < num4)
					{
						num4 = vector.Y;
					}
					if (vector.Y > num6)
					{
						num6 = vector.Y;
					}
				}
				if (num3 > num5)
				{
					array2[j] = new StreamRasterStamper.SectionBounds(1, 1, 0, 0);
				}
				else
				{
					array2[j] = new StreamRasterStamper.SectionBounds((int)MathF.Floor(num3) - num2, (int)MathF.Floor(num4) - num2, (int)MathF.Ceiling(num5) + num2, (int)MathF.Ceiling(num6) + num2);
				}
			}
			array[i] = array2;
		}
		return array;
	}

	private void BuildEmptyMask()
	{
		for (int i = 0; i < totalTiles; i++)
		{
			tileEmpty[i] = 1;
		}
		StreamRasterStamper.SectionBounds[][] array = this.sectionBounds;
		foreach (StreamRasterStamper.SectionBounds[] array2 in array)
		{
			StreamRasterStamper.SectionBounds[] array3 = array2;
			for (int k = 0; k < array3.Length; k++)
			{
				StreamRasterStamper.SectionBounds sectionBounds = array3[k];
				if (sectionBounds.MaxX < sectionBounds.MinX)
				{
					continue;
				}
				int num = Math.Max(0, sectionBounds.MinX / 256);
				int num2 = Math.Min(numChunksX - 1, sectionBounds.MaxX / 256);
				int num3 = Math.Max(0, sectionBounds.MinY / 256);
				int num4 = Math.Min(numChunksY - 1, sectionBounds.MaxY / 256);
				for (int l = num3; l <= num4; l++)
				{
					for (int m = num; m <= num2; m++)
					{
						tileEmpty[l * numChunksX + m] = 0;
					}
				}
			}
		}
	}

	private MaterializedTile GetTile(int tileIndex)
	{
		if (Volatile.Read(in tileEmpty[tileIndex]) != 0)
		{
			return null;
		}
		MaterializedTile materializedTile = Volatile.Read(in slots[tileIndex]);
		if (materializedTile != null)
		{
			return materializedTile;
		}
		lock (tileLocks[tileIndex])
		{
			if (Volatile.Read(in tileEmpty[tileIndex]) != 0)
			{
				return null;
			}
			materializedTile = Volatile.Read(in slots[tileIndex]);
			if (materializedTile != null)
			{
				return materializedTile;
			}
			MaterializedTile materializedTile2 = Materialize(tileIndex);
			if (materializedTile2 == null)
			{
				Volatile.Write(ref tileEmpty[tileIndex], 1);
				return null;
			}
			Volatile.Write(ref slots[tileIndex], materializedTile2);
			return materializedTile2;
		}
	}

	private MaterializedTile Materialize(int tileIndex)
	{
		int num = tileIndex % numChunksX;
		int num2 = tileIndex / numChunksX;
		int num3 = num * 256;
		int num4 = num2 * 256;
		int num5 = Math.Min(256, width - num3);
		int num6 = Math.Min(256, height - num4);
		int num7 = num5 * num6;
		ushort[] array = ArrayPool<ushort>.Shared.Rent(num7);
		ushort[] array2 = ArrayPool<ushort>.Shared.Rent(num7);
		ushort[] array3 = ArrayPool<ushort>.Shared.Rent(num7);
		ushort[] array4 = (hasPathIndexPlane ? ArrayPool<ushort>.Shared.Rent(num7) : null);
		Array.Clear(array, 0, num7);
		Array.Clear(array2, 0, num7);
		Array.Clear(array3, 0, num7);
		if (array4 != null)
		{
			Array.Clear(array4, 0, num7);
		}
		StreamLayerCalc.StampWindow window = new StreamLayerCalc.StampWindow(num3, num4, num5, num6, num5);
		Dictionary<ushort, StreamLayerCalc.ConsolidatedBrush> brushCache = new Dictionary<ushort, StreamLayerCalc.ConsolidatedBrush>();
		StreamRasterStamper.StampAllPaths(map, pathsToRender, numberOfWidthChangeSections, window, sectionBounds, brushCache, array, array2, array3, array4);
		bool flag = false;
		for (int i = 0; i < num7; i++)
		{
			if (array[i] != 0)
			{
				flag = true;
				break;
			}
		}
		ArrayPool<ushort>.Shared.Return(array);
		if (!flag)
		{
			ArrayPool<ushort>.Shared.Return(array2);
			ArrayPool<ushort>.Shared.Return(array3);
			if (array4 != null)
			{
				ArrayPool<ushort>.Shared.Return(array4);
			}
			return null;
		}
		return new MaterializedTile(array2, array3, array4, num5);
	}

	private float SamplePoint(int x, int y, Plane plane)
	{
		if (x < 0 || x >= width || y < 0 || y >= height)
		{
			throw new ArgumentException("Coordinates out of bounds");
		}
		int num = x / 256;
		int num2 = y / 256;
		int tileIndex = num2 * numChunksX + num;
		MaterializedTile tile = GetTile(tileIndex);
		if (tile == null)
		{
			return 0f;
		}
		ushort[] array = plane switch
		{
			Plane.Proximity => tile.Proximity, 
			Plane.PositionRatio => tile.PositionRatio, 
			Plane.PathIndex => tile.PathIndex, 
			_ => null, 
		};
		if (array == null)
		{
			return 0f;
		}
		int num3 = x % 256;
		int num4 = y % 256;
		return (float)(int)array[num4 * tile.TileWidth + num3] / 65535f;
	}

	private float SamplePointBilinear(float x, float y, Plane plane)
	{
		if (x < 0f)
		{
			x = 0f;
		}
		if (y < 0f)
		{
			y = 0f;
		}
		if (x >= (float)(width - 1))
		{
			x = (float)width - 1.001f;
		}
		if (y >= (float)(height - 1))
		{
			y = (float)height - 1.001f;
		}
		int num = (int)x;
		int num2 = (int)y;
		int num3 = num + 1;
		int num4 = num2 + 1;
		if (num3 >= width)
		{
			num3 = width - 1;
		}
		if (num4 >= height)
		{
			num4 = height - 1;
		}
		float num5 = x - (float)num;
		float num6 = y - (float)num2;
		float num7 = SamplePoint(num, num2, plane);
		float num8 = SamplePoint(num3, num2, plane);
		float num9 = SamplePoint(num, num4, plane);
		float num10 = SamplePoint(num3, num4, plane);
		float num11 = num7 * (1f - num5) + num8 * num5;
		float num12 = num9 * (1f - num5) + num10 * num5;
		return num11 * (1f - num6) + num12 * num6;
	}

	public void TrimAllTiles()
	{
		for (int i = 0; i < totalTiles; i++)
		{
			lock (tileLocks[i])
			{
				MaterializedTile materializedTile = slots[i];
				if (materializedTile != null)
				{
					slots[i] = null;
					ArrayPool<ushort>.Shared.Return(materializedTile.Proximity);
					ArrayPool<ushort>.Shared.Return(materializedTile.PositionRatio);
					if (materializedTile.PathIndex != null)
					{
						ArrayPool<ushort>.Shared.Return(materializedTile.PathIndex);
					}
				}
			}
		}
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			for (int i = 0; i < totalTiles; i++)
			{
				slots[i] = null;
			}
		}
	}
}
