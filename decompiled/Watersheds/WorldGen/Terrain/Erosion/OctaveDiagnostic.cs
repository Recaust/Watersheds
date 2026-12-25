namespace Watersheds.WorldGen.Terrain.Erosion;

public readonly record struct OctaveDiagnostic(int Octave, float Frequency, float Amplitude, float ErosionSpaceX, float ErosionSpaceZ, float FlowDirectionX, float FlowDirectionZ, float FlowLength, float CosineHeight, float SineSlopeX, float SineSlopeZ, float GullySlopeX, float GullySlopeZ, float RawGullyHeight, float RoundedHeight, float FadeTargetBefore, float CombiMaskBefore, float FadedGullyHeight, float Sloping, float NewMask, float SoftenedExistingMask, float CombiMaskAfter, float RidgeMapCombiMaskBefore, float NewRidgeMapMask);
