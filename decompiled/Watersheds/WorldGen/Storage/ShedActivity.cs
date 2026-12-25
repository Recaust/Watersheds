namespace Watersheds.WorldGen.Storage;

public readonly struct ShedActivity
{
	public long Requests { get; init; }

	public long BytesAsked { get; init; }

	public long BytesFreed { get; init; }

	public long HeldAtAskBytes { get; init; }

	public long AsksBiggerThanEverythingHeld { get; init; }

	public long AverageAskedBytes
	{
		get
		{
			if (Requests <= 0)
			{
				return 0L;
			}
			return BytesAsked / Requests;
		}
	}

	public long AverageHeldBytes
	{
		get
		{
			if (Requests <= 0)
			{
				return 0L;
			}
			return HeldAtAskBytes / Requests;
		}
	}
}
