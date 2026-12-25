using System.Collections.Generic;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Terrain;

public readonly record struct PreWatershedsHeightSamples(Dictionary<MapCoordinate, int> HeightSamples, int MedianHeight, int HeightRange, float RoughnessRMSE, bool IsTerrainRough, MapCoordinate LowestHeightPoint);
