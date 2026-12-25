using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.StreamSystems.StreamMapping;

namespace Watersheds.Patches;

internal struct StrongestStreamInfluence
{
	public float BankAlpha;

	public float BedAlpha;

	private float dominantHeightDisplacement;

	private bool hasDominantStream;

	public void ConsiderStreamMaps<TCoordinate>(IReadOnlyList<StreamMap<TCoordinate>> streamMaps, WorldMapCoordinate worldCoordinate) where TCoordinate : IChunkCoordinate
	{
		for (int i = 0; i < streamMaps.Count; i++)
		{
			if (streamMaps[i].TrySampleAtWorldPosition(worldCoordinate, out var sample))
			{
				if (sample.bankAlpha > BankAlpha)
				{
					BankAlpha = sample.bankAlpha;
				}
				if (sample.streamLayer != StreamLayerType.unaffected && (!hasDominantStream || !(sample.totalHeightDisplacement <= dominantHeightDisplacement)))
				{
					hasDominantStream = true;
					dominantHeightDisplacement = sample.totalHeightDisplacement;
					BedAlpha = sample.bedAlpha;
				}
			}
		}
	}
}
