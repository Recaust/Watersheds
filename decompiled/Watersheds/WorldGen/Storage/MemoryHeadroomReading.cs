namespace Watersheds.WorldGen.Storage;

public readonly struct MemoryHeadroomReading
{
	public long TotalBytes { get; init; }

	public long FreeBytes { get; init; }

	public long TightFloorBytes { get; init; }

	public long CriticalFloorBytes { get; init; }

	public bool IsTight => FreeBytes <= TightFloorBytes;

	public bool IsCritical => FreeBytes <= CriticalFloorBytes;

	public double FreeShareOfMachine
	{
		get
		{
			if (TotalBytes <= 0)
			{
				return 0.0;
			}
			return (double)FreeBytes / (double)TotalBytes;
		}
	}
}
