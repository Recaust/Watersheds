namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public readonly struct CrossScaleGate(int localPrerequisite, int localGatedUnit, int parentRequiredUnit)
{
	public int LocalPrerequisite { get; } = localPrerequisite;

	public int LocalGatedUnit { get; } = localGatedUnit;

	public int ParentRequiredUnit { get; } = parentRequiredUnit;
}
