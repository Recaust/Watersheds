using System.Collections.Generic;

namespace Watersheds.GUI;

public class WorkUnitVisualizationData
{
	private readonly Dictionary<(int X, int Z), int> smallChunkWorkUnits = new Dictionary<(int, int), int>();

	private readonly Dictionary<(int X, int Z), int> largeChunkWorkUnits = new Dictionary<(int, int), int>();

	public int GetSmallChunkWorkUnit(int x, int z)
	{
		if (!smallChunkWorkUnits.TryGetValue((x, z), out var value))
		{
			return -1;
		}
		return value;
	}

	public void SetSmallChunkWorkUnit(int x, int z, int workUnit)
	{
		smallChunkWorkUnits[(x, z)] = workUnit;
	}

	public int GetLargeChunkWorkUnit(int x, int z)
	{
		if (!largeChunkWorkUnits.TryGetValue((x, z), out var value))
		{
			return -1;
		}
		return value;
	}

	public void SetLargeChunkWorkUnit(int x, int z, int workUnit)
	{
		largeChunkWorkUnits[(x, z)] = workUnit;
	}

	public bool HasLargeChunk(int x, int z)
	{
		return largeChunkWorkUnits.ContainsKey((x, z));
	}
}
