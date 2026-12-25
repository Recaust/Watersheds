using System;
using System.Numerics;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline;
using Watersheds.WorldGen.WatershedGenerationPipeline.DrainPressureStages;

namespace Watersheds.Commands;

public class DrainPressureStageCommands(WatershedsMod watershedsMod)
{
	public TextCommandResult CmdChunkDisplayDrainInfoSmall(TextCommandCallingArgs args)
	{
		if (!HasAdminPrivilege(args))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		(int x, int z) tuple = PlayerBlockPosition(args);
		int item = tuple.x;
		int item2 = tuple.z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(item, item2);
		SmallWatershedChunk small = watershedsMod.watershedGeneration.chunkStorage.GetSmall((X: smallChunkMapCoordinate.X, Z: smallChunkMapCoordinate.Z));
		return TextCommandResult.Success(BuildDrainReport(ChunkScale.Small, smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z, smallChunkMapCoordinate.GetCenterWorldCoordinate(), small?.Type, small));
	}

	public TextCommandResult CmdChunkDisplayDrainInfoLarge(TextCommandCallingArgs args)
	{
		if (!HasAdminPrivilege(args))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		(int x, int z) tuple = PlayerBlockPosition(args);
		int item = tuple.x;
		int item2 = tuple.z;
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(item, item2).ToLargeChunkCoordinate();
		LargeWatershedChunk large = watershedsMod.watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate.X, Z: largeChunkMapCoordinate.Z));
		return TextCommandResult.Success(BuildDrainReport(ChunkScale.Large, largeChunkMapCoordinate.X, largeChunkMapCoordinate.Z, largeChunkMapCoordinate.GetCenterWorldCoordinate(), large?.Type, large));
	}

	public TextCommandResult CmdChunkDisplayDrainInfoMassive(TextCommandCallingArgs args)
	{
		if (!HasAdminPrivilege(args))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		(int x, int z) tuple = PlayerBlockPosition(args);
		int item = tuple.x;
		int item2 = tuple.z;
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(item, item2).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		MassiveWatershedChunk massive = watershedsMod.watershedGeneration.chunkStorage.GetMassive((X: massiveChunkMapCoordinate.X, Z: massiveChunkMapCoordinate.Z));
		return TextCommandResult.Success(BuildDrainReport(ChunkScale.Massive, massiveChunkMapCoordinate.X, massiveChunkMapCoordinate.Z, massiveChunkMapCoordinate.GetCenterWorldCoordinate(), massive?.Type, massive));
	}

	private static bool HasAdminPrivilege(TextCommandCallingArgs args)
	{
		return args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root");
	}

	private static (int x, int z) PlayerBlockPosition(TextCommandCallingArgs args)
	{
		EntityPos pos = args.Caller.Player.Entity.Pos;
		return (x: (int)pos.X, z: (int)pos.Z);
	}

	private string BuildDrainReport(ChunkScale scale, int chunkX, int chunkZ, WorldMapCoordinate worldCentre, ChunkType? rawType, WatershedChunk chunk)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(49, 5, stringBuilder2);
		handler.AppendLiteral("Drain info [");
		handler.AppendFormatted(scale);
		handler.AppendLiteral("] for chunk X:");
		handler.AppendFormatted(chunkX);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(chunkZ);
		handler.AppendLiteral(" (world centre ");
		handler.AppendFormatted(worldCentre.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(worldCentre.Z);
		handler.AppendLiteral("):");
		stringBuilder3.AppendLine(ref handler);
		if (!rawType.HasValue)
		{
			stringBuilder.AppendLine("  Chunk not in memory (not yet generated, or evicted).");
			return stringBuilder.ToString();
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("  Persisted type: ");
		handler.AppendFormatted(rawType.Value);
		stringBuilder4.AppendLine(ref handler);
		if (chunk is MassiveWatershedChunk massiveWatershedChunk)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
			handler.AppendLiteral("  Ocean drain flag: ");
			handler.AppendFormatted(massiveWatershedChunk.IsOceanDrain);
			stringBuilder5.AppendLine(ref handler);
		}
		WatershedChunkStorage chunkStorage = watershedsMod.watershedGeneration.chunkStorage;
		ChunkType effectiveType = CrossScaleStreamDrains.GetEffectiveType(rawType.Value, chunkX, chunkZ, scale, chunkStorage);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("  Effective type: ");
		handler.AppendFormatted(effectiveType);
		stringBuilder6.AppendLine(ref handler);
		if (rawType.Value == ChunkType.LAND && effectiveType == ChunkType.STREAM_DRAIN)
		{
			AppendCrossScaleStreamDrainDetail(stringBuilder, scale, chunkX, chunkZ, worldCentre, chunkStorage);
		}
		else if (effectiveType.IsDrainType())
		{
			stringBuilder.AppendLine("  This chunk drains on its own (ocean/lake/river) - not a cross-scale stream drain.");
		}
		else
		{
			stringBuilder.AppendLine("  Not a drain.");
		}
		AppendOceanMapDiagnostic(stringBuilder, scale, chunkX, chunkZ);
		AppendClosestDrainPressureInfo(stringBuilder, chunk);
		return stringBuilder.ToString();
	}

	private static void AppendOceanMapDiagnostic(StringBuilder report, ChunkScale scale, int chunkX, int chunkZ)
	{
		MapLayerBase mapLayerBase = WatershedsMod.Instance?.OceanDepthGenerator;
		if (mapLayerBase == null)
		{
			report.AppendLine("  Ocean map: depth generator unavailable.");
			return;
		}
		int dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD = WatershedsConfigAccess.DRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD;
		if (scale == ChunkScale.Massive)
		{
			AppendMassiveOceanDiagnostic(report, mapLayerBase, chunkX, chunkZ);
			return;
		}
		if (WatershedsMod.IsWilderlandsSeaLevelLoaded)
		{
			report.AppendLine("  Ocean fast-path: DISABLED (Wilderlands Sea Level loaded) - terrain is always sampled.");
			return;
		}
		if (scale == ChunkScale.Small)
		{
			WorldMapCoordinate centerWorldCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ).GetCenterWorldCoordinate();
			float num = Mapping.SampleOceanOpacity(centerWorldCoordinate.X, centerWorldCoordinate.Z);
			AppendFastPathVerdict(report, num >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD, $"  Ocean map (blurred opacity at chunk centre): {num:F1} of 255 (raw pre-blur bit: {RawOceanBit(mapLayerBase, centerWorldCoordinate.X, centerWorldCoordinate.Z)}).", $"centre at least {dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD}");
			return;
		}
		int num2 = 64;
		int num3 = chunkX * num2;
		int num4 = chunkZ * num2;
		int item = num3 + num2 - 1;
		int item2 = num4 + num2 - 1;
		int item3 = num3 + num2 / 2;
		int item4 = num4 + num2 / 2;
		(int, int)[] array = new (int, int)[5]
		{
			(num3, num4),
			(item, num4),
			(num3, item2),
			(item, item2),
			(item3, item4)
		};
		float num5 = float.MaxValue;
		(int, int)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			(int, int) tuple = array2[i];
			int item5 = tuple.Item1;
			int item6 = tuple.Item2;
			num5 = Math.Min(num5, Mapping.SampleOceanOpacity(item5, item6));
		}
		AppendFastPathVerdict(report, num5 >= (float)dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD, $"  Ocean map (blurred opacity, min over footprint corners+centre): {num5:F1} of 255.", $"all at least {dRAIN_DETECTION_OCEAN_OPACITY_THRESHOLD}");
	}

	private static void AppendFastPathVerdict(StringBuilder report, bool fires, string valueLine, string rule)
	{
		report.AppendLine(valueLine);
		report.AppendLine($"      Ocean fast-path ({rule}): {fires}" + (fires ? " - chunk stamped DRAIN at height 1 WITHOUT sampling terrain." : " - terrain is sampled normally, so any DRAIN here came from a real below-sea-level height."));
	}

	private static int RawOceanBit(MapLayerBase oceanGen, int worldX, int worldZ)
	{
		int oceanMapScale = TerraGenConfig.oceanMapScale;
		int[] array;
		lock (oceanGen)
		{
			array = oceanGen.GenLayer(worldX / oceanMapScale, worldZ / oceanMapScale, 1, 1);
		}
		if (array == null || array.Length <= 0)
		{
			return -1;
		}
		return array[0];
	}

	private static void AppendMassiveOceanDiagnostic(StringBuilder report, MapLayerBase oceanGen, int chunkX, int chunkZ)
	{
		int oceanMapScale = TerraGenConfig.oceanMapScale;
		int xCoord = chunkX * 128 / oceanMapScale;
		int zCoord = chunkZ * 128 / oceanMapScale;
		int num = Math.Max(1, 128 / oceanMapScale);
		int[] array;
		lock (oceanGen)
		{
			array = oceanGen.GenLayer(xCoord, zCoord, num, num);
		}
		if (array == null || array.Length == 0)
		{
			report.AppendLine("  Ocean map: no samples returned.");
			return;
		}
		int num2 = int.MaxValue;
		int num3 = int.MinValue;
		int[] array2 = array;
		foreach (int num4 in array2)
		{
			if (num4 < num2)
			{
				num2 = num4;
			}
			if (num4 > num3)
			{
				num3 = num4;
			}
		}
		StringBuilder stringBuilder = report;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(58, 5, stringBuilder);
		handler.AppendLiteral("  Ocean map (raw): scale ");
		handler.AppendFormatted(oceanMapScale);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(num);
		handler.AppendLiteral("x");
		handler.AppendFormatted(num);
		handler.AppendLiteral(" sample(s), min ");
		handler.AppendFormatted(num2);
		handler.AppendLiteral(", max ");
		handler.AppendFormatted(num3);
		handler.AppendLiteral(" of 255.");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(130, 1, stringBuilder);
		handler.AppendLiteral("      IsDrainInOcean (1 or more anywhere): ");
		handler.AppendFormatted(num3 >= 1);
		handler.AppendLiteral(" - only sets the ocean-drain flag; the DRAIN type is decided by sampled terrain height.");
		stringBuilder3.AppendLine(ref handler);
	}

	private void AppendCrossScaleStreamDrainDetail(StringBuilder report, ChunkScale scale, int chunkX, int chunkZ, WorldMapCoordinate worldCentre, WatershedChunkStorage storage)
	{
		StreamDrainInfo? streamDrainInfo = CrossScaleStreamDrains.GetStreamDrainInfo(chunkX, chunkZ, scale, storage);
		if (!streamDrainInfo.HasValue)
		{
			report.AppendLine("  Effective STREAM_DRAIN, but StreamDrainInfo now resolves null (parent unsettled or evicted).");
			return;
		}
		StreamDrainInfo value = streamDrainInfo.Value;
		report.AppendLine("  Marked STREAM_DRAIN by a larger-scale stream's centerline:");
		StringBuilder stringBuilder = report;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(35, 3, stringBuilder);
		handler.AppendLiteral("      Parent: ");
		handler.AppendFormatted(value.ParentScale);
		handler.AppendLiteral(" stream at drain (");
		handler.AppendFormatted(value.ParentDrain.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(value.ParentDrain.Z);
		handler.AppendLiteral(")");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
		handler.AppendLiteral("      Connection curve point: #");
		handler.AppendFormatted(value.ConnectionCurvePointIndex);
		handler.AppendLiteral(" of ");
		handler.AppendFormatted(value.ParentCurvePointCount);
		stringBuilder3.AppendLine(ref handler);
		WorldMapCoordinate? worldMapCoordinate = ResolveConnectionCurvePointWorld(value, storage);
		if (!worldMapCoordinate.HasValue)
		{
			report.AppendLine("      Connection curve point world position: unavailable (parent map evicted).");
			return;
		}
		int num = Math.Max(Math.Abs(worldMapCoordinate.Value.X - worldCentre.X), Math.Abs(worldMapCoordinate.Value.Z - worldCentre.Z));
		int num2 = scale.BlockSize();
		stringBuilder = report;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(49, 2, stringBuilder);
		handler.AppendLiteral("      Connection curve point world position: (");
		handler.AppendFormatted(worldMapCoordinate.Value.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(worldMapCoordinate.Value.Z);
		handler.AppendLiteral(")");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = report;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(75, 2, stringBuilder);
		handler.AppendLiteral("      Distance chunk-centre to curve point: ");
		handler.AppendFormatted(num);
		handler.AppendLiteral(" blocks (chunk is ");
		handler.AppendFormatted(num2);
		handler.AppendLiteral(" blocks wide)");
		stringBuilder5.AppendLine(ref handler);
		if (num > num2)
		{
			stringBuilder = report;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(139, 1, stringBuilder);
			handler.AppendLiteral("      SPURIOUS: the connecting curve point is more than one chunk (");
			handler.AppendFormatted(num2);
			handler.AppendLiteral(" blocks) from this cell - the centerline marking is stale or mis-mapped.");
			stringBuilder6.AppendLine(ref handler);
		}
	}

	private static WorldMapCoordinate? ResolveConnectionCurvePointWorld(StreamDrainInfo drainInfo, WatershedChunkStorage storage)
	{
		int connectionCurvePointIndex = drainInfo.ConnectionCurvePointIndex;
		if (drainInfo.ParentScale == ChunkScale.Massive)
		{
			MainStreamMap<MassiveChunkMapCoordinate> mainStreamMap = storage.GetCachedMassiveStreamMapAsync(drainInfo.ParentDrain).Result?.MainStreamOfStreamSystem;
			Vector2[] array = mainStreamMap?.CurvePoints;
			if (array == null || connectionCurvePointIndex < 0 || connectionCurvePointIndex >= array.Length)
			{
				return null;
			}
			Vector2 vector = array[connectionCurvePointIndex];
			return mainStreamMap.CoordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)vector.X, (int)vector.Y));
		}
		MainStreamMap<LargeChunkMapCoordinate> mainStreamMap2 = storage.GetCachedLargeStreamMapAsync(drainInfo.ParentDrain).Result?.MainStreamOfStreamSystem;
		Vector2[] array2 = mainStreamMap2?.CurvePoints;
		if (array2 == null || connectionCurvePointIndex < 0 || connectionCurvePointIndex >= array2.Length)
		{
			return null;
		}
		Vector2 vector2 = array2[connectionCurvePointIndex];
		return mainStreamMap2.CoordinateTransformer.PixelToWorldCoordinate(new PixelMapCoordinate((int)vector2.X, (int)vector2.Y));
	}

	private static void AppendClosestDrainPressureInfo(StringBuilder report, WatershedChunk chunk)
	{
		if (chunk != null && chunk.DrainPressureData?.ClosestDrainChunk.HasValue == true)
		{
			ClosestDrainChunk value = chunk.DrainPressureData.ClosestDrainChunk.Value;
			StringBuilder stringBuilder = report;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(75, 4, stringBuilder);
			handler.AppendLiteral("  Closest known drain chunk: X:");
			handler.AppendFormatted(value.Coordinate.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(value.Coordinate.Z);
			handler.AppendLiteral(" ");
			handler.AppendLiteral("(");
			handler.AppendFormatted(value.DistanceAway);
			handler.AppendLiteral(" chunks away; searched up to ");
			handler.AppendFormatted(chunk.DrainPressureData.ChunkDistanceSearchedForNearbyDrain);
			handler.AppendLiteral(" chunks).");
			stringBuilder2.AppendLine(ref handler);
			if (chunk.DrainPressureData.DrainchunkPressureFlowStage != null && chunk.TerrainSampleStage != null)
			{
				stringBuilder = report;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(39, 2, stringBuilder);
				handler.AppendLiteral("  Slope angle: ");
				handler.AppendFormatted(chunk.TerrainSampleStage.Slope.DegreesAngle);
				handler.AppendLiteral("; ");
				handler.AppendLiteral("drain-pressure angle: ");
				handler.AppendFormatted(chunk.DrainPressureData.DrainchunkPressureFlowStage.Slope.DegreesAngle);
				stringBuilder3.AppendLine(ref handler);
			}
		}
	}
}
