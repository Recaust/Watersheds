using System;

namespace Watersheds.WorldGen.Storage;

public readonly struct CacheSizesReport
{
	internal MemoryGovernor Governor { get; init; }

	internal MetadataCacheGroup MetadataCaches { get; init; }

	public long ChunkPoolBudgetBytes { get; init; }

	public long ChunkPoolHeldBytes { get; init; }

	public int SmallStreamInfluenceLockCount { get; init; }

	public int LargeStreamInfluenceLockCount { get; init; }

	public int MassiveStreamInfluenceLockCount { get; init; }

	public long PressureTriggerCount { get; init; }

	public long PressureBytesShed { get; init; }

	public double PressureLastLoadRatio { get; init; }

	public DateTime PressureLastTriggerUtc { get; init; }
}
