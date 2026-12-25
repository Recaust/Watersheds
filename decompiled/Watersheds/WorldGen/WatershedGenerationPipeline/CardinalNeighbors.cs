using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public readonly struct CardinalNeighbors<TCoord, TChunk> where TCoord : struct, IChunkCoordinate where TChunk : WatershedChunk
{
	public TChunk North { get; init; }

	public TChunk South { get; init; }

	public TChunk East { get; init; }

	public TChunk West { get; init; }

	public bool AllPresent
	{
		get
		{
			if (North != null && South != null && East != null)
			{
				return West != null;
			}
			return false;
		}
	}

	public bool AnyPresent
	{
		get
		{
			if (North == null && South == null && East == null)
			{
				return West != null;
			}
			return true;
		}
	}

	public int Count
	{
		get
		{
			int num = 0;
			if (North != null)
			{
				num++;
			}
			if (South != null)
			{
				num++;
			}
			if (East != null)
			{
				num++;
			}
			if (West != null)
			{
				num++;
			}
			return num;
		}
	}
}
