using System;
using System.Collections.Concurrent;
using Vintagestory.API.MathTools;
using Watersheds.Config;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.WorldGen.Water;

public class StreamBankBlockTracker
{
	private readonly ConcurrentQueue<StreamBankBlockInfo> streamBankBlocks = new ConcurrentQueue<StreamBankBlockInfo>();

	public void AddStreamBankBlocksFromColumn(WatershedsGenTerra.BlockColumnWaterInfo waterInfo, int surfaceHeight, int placeBankBlocksUpTo)
	{
		if (!(waterInfo.StreamSample.bankAlpha <= 0f))
		{
			if (waterInfo.StreamSample.streamType == StreamType.Braided)
			{
				placeBankBlocksUpTo = surfaceHeight;
			}
			float bankAlpha = waterInfo.StreamSample.bankAlpha;
			int num = (int)Math.Ceiling(GameMath.Lerp(1f, 5f, bankAlpha));
			int num2 = placeBankBlocksUpTo;
			while (num2 > surfaceHeight - num && num2 > 0)
			{
				streamBankBlocks.Enqueue(new StreamBankBlockInfo(new BlockPos(waterInfo.WorldCoordinate.X, num2, waterInfo.WorldCoordinate.Z), new BlockPos(waterInfo.BlockColumnInChunkCoordinate.X, num2, waterInfo.BlockColumnInChunkCoordinate.Z), bankAlpha, waterInfo.StreamSample.streamMouthFade));
				num2--;
			}
		}
	}

	public bool TryGetNextStreamBankBlock(out StreamBankBlockInfo blockInfo)
	{
		return streamBankBlocks.TryDequeue(out blockInfo);
	}
}
