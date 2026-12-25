using Vintagestory.API.MathTools;

namespace Watersheds.WorldGen.Water;

public record StreamBankBlockInfo(BlockPos WorldCoordinate, BlockPos LocalPositionInChunk, float BankAlpha, float StreamMouthFade);
