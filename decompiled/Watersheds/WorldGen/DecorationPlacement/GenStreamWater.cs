using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.ServerMods;
using Watersheds.WorldGen.Water;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.DecorationPlacement;

public class GenStreamWater : ModStdWorldGen
{
	private ICoreServerAPI api;

	private IWorldGenBlockAccessor blockAccessor;

	public override double ExecuteOrder()
	{
		return 0.55;
	}

	public override bool ShouldLoad(EnumAppSide side)
	{
		return side == EnumAppSide.Server;
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		this.api = api;
		if (TerraGenConfig.DoDecorationPass)
		{
			api.Event.InitWorldGenerator(() =>
			{
			}, "standard");
			api.Event.ChunkColumnGeneration(OnChunkColumnGen, EnumWorldGenPass.Vegetation, "standard");
			api.Event.GetWorldgenBlockAccessor((IChunkProviderThread chunkProvider) =>
			{
				blockAccessor = chunkProvider.GetBlockAccessor(updateHeightmap: true);
			});
		}
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		WatershedsMod instance = WatershedsMod.Instance;
		if (instance == null)
		{
			return;
		}
		WatershedGeneration watershedGeneration = instance.watershedGeneration;
		IWorldGenBlockAccessor worldGenBlockAccessor = blockAccessor;
		if (watershedGeneration == null || worldGenBlockAccessor == null)
		{
			return;
		}
		int chunkX = request.ChunkX;
		int chunkZ = request.ChunkZ;
		SmallWatershedChunk smallWatershedChunk = watershedGeneration.EnsureSmallChunkAtStage(chunkX, chunkZ, GenerationStage.SmallFinalPreparation);
		if (smallWatershedChunk == null)
		{
			return;
		}
		StreamColumnWork streamColumnWork = watershedGeneration.StreamColumnHandoff?.Peek(chunkX, chunkZ);
		if (streamColumnWork == null || streamColumnWork.WaterPositions.IsEmpty)
		{
			return;
		}
		worldGenBlockAccessor.BeginColumn();
		List<StreamWaterEntry> list = new List<StreamWaterEntry>();
		StreamWaterBlockInfo blockInfo;
		while (streamColumnWork.WaterPositions.TryGetNext(out blockInfo))
		{
			int x = chunkX * 32 + blockInfo.LocalPositionInChunk.X;
			int num = blockInfo.ChunkY * 32 + blockInfo.LocalPositionInChunk.Y;
			int z = chunkZ * 32 + blockInfo.LocalPositionInChunk.Z;
			Block block = worldGenBlockAccessor.GetBlock(new BlockPos(x, num, z), 2);
			if (block != null && block.IsLiquid())
			{
				list.Add(new StreamWaterEntry((byte)blockInfo.LocalPositionInChunk.X, num, (byte)blockInfo.LocalPositionInChunk.Z, (float)blockInfo.PushVector.X, (float)blockInfo.PushVector.Y, (float)blockInfo.PushVector.Z, blockInfo.WidthFactor));
			}
		}
		if (list.Count > 0)
		{
			request.Chunks[0].SetModdata("watersheds:streamwater", SerializerUtil.Serialize(new StreamWaterChunkData(list)));
		}
	}
}
