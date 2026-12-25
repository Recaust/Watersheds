using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.WorldGen.Terrain;

public readonly record struct MultiResolutionSlopeResult(Slope Slope, int HeightRange, int SampleCount);
