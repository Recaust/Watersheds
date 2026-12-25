namespace Watersheds.WorldGen.Water;

public sealed class StreamColumnWork
{
	public StreamBankBlockTracker BankBlocks { get; } = new StreamBankBlockTracker();

	public StreamWaterPositionTracker WaterPositions { get; } = new StreamWaterPositionTracker();
}
