using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

internal sealed class VirtualMouthFadeSource : IDisposable
{
	public sealed class VirtualMouthFadeLayer : IStreamMapLayer, IDisposable
	{
		private readonly VirtualMouthFadeSource source;

		public int Width => source.width;

		public int Height => source.height;

		public VirtualMouthFadeLayer(VirtualMouthFadeSource source)
		{
			this.source = source;
		}

		public float SamplePoint(int x, int y)
		{
			return source.SamplePoint(x, y);
		}

		public float SamplePointBilinear(float x, float y)
		{
			return source.SamplePointBilinear(x, y);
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

	private readonly int width;

	private readonly int height;

	private readonly int numChunksX;

	private readonly int numChunksY;

	private readonly int totalTiles;

	private readonly int radiusPixels;

	private readonly float[,] circlePattern;

	private readonly Vector2[] circleCenters;

	private readonly int[] tileEmpty;

	private readonly ushort[][] slots;

	private readonly object[] tileLocks;

	private volatile bool disposed;

	public int Width => width;

	public int Height => height;

	public VirtualMouthFadeSource(int width, int height, int radiusPixels, float[,] circlePattern, IReadOnlyList<Vector2> circleCenters)
	{
		this.width = width;
		this.height = height;
		this.radiusPixels = radiusPixels;
		this.circlePattern = circlePattern;
		this.circleCenters = circleCenters.ToArray();
		numChunksX = (width + 256 - 1) / 256;
		numChunksY = (height + 256 - 1) / 256;
		totalTiles = numChunksX * numChunksY;
		tileEmpty = new int[totalTiles];
		slots = new ushort[totalTiles][];
		tileLocks = new object[totalTiles];
		for (int i = 0; i < totalTiles; i++)
		{
			tileLocks[i] = new object();
		}
		BuildEmptyMask();
	}

	public IStreamMapLayer CreateFacade()
	{
		return new VirtualMouthFadeLayer(this);
	}

	private void BuildEmptyMask()
	{
		for (int i = 0; i < totalTiles; i++)
		{
			tileEmpty[i] = 1;
		}
		Vector2[] array = circleCenters;
		for (int j = 0; j < array.Length; j++)
		{
			Vector2 vector = array[j];
			int num = (int)(vector.X - (float)radiusPixels);
			int num2 = (int)(vector.Y - (float)radiusPixels);
			int num3 = (int)(vector.X + (float)radiusPixels);
			int num4 = (int)(vector.Y + (float)radiusPixels);
			int num5 = Math.Max(0, num / 256);
			int num6 = Math.Min(numChunksX - 1, num3 / 256);
			int num7 = Math.Max(0, num2 / 256);
			int num8 = Math.Min(numChunksY - 1, num4 / 256);
			for (int k = num7; k <= num8; k++)
			{
				for (int l = num5; l <= num6; l++)
				{
					tileEmpty[k * numChunksX + l] = 0;
				}
			}
		}
	}

	private ushort[] GetTile(int tileIndex)
	{
		if (Volatile.Read(in tileEmpty[tileIndex]) != 0)
		{
			return null;
		}
		ushort[] array = Volatile.Read(in slots[tileIndex]);
		if (array != null)
		{
			return array;
		}
		lock (tileLocks[tileIndex])
		{
			if (Volatile.Read(in tileEmpty[tileIndex]) != 0)
			{
				return null;
			}
			array = Volatile.Read(in slots[tileIndex]);
			if (array != null)
			{
				return array;
			}
			ushort[] array2 = Materialize(tileIndex);
			if (array2 == null)
			{
				Volatile.Write(ref tileEmpty[tileIndex], 1);
				return null;
			}
			Volatile.Write(ref slots[tileIndex], array2);
			return array2;
		}
	}

	private ushort[] Materialize(int tileIndex)
	{
		int num = tileIndex % numChunksX;
		int num2 = tileIndex / numChunksX;
		int num3 = num * 256;
		int num4 = num2 * 256;
		int num5 = Math.Min(256, width - num3);
		int num6 = Math.Min(256, height - num4);
		int num7 = num5 * num6;
		ushort[] array = ArrayPool<ushort>.Shared.Rent(num7);
		Array.Clear(array, 0, num7);
		Vector2[] array2 = circleCenters;
		foreach (Vector2 center in array2)
		{
			StampCircleWindowed(array, center, num3, num4, num5, num6);
		}
		bool flag = false;
		for (int j = 0; j < num7; j++)
		{
			if (array[j] != 0)
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			ArrayPool<ushort>.Shared.Return(array);
			return null;
		}
		return array;
	}

	private void StampCircleWindowed(ushort[] pixels, Vector2 center, int x0, int y0, int tileW, int tileH)
	{
		int val = Math.Max(0, (int)(center.X - (float)radiusPixels));
		int val2 = Math.Max(0, (int)(center.Y - (float)radiusPixels));
		int val3 = Math.Min(width, (int)(center.X + (float)radiusPixels + 1f));
		int val4 = Math.Min(height, (int)(center.Y + (float)radiusPixels + 1f));
		int num = Math.Max(val, x0);
		int num2 = Math.Max(val2, y0);
		int num3 = Math.Min(val3, x0 + tileW);
		int num4 = Math.Min(val4, y0 + tileH);
		int length = circlePattern.GetLength(0);
		int length2 = circlePattern.GetLength(1);
		for (int i = num2; i < num4; i++)
		{
			for (int j = num; j < num3; j++)
			{
				float num5 = (float)j - center.X;
				float num6 = (float)i - center.Y;
				int num7 = (int)(num5 + (float)radiusPixels);
				int num8 = (int)(num6 + (float)radiusPixels);
				if (num7 < 0 || num7 >= length2 || num8 < 0 || num8 >= length)
				{
					continue;
				}
				float num9 = circlePattern[num8, num7];
				if (num9 > 0f)
				{
					int num10 = (i - y0) * tileW + (j - x0);
					ushort num11 = (ushort)(num9 * 65535f);
					if (num11 > pixels[num10])
					{
						pixels[num10] = num11;
					}
				}
			}
		}
	}

	private float SamplePoint(int x, int y)
	{
		if (x < 0 || x >= width || y < 0 || y >= height)
		{
			throw new ArgumentException("Coordinates out of bounds");
		}
		int num = x / 256;
		int num2 = y / 256;
		int tileIndex = num2 * numChunksX + num;
		ushort[] tile = GetTile(tileIndex);
		if (tile == null)
		{
			return 0f;
		}
		int num3 = x % 256;
		int num4 = y % 256;
		int num5 = Math.Min(256, width - num * 256);
		return (float)(int)tile[num4 * num5 + num3] / 65535f;
	}

	private float SamplePointBilinear(float x, float y)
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
		float num7 = SamplePoint(num, num2);
		float num8 = SamplePoint(num3, num2);
		float num9 = SamplePoint(num, num4);
		float num10 = SamplePoint(num3, num4);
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
				ushort[] array = slots[i];
				if (array != null)
				{
					slots[i] = null;
					ArrayPool<ushort>.Shared.Return(array);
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
