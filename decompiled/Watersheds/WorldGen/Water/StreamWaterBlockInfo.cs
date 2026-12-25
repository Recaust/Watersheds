using Vintagestory.API.MathTools;

namespace Watersheds.WorldGen.Water;

public record StreamWaterBlockInfo(BlockPos LocalPositionInChunk, int ChunkY, Vec3d PushVector, float WidthFactor);
