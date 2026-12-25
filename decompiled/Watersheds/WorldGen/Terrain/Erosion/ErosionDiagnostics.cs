namespace Watersheds.WorldGen.Terrain.Erosion;

public readonly record struct ErosionDiagnostics(float InitialFadeTarget, float SlopeMagnitude, float SlopeFrequencyScale, float InitialCombiMask, float InitialRidgeMapCombiMask, float FinalRidgeMapFadeTarget, float FinalRidgeMapCombiMask, float FinalRidgeMap, float FinalAbsoluteHeight, OctaveDiagnostic[] Octaves);
