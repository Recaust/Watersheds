using System.Collections.Generic;
using ProtoBuf;
using Vintagestory.API.Config;
using Watersheds.Config;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

[ProtoContract]
public class WorkUnitWorldConfig
{
	public const string OLDEST_COMPATIBLE_MOD_VERSION = "7.0.0";

	[ProtoMember(1)]
	public int FlowIterations { get; set; }

	[ProtoMember(2)]
	public int PathingIterations { get; set; }

	[ProtoMember(3)]
	public int ValidationRestarts { get; set; }

	[ProtoMember(4)]
	public int DrainSearchRadius { get; set; }

	[ProtoMember(5)]
	public int StreamTerrainInfluenceRadius { get; set; }

	[ProtoMember(7)]
	public int BufferBetweenStreamsPlusOne { get; set; }

	[ProtoMember(8)]
	public int MassiveStreamsState { get; set; }

	[ProtoMember(9)]
	public string CreatedWithModVersion { get; set; }

	[ProtoMember(10)]
	public int StorageSchemaVersion { get; set; }

	public static WorkUnitWorldConfig CreateFromCurrentConfig()
	{
		WorkUnitDefiningValues workUnitDefiningValues = WatershedsConfigAccess.ReadWorkUnitDefiningFromConfigFiles();
		return new WorkUnitWorldConfig
		{
			FlowIterations = workUnitDefiningValues.FlowIterations,
			PathingIterations = workUnitDefiningValues.PathingIterations,
			ValidationRestarts = workUnitDefiningValues.ValidationRestarts,
			DrainSearchRadius = workUnitDefiningValues.DrainSearchRadius,
			StreamTerrainInfluenceRadius = workUnitDefiningValues.StreamTerrainInfluenceRadius,
			BufferBetweenStreamsPlusOne = workUnitDefiningValues.BufferBetweenStreams + 1,
			MassiveStreamsState = ((!workUnitDefiningValues.MassiveStreamsEnabled) ? 1 : 2),
			CreatedWithModVersion = WatershedsMod.ModVersion,
			StorageSchemaVersion = 11
		};
	}

	public bool IsFromIncompatibleOlderVersion(out string detail)
	{
		int storageSchemaVersion = StorageSchemaVersion;
		if (storageSchemaVersion != 0 && storageSchemaVersion < 11)
		{
			detail = $"The save schema is at {StorageSchemaVersion}, current Watersheds version uses {11}";
			return true;
		}
		if (!string.IsNullOrEmpty(CreatedWithModVersion) && GameVersion.IsLowerVersionThan(CreatedWithModVersion, "7.0.0"))
		{
			detail = $"The save was made with Watersheds {CreatedWithModVersion}, current Watersheds version only reads saves made with {"7.0.0"} or newer";
			return true;
		}
		detail = null;
		return false;
	}

	public WorkUnitDefiningValues ToDefiningValues()
	{
		WorkUnitDefiningValues workUnitDefiningValues = WatershedsConfigAccess.ReadWorkUnitDefiningFromConfigFiles();
		return new WorkUnitDefiningValues(FlowIterations, PathingIterations, ValidationRestarts, DrainSearchRadius, StreamTerrainInfluenceRadius, (BufferBetweenStreamsPlusOne == 0) ? workUnitDefiningValues.BufferBetweenStreams : (BufferBetweenStreamsPlusOne - 1), (MassiveStreamsState == 0) ? workUnitDefiningValues.MassiveStreamsEnabled : (MassiveStreamsState == 2));
	}

	public bool BackfillFieldsFromOlderBuild()
	{
		WorkUnitWorldConfig workUnitWorldConfig = CreateFromCurrentConfig();
		bool result = false;
		if (BufferBetweenStreamsPlusOne == 0)
		{
			BufferBetweenStreamsPlusOne = workUnitWorldConfig.BufferBetweenStreamsPlusOne;
			result = true;
		}
		if (MassiveStreamsState == 0)
		{
			MassiveStreamsState = workUnitWorldConfig.MassiveStreamsState;
			result = true;
		}
		if (StorageSchemaVersion == 0)
		{
			StorageSchemaVersion = workUnitWorldConfig.StorageSchemaVersion;
			result = true;
		}
		if (string.IsNullOrEmpty(CreatedWithModVersion) && !string.IsNullOrEmpty(workUnitWorldConfig.CreatedWithModVersion))
		{
			CreatedWithModVersion = workUnitWorldConfig.CreatedWithModVersion;
			result = true;
		}
		return result;
	}

	public ConfigValidationResult CheckAgainstCurrentConfig()
	{
		WorkUnitWorldConfig workUnitWorldConfig = CreateFromCurrentConfig();
		List<string> list = new List<string>();
		AddIfDifferent(list, "FlowStageIterationsPerChunk in FlowSimulationConfig.json", FlowIterations, workUnitWorldConfig.FlowIterations);
		AddIfDifferent(list, "MaxStreamLength in StreamGenerationConfig.json", PathingIterations, workUnitWorldConfig.PathingIterations);
		AddIfDifferent(list, "StreamConflictChainDepth in StreamPathingConfig.json", ValidationRestarts, workUnitWorldConfig.ValidationRestarts);
		AddIfDifferent(list, "PressureTowardsDrainRadiusInChunks in FlowSimulationConfig.json", DrainSearchRadius, workUnitWorldConfig.DrainSearchRadius);
		AddIfDifferent(list, "StreamTerrainInfluenceRadius in StreamGenerationConfig.json", StreamTerrainInfluenceRadius, workUnitWorldConfig.StreamTerrainInfluenceRadius);
		if (BufferBetweenStreamsPlusOne != 0)
		{
			AddIfDifferent(list, "Stream generation chunk buffer between streams", BufferBetweenStreamsPlusOne - 1, workUnitWorldConfig.BufferBetweenStreamsPlusOne - 1);
		}
		if (MassiveStreamsState != 0 && MassiveStreamsState != workUnitWorldConfig.MassiveStreamsState)
		{
			list.Add($"MassiveStreamsEnabled in StreamGenerationConfig.json: this save uses {MassiveStreamsState == 2}, the config file has {workUnitWorldConfig.MassiveStreamsState == 2}");
		}
		return new ConfigValidationResult
		{
			StoredConfig = this,
			OverriddenDetails = list
		};
	}

	private static void AddIfDifferent(List<string> details, string configName, int worldValue, int configuredValue)
	{
		if (worldValue != configuredValue)
		{
			details.Add($"{configName}: this world uses {worldValue}, the config file has {configuredValue}");
		}
	}
}
