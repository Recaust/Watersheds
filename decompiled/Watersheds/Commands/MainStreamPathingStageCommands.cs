using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.Commands;

public class MainStreamPathingStageCommands(WatershedsMod watershedsMod)
{
	private readonly struct StreamReportData<TCoordinate> where TCoordinate : struct, IChunkCoordinate
	{
		public required bool IsLive { get; init; }

		public required StreamSystem<TCoordinate>.ValidToGenerate.OverrideType Status { get; init; }

		public required TCoordinate DrainCoordinate { get; init; }

		public required TCoordinate SourceCoordinate { get; init; }

		public required int Length { get; init; }

		public required double TotalFlow { get; init; }

		public required TCoordinate FirstOverriddenAt { get; init; }

		public required TCoordinate DrainCoordinateOfOverridingChunk { get; init; }

		public required double TotalFlowOfOverridingChunk { get; init; }

		public required ParentStreamConnection ParentConnection { get; init; }

		public required IReadOnlyList<TruncationEvent<TCoordinate>> TruncationsReceived { get; init; }

		public required IReadOnlyList<TruncationEvent<TCoordinate>> TruncationsCaused { get; init; }
	}

	public TextCommandResult CmdChunkDisplayStreamPaths(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		SmallWatershedChunk small = watershedsMod.watershedGeneration.chunkStorage.GetSmall((X: smallChunkMapCoordinate.X, Z: smallChunkMapCoordinate.Z));
		SmallWatershedChunk smallWatershedChunk = ((small != null) ? small : null);
		if (smallWatershedChunk == null)
		{
			return TextCommandResult.Success($"No chunk found at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z}.");
		}
		if (smallWatershedChunk.StreamsInfluencingThisChunk.Value.IsEmpty)
		{
			return TextCommandResult.Success($"No stream on the chunk at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z}");
		}
		string text = "";
		foreach (SmallChunkMapCoordinate item in smallWatershedChunk.StreamsInfluencingThisChunk.Value)
		{
			StreamSystem<SmallChunkMapCoordinate> drainChunksStream = watershedsMod.watershedGeneration.chunkStorage.GetDrainChunksStream(item);
			SmallChunkMapCoordinate drainCoordinate = drainChunksStream.DrainCoordinate;
			SmallChunkMapCoordinate topOfMainStreamCoordinate = drainChunksStream.TopOfMainStreamCoordinate;
			int value = Math.Abs((smallChunkMapCoordinate - drainCoordinate).X) + Math.Abs((smallChunkMapCoordinate - drainCoordinate).Z);
			text = ((!(drainChunksStream.DrainCoordinate == smallWatershedChunk.Coordinate)) ? (text + $"Chunk X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z} is part of a stream {drainChunksStream.MainStreamChunkCoordinatesContainer.Count} chunks long that drains {value} chunks away at X:{drainCoordinate.X},Z:{drainCoordinate.Z}, and begins up at X:{topOfMainStreamCoordinate.X},Z:{topOfMainStreamCoordinate.Z} with a total flow level of {drainChunksStream.TotalFlow}.\n") : (text + $"Chunk X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z} is a watershed drain that starts a stream {drainChunksStream.MainStreamChunkCoordinatesContainer.Count} chunks long which ends at the chunk X:{topOfMainStreamCoordinate.X},Z:{topOfMainStreamCoordinate.Z}.\nThe lowest sampled point on this chunk is {smallWatershedChunk.SlopeSampleData.LowestSampledPointOnChunk}."));
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdWatershedStreamPathingFinalIterationMap(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		try
		{
			MapLayerDebugSmallChunkStreamPathingIteration mapLayerDebugSmallChunkStreamPathingIteration = new MapLayerDebugSmallChunkStreamPathingIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, 0, drawFinalStreamPathInstead: true);
			NoiseBase.Debug = true;
			mapLayerDebugSmallChunkStreamPathingIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "FinalStreamPathsMap");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough chunks generated around the player for the stream pathing debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdWatershedStreamPathingIterationMaps(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		try
		{
			for (int i = 0; i < WatershedsConfigAccess.MAIN_STREAM_PATH_ITERATION_DISTANCE; i++)
			{
				MapLayerDebugSmallChunkStreamPathingIteration mapLayerDebugSmallChunkStreamPathingIteration = new MapLayerDebugSmallChunkStreamPathingIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, i, drawFinalStreamPathInstead: false);
				NoiseBase.Debug = true;
				mapLayerDebugSmallChunkStreamPathingIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, $"StreamPathingMapOnIteration{i}");
			}
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough chunks generated around the player for the stream pathing debug maps to be created. Move around to generate enough chunks in the area for the maps.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdWatershedStreamPathingLargestPotentialStreamInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate chunkCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		LargeChunkMapCoordinate chunkCoordinate2 = chunkCoordinate.ToLargeChunkCoordinate();
		WatershedChunkStorage storage = watershedsMod.watershedGeneration.chunkStorage;
		SmallWatershedChunk small = storage.GetSmall((X: chunkCoordinate.X, Z: chunkCoordinate.Z));
		string text = BuildPotentialStreamReport(ChunkScale.Small, "small", chunkCoordinate, small?.MainStreamPathingData?.PotentialFinalMainStreamPath.Value, (SmallChunkMapCoordinate drain) => storage.GetDrainChunksStream((X: drain.X, Z: drain.Z)), (SmallChunkMapCoordinate drain) => storage.GetSmall((X: drain.X, Z: drain.Z))?.MainStreamPathingData?.DrainChunkStreamOutcome, null);
		LargeWatershedChunk large = storage.GetLarge((X: chunkCoordinate2.X, Z: chunkCoordinate2.Z));
		string text2 = BuildPotentialStreamReport(ChunkScale.Large, "large", chunkCoordinate2, large?.LargeMainStreamPathingData?.PotentialFinalMainStreamPath.Value, (LargeChunkMapCoordinate drain) => storage.GetLargeStreamSystem((X: drain.X, Z: drain.Z)), (LargeChunkMapCoordinate drain) => storage.GetLarge((X: drain.X, Z: drain.Z))?.LargeMainStreamPathingData?.DrainChunkStreamOutcome, (LargeChunkMapCoordinate drain) => drain.GetCenterWorldCoordinate());
		StringBuilder stringBuilder = new StringBuilder();
		if (text != null && text2 != null)
		{
			stringBuilder.AppendLine("=== SMALL SCALE STREAM ===");
			stringBuilder.Append(text);
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("=== LARGE SCALE STREAM ===");
			stringBuilder.Append(text2);
		}
		else if (text != null)
		{
			stringBuilder.AppendLine("=== SMALL SCALE STREAM ===");
			stringBuilder.Append(text);
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("(No large scale stream at this location)");
		}
		else if (text2 != null)
		{
			stringBuilder.AppendLine("(No small scale stream at this location)");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("=== LARGE SCALE STREAM ===");
			stringBuilder.Append(text2);
		}
		else
		{
			stringBuilder.AppendLine("No potential streams at chunk coordinates:");
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
			handler.AppendLiteral("  Small: X:");
			handler.AppendFormatted(chunkCoordinate.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(chunkCoordinate.Z);
			stringBuilder3.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
			handler.AppendLiteral("  Large: X:");
			handler.AppendFormatted(chunkCoordinate2.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(chunkCoordinate2.Z);
			stringBuilder4.AppendLine(ref handler);
		}
		return TextCommandResult.Success(stringBuilder.ToString());
	}

	private string BuildPotentialStreamReport<TCoordinate>(ChunkScale childScale, string scaleLabel, TCoordinate chunkCoordinate, ConcurrentHashSet<TCoordinate> potentialDrains, System.Func<TCoordinate, StreamSystem<TCoordinate>> getLiveStream, System.Func<TCoordinate, StreamValidationOutcome<TCoordinate>> getOutcome, System.Func<TCoordinate, WorldMapCoordinate> toWorldCoordinate) where TCoordinate : struct, IChunkCoordinate
	{
		if (potentialDrains == null || potentialDrains.Count == 0)
		{
			return null;
		}
		StreamReportData<TCoordinate>? streamReportData = null;
		double num = double.MinValue;
		foreach (TCoordinate potentialDrain in potentialDrains)
		{
			StreamReportData<TCoordinate>? streamReportData2 = ResolveStreamReport(potentialDrain, getLiveStream, getOutcome);
			if (streamReportData2.HasValue && streamReportData2.Value.TotalFlow > num)
			{
				num = streamReportData2.Value.TotalFlow;
				streamReportData = streamReportData2;
			}
		}
		if (streamReportData.HasValue)
		{
			return RenderStreamReport(childScale, scaleLabel, chunkCoordinate, streamReportData.Value, toWorldCoordinate);
		}
		return null;
	}

	private static StreamReportData<TCoordinate>? ResolveStreamReport<TCoordinate>(TCoordinate drain, System.Func<TCoordinate, StreamSystem<TCoordinate>> getLiveStream, System.Func<TCoordinate, StreamValidationOutcome<TCoordinate>> getOutcome) where TCoordinate : struct, IChunkCoordinate
	{
		StreamSystem<TCoordinate> streamSystem = getLiveStream(drain);
		if (streamSystem != null)
		{
			StreamSystem<TCoordinate>.ValidToGenerate validation = streamSystem.Validation;
			return new StreamReportData<TCoordinate>
			{
				IsLive = true,
				Status = validation.Status,
				DrainCoordinate = streamSystem.DrainCoordinate,
				SourceCoordinate = streamSystem.TopOfMainStreamCoordinate,
				Length = streamSystem.MainStreamChunkCoordinatesContainer.Count,
				TotalFlow = streamSystem.TotalFlow,
				FirstOverriddenAt = validation.FirstOverriddenAt,
				DrainCoordinateOfOverridingChunk = validation.DrainCoordinateOfOverridingChunk,
				TotalFlowOfOverridingChunk = validation.TotalFlowOfOverridingChunk,
				ParentConnection = streamSystem.ParentConnection,
				TruncationsReceived = streamSystem.TruncationsReceivedHistory,
				TruncationsCaused = streamSystem.TruncationsCausedHistory
			};
		}
		StreamValidationOutcome<TCoordinate> streamValidationOutcome = getOutcome(drain);
		if (streamValidationOutcome != null)
		{
			return new StreamReportData<TCoordinate>
			{
				IsLive = false,
				Status = streamValidationOutcome.Status,
				DrainCoordinate = streamValidationOutcome.DrainCoordinate,
				SourceCoordinate = streamValidationOutcome.SourceCoordinate,
				Length = streamValidationOutcome.Length,
				TotalFlow = streamValidationOutcome.TotalFlow,
				FirstOverriddenAt = streamValidationOutcome.FirstOverriddenAt,
				DrainCoordinateOfOverridingChunk = streamValidationOutcome.DrainCoordinateOfOverridingChunk,
				TotalFlowOfOverridingChunk = streamValidationOutcome.TotalFlowOfOverridingChunk,
				ParentConnection = streamValidationOutcome.ParentConnection,
				TruncationsReceived = streamValidationOutcome.TruncationsReceived,
				TruncationsCaused = streamValidationOutcome.TruncationsCaused
			};
		}
		return null;
	}

	private string RenderStreamReport<TCoordinate>(ChunkScale childScale, string scaleLabel, TCoordinate chunkCoordinate, in StreamReportData<TCoordinate> report, System.Func<TCoordinate, WorldMapCoordinate> toWorldCoordinate) where TCoordinate : struct, IChunkCoordinate
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(51, 3, stringBuilder2);
		handler.AppendLiteral("The largest potential ");
		handler.AppendFormatted(scaleLabel);
		handler.AppendLiteral(" stream on the chunk at X:");
		handler.AppendFormatted(chunkCoordinate.X);
		handler.AppendLiteral(",Z:");
		handler.AppendFormatted(chunkCoordinate.Z);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
		handler.AppendLiteral("  Length: ");
		handler.AppendFormatted(report.Length);
		handler.AppendLiteral(" chunks");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
		handler.AppendLiteral("  Drain: X:");
		handler.AppendFormatted(report.DrainCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(report.DrainCoordinate.Z);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
		handler.AppendLiteral("  Flow: ");
		handler.AppendFormatted(report.TotalFlow, "F2");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(24, 2, stringBuilder2);
		handler.AppendLiteral("  Current Source: X:");
		handler.AppendFormatted(report.SourceCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(report.SourceCoordinate.Z);
		stringBuilder7.AppendLine(ref handler);
		if (report.ParentConnection != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(46, 3, stringBuilder2);
			handler.AppendLiteral("  Branches off a ");
			handler.AppendFormatted(report.ParentConnection.ParentScale);
			handler.AppendLiteral(" stream ");
			handler.AppendLiteral("(parent drain X:");
			handler.AppendFormatted(report.ParentConnection.ParentDrainX);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(report.ParentConnection.ParentDrainZ);
			handler.AppendLiteral(")");
			stringBuilder8.AppendLine(ref handler);
		}
		if (!report.IsLive)
		{
			stringBuilder.AppendLine("  (Discarded during validation — reported from the retained outcome snapshot.)");
		}
		AppendTruncations(stringBuilder, "Truncations Received", report.TruncationsReceived, received: true);
		AppendTruncations(stringBuilder, "Truncations Caused", report.TruncationsCaused, received: false);
		AppendStatus(stringBuilder, childScale, in report, toWorldCoordinate);
		return stringBuilder.ToString();
	}

	private static void AppendTruncations<TCoordinate>(StringBuilder output, string title, IReadOnlyList<TruncationEvent<TCoordinate>> truncations, bool received) where TCoordinate : struct, IChunkCoordinate
	{
		if (truncations == null || truncations.Count == 0)
		{
			return;
		}
		output.AppendLine();
		StringBuilder stringBuilder = output;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder);
		handler.AppendFormatted(title);
		handler.AppendLiteral(" (");
		handler.AppendFormatted(truncations.Count);
		handler.AppendLiteral("):");
		stringBuilder2.AppendLine(ref handler);
		for (int i = 0; i < truncations.Count; i++)
		{
			TruncationEvent<TCoordinate> truncationEvent = truncations[i];
			TCoordinate val = (received ? truncationEvent.StrongerStreamDrainCoordinate : truncationEvent.WeakerStreamDrainCoordinate);
			string value = (received ? "Truncated by" : "Truncated");
			stringBuilder = output;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 5, stringBuilder);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(i + 1);
			handler.AppendLiteral(". ");
			handler.AppendFormatted(value);
			handler.AppendLiteral(" stream at X:");
			handler.AppendFormatted(val.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(val.Z);
			handler.AppendLiteral(" (flow: ");
			handler.AppendFormatted(truncationEvent.OtherStreamTotalFlow, "F2");
			handler.AppendLiteral(")");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder = output;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(23, 2, stringBuilder);
			handler.AppendLiteral("     Conflict at X:");
			handler.AppendFormatted(truncationEvent.ConflictCoordinate.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(truncationEvent.ConflictCoordinate.Z);
			stringBuilder4.AppendLine(ref handler);
			if (received)
			{
				stringBuilder = output;
				StringBuilder stringBuilder5 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(40, 4, stringBuilder);
				handler.AppendLiteral("     From: ");
				handler.AppendFormatted(truncationEvent.PreTruncationLength);
				handler.AppendLiteral(" chunks, source X:");
				handler.AppendFormatted(truncationEvent.PreTruncationSourceCoordinate.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(truncationEvent.PreTruncationSourceCoordinate.Z);
				handler.AppendLiteral(", flow ");
				handler.AppendFormatted(truncationEvent.PreTruncationTotalFlow, "F2");
				stringBuilder5.AppendLine(ref handler);
				stringBuilder = output;
				StringBuilder stringBuilder6 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(38, 4, stringBuilder);
				handler.AppendLiteral("     To: ");
				handler.AppendFormatted(truncationEvent.PostTruncationLength);
				handler.AppendLiteral(" chunks, source X:");
				handler.AppendFormatted(truncationEvent.PostTruncationSourceCoordinate.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(truncationEvent.PostTruncationSourceCoordinate.Z);
				handler.AppendLiteral(", flow ");
				handler.AppendFormatted(truncationEvent.PostTruncationTotalFlow, "F2");
				stringBuilder6.AppendLine(ref handler);
			}
			else
			{
				stringBuilder = output;
				StringBuilder stringBuilder7 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(33, 3, stringBuilder);
				handler.AppendLiteral("     From: ");
				handler.AppendFormatted(truncationEvent.PreTruncationLength);
				handler.AppendLiteral(" chunks, source X:");
				handler.AppendFormatted(truncationEvent.PreTruncationSourceCoordinate.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(truncationEvent.PreTruncationSourceCoordinate.Z);
				stringBuilder7.AppendLine(ref handler);
				stringBuilder = output;
				StringBuilder stringBuilder8 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(31, 3, stringBuilder);
				handler.AppendLiteral("     To: ");
				handler.AppendFormatted(truncationEvent.PostTruncationLength);
				handler.AppendLiteral(" chunks, source X:");
				handler.AppendFormatted(truncationEvent.PostTruncationSourceCoordinate.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(truncationEvent.PostTruncationSourceCoordinate.Z);
				stringBuilder8.AppendLine(ref handler);
			}
		}
	}

	private void AppendStatus<TCoordinate>(StringBuilder output, ChunkScale childScale, in StreamReportData<TCoordinate> report, System.Func<TCoordinate, WorldMapCoordinate> toWorldCoordinate) where TCoordinate : struct, IChunkCoordinate
	{
		output.AppendLine();
		switch (report.Status)
		{
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.Valid:
			output.AppendLine("Status: Valid to generate.");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.NotYetDetermined:
			output.AppendLine("Status: Not yet validated (still an unresolved potential stream).");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.TooShort:
			output.AppendLine("Status: Too short therefore invalid to generate.");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.InvalidStream:
			output.AppendLine("Status: Invalid to generate.");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.NearOutOfBoundsArea:
			output.AppendLine("Status: Invalid (too near an out-of-bounds area).");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.ByStrongerStreamChainSafeguard:
			output.AppendLine("Status: Overridden due to a lengthy chain of stronger streams that override eachother sequentially.");
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.ByLargerStream:
			AppendOverriddenBy(output, childScale, null, "a stronger same-scale stream", in report, toWorldCoordinate);
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.ByLargeScaleStream:
			AppendOverriddenBy(output, childScale, ChunkScale.Large, "a large-scale stream buffer zone", in report, toWorldCoordinate);
			return;
		case StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.ByMassiveScaleStream:
			AppendOverriddenBy(output, childScale, ChunkScale.Massive, "a massive-scale stream buffer zone", in report, toWorldCoordinate);
			return;
		}
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, output);
		handler.AppendLiteral("Status: ");
		handler.AppendFormatted(report.Status);
		output.AppendLine(ref handler);
	}

	private void AppendOverriddenBy<TCoordinate>(StringBuilder output, ChunkScale childScale, ChunkScale? overriderScale, string overriderDescription, in StreamReportData<TCoordinate> report, System.Func<TCoordinate, WorldMapCoordinate> toWorldCoordinate) where TCoordinate : struct, IChunkCoordinate
	{
		StringBuilder stringBuilder = output;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(56, 1, stringBuilder);
		handler.AppendLiteral("Status: Overridden (fully discarded, not truncated) by ");
		handler.AppendFormatted(overriderDescription);
		handler.AppendLiteral(".");
		stringBuilder2.AppendLine(ref handler);
		TCoordinate firstOverriddenAt = report.FirstOverriddenAt;
		TCoordinate drainCoordinateOfOverridingChunk = report.DrainCoordinateOfOverridingChunk;
		if (toWorldCoordinate != null)
		{
			WorldMapCoordinate worldMapCoordinate = toWorldCoordinate(firstOverriddenAt);
			stringBuilder = output;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(41, 4, stringBuilder);
			handler.AppendLiteral("  First override at X:");
			handler.AppendFormatted(firstOverriddenAt.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(firstOverriddenAt.Z);
			handler.AppendLiteral(" (world X:");
			handler.AppendFormatted(worldMapCoordinate.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(worldMapCoordinate.Z);
			handler.AppendLiteral(")");
			stringBuilder3.AppendLine(ref handler);
		}
		else
		{
			stringBuilder = output;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 2, stringBuilder);
			handler.AppendLiteral("  First override at X:");
			handler.AppendFormatted(firstOverriddenAt.X);
			handler.AppendLiteral(", Z:");
			handler.AppendFormatted(firstOverriddenAt.Z);
			stringBuilder4.AppendLine(ref handler);
		}
		if (!overriderScale.HasValue)
		{
			if (toWorldCoordinate != null)
			{
				WorldMapCoordinate worldMapCoordinate2 = toWorldCoordinate(drainCoordinateOfOverridingChunk);
				stringBuilder = output;
				StringBuilder stringBuilder5 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(44, 5, stringBuilder);
				handler.AppendLiteral("  By stream at X:");
				handler.AppendFormatted(drainCoordinateOfOverridingChunk.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(drainCoordinateOfOverridingChunk.Z);
				handler.AppendLiteral(" (world X:");
				handler.AppendFormatted(worldMapCoordinate2.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(worldMapCoordinate2.Z);
				handler.AppendLiteral(", flow: ");
				handler.AppendFormatted(report.TotalFlowOfOverridingChunk, "F2");
				handler.AppendLiteral(")");
				stringBuilder5.AppendLine(ref handler);
			}
			else
			{
				stringBuilder = output;
				StringBuilder stringBuilder6 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(30, 3, stringBuilder);
				handler.AppendLiteral("  By stream at X:");
				handler.AppendFormatted(drainCoordinateOfOverridingChunk.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(drainCoordinateOfOverridingChunk.Z);
				handler.AppendLiteral(" (flow: ");
				handler.AppendFormatted(report.TotalFlowOfOverridingChunk, "F2");
				handler.AppendLiteral(")");
				stringBuilder6.AppendLine(ref handler);
			}
		}
		else
		{
			int num = overriderScale.Value.BlockSize() / childScale.BlockSize();
			if (num <= 0)
			{
				num = 1;
			}
			int coarseDrainX = drainCoordinateOfOverridingChunk.X / num;
			int coarseDrainZ = drainCoordinateOfOverridingChunk.Z / num;
			string value = DescribeCoarseOverrider(overriderScale.Value, coarseDrainX, coarseDrainZ);
			if (toWorldCoordinate != null)
			{
				WorldMapCoordinate worldMapCoordinate3 = toWorldCoordinate(drainCoordinateOfOverridingChunk);
				stringBuilder = output;
				StringBuilder stringBuilder7 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(20, 3, stringBuilder);
				handler.AppendLiteral("  By ");
				handler.AppendFormatted(value);
				handler.AppendLiteral(" (world X:");
				handler.AppendFormatted(worldMapCoordinate3.X);
				handler.AppendLiteral(", Z:");
				handler.AppendFormatted(worldMapCoordinate3.Z);
				handler.AppendLiteral(")");
				stringBuilder7.AppendLine(ref handler);
			}
			else
			{
				stringBuilder = output;
				StringBuilder stringBuilder8 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder);
				handler.AppendLiteral("  By ");
				handler.AppendFormatted(value);
				stringBuilder8.AppendLine(ref handler);
			}
		}
	}

	private string DescribeCoarseOverrider(ChunkScale overriderScale, int coarseDrainX, int coarseDrainZ)
	{
		WatershedChunkStorage chunkStorage = watershedsMod.watershedGeneration.chunkStorage;
		switch (overriderScale)
		{
		case ChunkScale.Massive:
		{
			StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = chunkStorage.GetMassiveStreamSystem((X: coarseDrainX, Z: coarseDrainZ));
			if (massiveStreamSystem == null)
			{
				return $"massive stream at drain X:{coarseDrainX}, Z:{coarseDrainZ} (not currently in memory)";
			}
			return $"massive stream at drain X:{coarseDrainX}, Z:{coarseDrainZ} (flow {massiveStreamSystem.TotalFlow:F2}, length {massiveStreamSystem.MainStreamChunkCoordinatesContainer.Count}, status {massiveStreamSystem.Validation.Status})";
		}
		case ChunkScale.Large:
		{
			StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = chunkStorage.GetLargeStreamSystem((X: coarseDrainX, Z: coarseDrainZ));
			if (largeStreamSystem == null)
			{
				return $"large stream at drain X:{coarseDrainX}, Z:{coarseDrainZ} (not currently in memory)";
			}
			return $"large stream at drain X:{coarseDrainX}, Z:{coarseDrainZ} (flow {largeStreamSystem.TotalFlow:F2}, length {largeStreamSystem.MainStreamChunkCoordinatesContainer.Count}, status {largeStreamSystem.Validation.Status})";
		}
		default:
			return $"{overriderScale} stream at drain X:{coarseDrainX}, Z:{coarseDrainZ}";
		}
	}
}
