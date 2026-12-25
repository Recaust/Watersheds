using System.Collections.Generic;
using ProtoBuf;

namespace Watersheds.Groundwater;

[ProtoContract]
public class GroundwaterColumnData
{
	private const int DryCrustThickness = 2;

	[ProtoMember(1)]
	public int Version { get; set; } = 1;

	[ProtoMember(2)]
	public ushort[] SurfaceY { get; set; }

	[ProtoMember(3)]
	public byte[] GroundwaterDepth { get; set; }

	[ProtoMember(4)]
	public HashSet<int> SpawnedPositions { get; set; }

	internal GroundwaterColumnData()
	{
	}

	public GroundwaterColumnData(int chunkSize)
	{
		int num = chunkSize * chunkSize;
		SurfaceY = new ushort[num];
		GroundwaterDepth = new byte[num];
		SpawnedPositions = null;
	}

	public static int GetMapIndex(int localX, int localZ, int chunkSize = 32)
	{
		return localZ * chunkSize + localX;
	}

	public bool IsInGroundwaterZone(int mapIndex, int blockY)
	{
		if (SurfaceY == null || GroundwaterDepth == null)
		{
			return false;
		}
		if (mapIndex < 0 || mapIndex >= SurfaceY.Length)
		{
			return false;
		}
		int num = SurfaceY[mapIndex];
		int num2 = GroundwaterDepth[mapIndex];
		if (num2 <= 2)
		{
			return false;
		}
		int num3 = num - 2;
		int num4 = num3 - (num2 - 2);
		if (blockY <= num3)
		{
			return blockY > num4;
		}
		return false;
	}

	public static int EncodePosition(int localX, int localZ, int blockY)
	{
		return localX | (localZ << 5) | (blockY << 10);
	}

	public bool HasSpawnedAt(int localX, int localZ, int blockY)
	{
		if (SpawnedPositions == null)
		{
			return false;
		}
		int item = EncodePosition(localX, localZ, blockY);
		return SpawnedPositions.Contains(item);
	}

	public void MarkSpawned(int localX, int localZ, int blockY)
	{
		if (SpawnedPositions == null)
		{
			HashSet<int> hashSet = (SpawnedPositions = new HashSet<int>());
		}
		int item = EncodePosition(localX, localZ, blockY);
		SpawnedPositions.Add(item);
	}

	[ProtoBeforeSerialization]
	private void TrimBeforeSerialize()
	{
		SpawnedPositions?.TrimExcess();
	}
}
