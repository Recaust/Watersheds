using System;

namespace Watersheds.WorldGen;

public static class GenerationStageExtensions
{
	public static bool IsLargeScaleStage(this GenerationStage stage)
	{
		if (stage >= GenerationStage.LargeDrainPressure)
		{
			return stage <= GenerationStage.LargeFinalPreparation;
		}
		return false;
	}

	public static bool IsSmallScaleStage(this GenerationStage stage)
	{
		if (stage >= GenerationStage.SmallDrainPressure)
		{
			return stage <= GenerationStage.SmallFinalPreparation;
		}
		return false;
	}

	public static bool IsMassiveScaleStage(this GenerationStage stage)
	{
		if (stage >= GenerationStage.MassiveSlopeSample)
		{
			return stage <= GenerationStage.MassiveFinalPreparation;
		}
		return false;
	}

	public static ChunkScale GetScale(this GenerationStage stage)
	{
		if ((uint)stage <= 1u)
		{
			return ChunkScale.Small;
		}
		if (stage.IsMassiveScaleStage())
		{
			return ChunkScale.Massive;
		}
		if (stage.IsLargeScaleStage())
		{
			return ChunkScale.Large;
		}
		if (stage.IsSmallScaleStage())
		{
			return ChunkScale.Small;
		}
		throw new ArgumentException($"Unknown stage scale: {stage}");
	}
}
