using System;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public readonly struct WorkItem(int chunkX, int chunkZ, int targetWorkUnit) : IEquatable<WorkItem>
{
	public readonly int ChunkX = chunkX;

	public readonly int ChunkZ = chunkZ;

	public readonly int TargetWorkUnit = targetWorkUnit;

	public bool IsLargeScale => WorkUnitDefinitions.IsLargeScaleWorkUnit(TargetWorkUnit);

	public ChunkScale Scale => WorkUnitDefinitions.GetScaleForWorkUnit(TargetWorkUnit);

	public WorkItem Next()
	{
		return new WorkItem(ChunkX, ChunkZ, TargetWorkUnit + 1);
	}

	public WorkItem ForNeighbor(int neighborX, int neighborZ)
	{
		return new WorkItem(neighborX, neighborZ, TargetWorkUnit);
	}

	public static WorkItem ForNeighborAtWorkUnit(int neighborX, int neighborZ, int workUnit)
	{
		return new WorkItem(neighborX, neighborZ, workUnit);
	}

	public static WorkItem ForParentScale(int childChunkX, int childChunkZ, int parentScaleWorkUnit)
	{
		return new WorkItem(childChunkX / 2, childChunkZ / 2, parentScaleWorkUnit);
	}

	public static WorkItem[] ForChildScale(int parentChunkX, int parentChunkZ, int childScaleWorkUnit)
	{
		int num = parentChunkX * 2;
		int num2 = parentChunkZ * 2;
		return new WorkItem[4]
		{
			new WorkItem(num, num2, childScaleWorkUnit),
			new WorkItem(num + 1, num2, childScaleWorkUnit),
			new WorkItem(num, num2 + 1, childScaleWorkUnit),
			new WorkItem(num + 1, num2 + 1, childScaleWorkUnit)
		};
	}

	public static (int x, int z) AncestorCoordinate(int x, int z, int levelsUp)
	{
		for (int i = 0; i < levelsUp; i++)
		{
			x /= 2;
			z /= 2;
		}
		return (x: x, z: z);
	}

	public bool Equals(WorkItem other)
	{
		if (ChunkX == other.ChunkX && ChunkZ == other.ChunkZ)
		{
			return TargetWorkUnit == other.TargetWorkUnit;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is WorkItem other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(ChunkX, ChunkZ, TargetWorkUnit);
	}

	public static bool operator ==(WorkItem left, WorkItem right)
	{
		return left.Equals(right);
	}

	public static bool operator !=(WorkItem left, WorkItem right)
	{
		return !left.Equals(right);
	}

	public override string ToString()
	{
		return $"WorkItem(Chunk[{ChunkX},{ChunkZ}], WorkUnit={TargetWorkUnit}, {Scale})";
	}
}
