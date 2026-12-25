using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;

namespace Watersheds.WorldGen.Terrain;

public struct TerrainOctaves
{
	public double[] octNoiseX0;

	public double[] octNoiseX1;

	public double[] octNoiseX2;

	public double[] octNoiseX3;

	public double[] octThX0;

	public double[] octThX1;

	public double[] octThX2;

	public double[] octThX3;

	public LerpedWeightedIndex2DMap landLerpMap;

	public TerrainOctaves(LerpedWeightedIndex2DMap landLerpMap, float chunkPixelSize, Mapping.MapCoordinateFloat baseRegionChunk, int numberOfOctaves, LandformsWorldProperty landforms)
	{
		(double[], double[]) interpolatedOctaves = GetInterpolatedOctaves(landLerpMap[baseRegionChunk.X, baseRegionChunk.Z], numberOfOctaves, landforms);
		octNoiseX0 = interpolatedOctaves.Item1;
		octThX0 = interpolatedOctaves.Item2;
		interpolatedOctaves = GetInterpolatedOctaves(landLerpMap[baseRegionChunk.X + chunkPixelSize, baseRegionChunk.Z], numberOfOctaves, landforms);
		octNoiseX1 = interpolatedOctaves.Item1;
		octThX1 = interpolatedOctaves.Item2;
		interpolatedOctaves = GetInterpolatedOctaves(landLerpMap[baseRegionChunk.X, baseRegionChunk.Z + chunkPixelSize], numberOfOctaves, landforms);
		octNoiseX2 = interpolatedOctaves.Item1;
		octThX2 = interpolatedOctaves.Item2;
		interpolatedOctaves = GetInterpolatedOctaves(landLerpMap[baseRegionChunk.X + chunkPixelSize, baseRegionChunk.Z + chunkPixelSize], numberOfOctaves, landforms);
		octNoiseX3 = interpolatedOctaves.Item1;
		octThX3 = interpolatedOctaves.Item2;
		this.landLerpMap = landLerpMap;
	}

	private static (double[], double[]) GetInterpolatedOctaves(WeightedIndex[] indices, int terrainGenOctaves, LandformsWorldProperty worldLandforms)
	{
		double[] array = new double[terrainGenOctaves];
		double[] array2 = new double[terrainGenOctaves];
		for (int i = 0; i < terrainGenOctaves; i++)
		{
			double num = 0.0;
			double num2 = 0.0;
			for (int j = 0; j < indices.Length; j++)
			{
				LandformVariant landformVariant = worldLandforms.LandFormsByIndex[indices[j].Index];
				num += landformVariant.TerrainOctaves[i] * (double)indices[j].Weight;
				num2 += landformVariant.TerrainOctaveThresholds[i] * (double)indices[j].Weight;
			}
			array[i] = num;
			array2[i] = num2;
		}
		return (array, array2);
	}
}
