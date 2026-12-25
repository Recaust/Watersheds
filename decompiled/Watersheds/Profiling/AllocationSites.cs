namespace Watersheds.Profiling;

public static class AllocationSites
{
	public static readonly int SlopeSampleCreate = GCAllocationProfiler.RegisterOperation("SlopeSampleCreate");

	public static readonly int WorkUnitExecute = GCAllocationProfiler.RegisterOperation("WorkUnitExecute");

	public static readonly int TerrainContextCreate = GCAllocationProfiler.RegisterOperation("TerrainContextCreate");

	public static readonly int SpeculativeProducerScan = GCAllocationProfiler.RegisterOperation("SpeculativeProducerScan");

	public static readonly int ChunkDbLoad = GCAllocationProfiler.RegisterOperation("ChunkDbLoad");

	public static readonly int ChunkDbStore = GCAllocationProfiler.RegisterOperation("ChunkDbStore");
}
