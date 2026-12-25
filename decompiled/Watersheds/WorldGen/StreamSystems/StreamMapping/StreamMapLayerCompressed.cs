using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class StreamMapLayerCompressed : IStreamMapLayer, IDisposable
{
	private readonly int width;

	private readonly int height;

	private readonly byte[][] compressedChunks;

	private readonly bool[] isChunkEmpty;

	private const int CHUNK_SIZE = 256;

	private readonly int numChunksX;

	private readonly int numChunksY;

	private readonly ushort[][] decompressedChunks;

	private readonly object[] chunkLocks;

	private bool disposed;

	public int Width => width;

	public int Height => height;

	public int NumChunksX => numChunksX;

	public int NumChunksY => numChunksY;

	public static int ChunkSizePixels => 256;

	public StreamMapLayerCompressed(ushort[] pixels, int width, int height)
	{
		this.width = width;
		this.height = height;
		numChunksX = (width + 256 - 1) / 256;
		numChunksY = (height + 256 - 1) / 256;
		int num = numChunksX * numChunksY;
		compressedChunks = new byte[num][];
		isChunkEmpty = new bool[num];
		decompressedChunks = new ushort[num][];
		chunkLocks = new object[num];
		for (int i = 0; i < num; i++)
		{
			chunkLocks[i] = new object();
		}
		int num2 = 65536;
		ushort[] array = null;
		byte[] array2 = null;
		try
		{
			array = ArrayPool<ushort>.Shared.Rent(num2);
			array2 = ArrayPool<byte>.Shared.Rent(num2 * 2);
			for (int j = 0; j < numChunksY; j++)
			{
				for (int k = 0; k < numChunksX; k++)
				{
					int num3 = Math.Min(256, width - k * 256);
					int num4 = Math.Min(256, height - j * 256);
					int num5 = num3 * num4;
					Array.Clear(array, 0, num5);
					bool flag = true;
					for (int l = 0; l < num4; l++)
					{
						for (int m = 0; m < num3; m++)
						{
							int num6 = k * 256 + m;
							int num7 = j * 256 + l;
							if ((array[l * num3 + m] = pixels[num7 * width + num6]) != 0)
							{
								flag = false;
							}
						}
					}
					int num8 = j * numChunksX + k;
					isChunkEmpty[num8] = flag;
					if (flag)
					{
						compressedChunks[num8] = null;
						continue;
					}
					int count = num5 * 2;
					Buffer.BlockCopy(array, 0, array2, 0, count);
					using MemoryStream memoryStream = new MemoryStream();
					using (GZipStream gZipStream = new GZipStream(memoryStream, CompressionLevel.Fastest))
					{
						gZipStream.Write(array2, 0, count);
					}
					compressedChunks[num8] = memoryStream.ToArray();
				}
			}
		}
		finally
		{
			if (array != null)
			{
				ArrayPool<ushort>.Shared.Return(array);
			}
			if (array2 != null)
			{
				ArrayPool<byte>.Shared.Return(array2);
			}
		}
	}

	private ushort[] DecompressChunk(int chunkIndex)
	{
		ushort[] array = Volatile.Read(in decompressedChunks[chunkIndex]);
		if (array != null)
		{
			return array;
		}
		lock (chunkLocks[chunkIndex])
		{
			array = Volatile.Read(in decompressedChunks[chunkIndex]);
			if (array != null)
			{
				return array;
			}
			int num = chunkIndex % numChunksX;
			int num2 = chunkIndex / numChunksX;
			int num3 = Math.Min(256, width - num * 256);
			int num4 = Math.Min(256, height - num2 * 256);
			int num5 = num3 * num4;
			ushort[] array2 = ArrayPool<ushort>.Shared.Rent(num5);
			int num6 = num5 * 2;
			byte[] array3 = ArrayPool<byte>.Shared.Rent(num6);
			try
			{
				using (MemoryStream stream = new MemoryStream(compressedChunks[chunkIndex]))
				{
					using GZipStream gZipStream = new GZipStream(stream, CompressionMode.Decompress);
					int num7 = 0;
					int num8;
					while ((num8 = gZipStream.Read(array3, num7, num6 - num7)) > 0)
					{
						num7 += num8;
					}
					if (num7 != num6)
					{
						throw new InvalidDataException($"Decompressed data size mismatch. Expected {num6} bytes but got {num7} bytes");
					}
				}
				Buffer.BlockCopy(array3, 0, array2, 0, num6);
			}
			catch
			{
				ArrayPool<ushort>.Shared.Return(array2);
				throw;
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(array3);
			}
			Volatile.Write(ref decompressedChunks[chunkIndex], array2);
			return array2;
		}
	}

	public StreamMapLayerCompressed(int width, int height, byte[][] compressedSubChunks, bool[] subChunkEmpty)
	{
		this.width = width;
		this.height = height;
		numChunksX = (width + 256 - 1) / 256;
		numChunksY = (height + 256 - 1) / 256;
		int num = numChunksX * numChunksY;
		if (compressedSubChunks == null || compressedSubChunks.Length != num)
		{
			throw new ArgumentException($"compressedSubChunks length {compressedSubChunks?.Length ?? 0} does not match expected {num} for {width}x{height}", "compressedSubChunks");
		}
		if (subChunkEmpty == null || subChunkEmpty.Length != num)
		{
			throw new ArgumentException($"subChunkEmpty length {subChunkEmpty?.Length ?? 0} does not match expected {num} for {width}x{height}", "subChunkEmpty");
		}
		compressedChunks = compressedSubChunks;
		isChunkEmpty = subChunkEmpty;
		decompressedChunks = new ushort[num][];
		chunkLocks = new object[num];
		for (int i = 0; i < num; i++)
		{
			chunkLocks[i] = new object();
		}
	}

	public byte[][] GetCompressedChunks()
	{
		return compressedChunks;
	}

	public bool[] GetIsChunkEmpty()
	{
		return isChunkEmpty;
	}

	public bool IsChunkEmptyAt(int chunkX, int chunkY)
	{
		if (chunkX < 0 || chunkX >= numChunksX || chunkY < 0 || chunkY >= numChunksY)
		{
			return true;
		}
		return isChunkEmpty[chunkY * numChunksX + chunkX];
	}

	public void TrimDecompressedChunks()
	{
		for (int i = 0; i < decompressedChunks.Length; i++)
		{
			lock (chunkLocks[i])
			{
				ushort[] array = decompressedChunks[i];
				if (array != null)
				{
					decompressedChunks[i] = null;
					ArrayPool<ushort>.Shared.Return(array);
				}
			}
		}
	}

	public void Dispose()
	{
		if (disposed)
		{
			return;
		}
		disposed = true;
		if (decompressedChunks != null)
		{
			for (int i = 0; i < decompressedChunks.Length; i++)
			{
				decompressedChunks[i] = null;
			}
		}
		GC.SuppressFinalize(this);
	}

	public float SamplePoint(int x, int y)
	{
		if (x < 0 || x >= width || y < 0 || y >= height)
		{
			throw new ArgumentException("Coordinates out of bounds");
		}
		int num = x / 256;
		int num2 = y / 256;
		int num3 = num2 * numChunksX + num;
		if (isChunkEmpty[num3])
		{
			return 0f;
		}
		ushort[] array = DecompressChunk(num3);
		int num4 = x % 256;
		int num5 = y % 256;
		int num6 = Math.Min(256, width - num * 256);
		return (float)(int)array[num5 * num6 + num4] / 65535f;
	}

	public float SamplePointBilinear(float x, float y)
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
}
