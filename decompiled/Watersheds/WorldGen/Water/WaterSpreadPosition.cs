using Vintagestory.API.MathTools;

namespace Watersheds.WorldGen.Water;

public readonly struct WaterSpreadPosition(BlockPos position, int waterLevel, int chunkY)
{
	public BlockPos Position { get; init; } = position;

	public int WaterLevel { get; init; } = waterLevel;

	public int ChunkY { get; init; } = chunkY;

	public bool IsRapids { get; init; } = false;
}
