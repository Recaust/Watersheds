using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

public readonly record struct RawSlopeGenerationResult(Slope ChunkSlope, int HeightRange, float RoughnessRMSE, bool IsTerrainRough, MapCoordinate LowestSampledPoint, int[] SampleHeights, MapCoordinate[] SampleWorldCoordinates);
