namespace Watersheds.WorldGen.Terrain;

public readonly struct WatershedsTerrainColumnSample
{
	public int Height { get; init; }

	public int ClimateColor { get; init; }

	public float Rainfall { get; init; }

	public float Temperature { get; init; }

	public float ForestDensity { get; init; }

	public float ShrubDensity { get; init; }
}
