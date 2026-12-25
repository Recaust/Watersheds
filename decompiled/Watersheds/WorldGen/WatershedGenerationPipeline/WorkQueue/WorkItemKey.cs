using System;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public readonly struct WorkItemKey(int chunkX, int chunkZ, int targetWorkUnit) : IEquatable<WorkItemKey>
{
	public readonly int ChunkX = chunkX;

	public readonly int ChunkZ = chunkZ;

	public readonly int TargetWorkUnit = targetWorkUnit;

	public WorkItemKey(WorkItem item)
		: this(item.ChunkX, item.ChunkZ, item.TargetWorkUnit)
	{
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(ChunkX, ChunkZ, TargetWorkUnit);
	}

	public bool Equals(WorkItemKey other)
	{
		if (ChunkX == other.ChunkX && ChunkZ == other.ChunkZ)
		{
			return TargetWorkUnit == other.TargetWorkUnit;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is WorkItemKey other)
		{
			return Equals(other);
		}
		return false;
	}

	public static bool operator ==(WorkItemKey left, WorkItemKey right)
	{
		return left.Equals(right);
	}

	public static bool operator !=(WorkItemKey left, WorkItemKey right)
	{
		return !left.Equals(right);
	}

	public override string ToString()
	{
		return $"Key[{ChunkX},{ChunkZ}]=>{TargetWorkUnit}";
	}
}
