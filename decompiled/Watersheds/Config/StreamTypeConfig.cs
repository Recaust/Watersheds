namespace Watersheds.Config;

public class StreamTypeConfig
{
	public StreamDimensionsConfig Dimensions { get; set; } = new StreamDimensionsConfig();

	public StreamWaterConfig Water { get; set; } = new StreamWaterConfig();
}
