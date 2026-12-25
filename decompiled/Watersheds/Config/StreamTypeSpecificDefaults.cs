namespace Watersheds.Config;

public static class StreamTypeSpecificDefaults
{
	public static StreamDimensionsConfig Dimensions(StreamType type)
	{
		StreamDimensionsConfig streamDimensionsConfig = new StreamDimensionsConfig();
		switch (type)
		{
		case StreamType.Braided:
			streamDimensionsConfig.StreamBedWidthAtAnchor = 8f;
			streamDimensionsConfig.StreamBankWidthAtAnchor = 18f;
			streamDimensionsConfig.MinimumBedWidth = 1.85f;
			streamDimensionsConfig.BedLowestDepth = 7f;
			break;
		case StreamType.Straight:
			streamDimensionsConfig.BedLowestDepth = 8f;
			break;
		case StreamType.Meandering:
			streamDimensionsConfig.BedLowestDepth = 6f;
			break;
		}
		return streamDimensionsConfig;
	}
}
