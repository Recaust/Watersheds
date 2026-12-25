using System.Collections.Generic;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public class MeanderingProfilingData
{
	public List<double> IterationTimesMs { get; set; } = new List<double>();

	public double SineGenerationTimeMs { get; set; }

	public double BitangentDisplacementTimeMs { get; set; }

	public double OxbowCutoffTimeMs { get; set; }

	public double SmoothingTimeMs { get; set; }

	public double BlendStepsTimeMs { get; set; }

	public double ResampleTimeMs { get; set; }
}
