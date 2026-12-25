using System.Collections.Generic;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public class ConfigValidationResult
{
	public WorkUnitWorldConfig StoredConfig { get; init; }

	public List<string> OverriddenDetails { get; init; } = new List<string>();

	public string IncompatibleSaveDetail { get; init; }

	public bool HasOverriddenValues => OverriddenDetails.Count > 0;

	public bool IsSaveIncompatible => IncompatibleSaveDetail != null;
}
