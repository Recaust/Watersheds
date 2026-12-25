using System;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.Commands;

public class LargeScaleCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public TextCommandResult CmdLargeChunkInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2);
		LargeChunkMapCoordinate largeChunkMapCoordinate = smallChunkMapCoordinate.ToLargeChunkCoordinate();
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(40, 2, stringBuilder2);
		handler.AppendLiteral("Large Chunk Info at World Position (");
		handler.AppendFormatted(num);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(num2);
		handler.AppendLiteral("):");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 2, stringBuilder2);
		handler.AppendLiteral("Large Chunk Coordinate: (");
		handler.AppendFormatted(largeChunkMapCoordinate.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(largeChunkMapCoordinate.Z);
		handler.AppendLiteral(")");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 2, stringBuilder2);
		handler.AppendLiteral("Small Chunk Coordinate: (");
		handler.AppendFormatted(smallChunkMapCoordinate.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(smallChunkMapCoordinate.Z);
		handler.AppendLiteral(")");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder.AppendLine();
		LargeWatershedChunk largeWatershedChunk = watershedsMod.watershedGeneration.EnsureLargeChunkAtStage(largeChunkMapCoordinate.X, largeChunkMapCoordinate.Z, GenerationStage.LargeDrainPressure);
		if (largeWatershedChunk == null)
		{
			stringBuilder.AppendLine("ERROR: Large chunk is out of bounds or failed to generate");
			return TextCommandResult.Success(stringBuilder.ToString());
		}
		stringBuilder.AppendLine("Large Chunk Status: Found");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
		handler.AppendLiteral("Last Completed Stage: ");
		handler.AppendFormatted(largeWatershedChunk.LastCompletedStageGroup);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder.AppendLine();
		if (largeWatershedChunk.SlopeSampleData != null)
		{
			SlopeSampleData slopeSampleData = largeWatershedChunk.SlopeSampleData;
			stringBuilder.AppendLine("=== Large Chunk Slope Sample Data ===");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
			handler.AppendLiteral("Slope Direction: ");
			handler.AppendFormatted(Mapping.DegreeAngleToOrdinalDirection(slopeSampleData.SlopeSampleFlowStage.Slope.DegreesAngle));
			stringBuilder7.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder2);
			handler.AppendLiteral("Slope Angle: ");
			handler.AppendFormatted(slopeSampleData.SlopeSampleFlowStage.Slope.DegreesAngle, "F2");
			handler.AppendLiteral("°");
			stringBuilder8.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
			handler.AppendLiteral("Slope Magnitude: ");
			handler.AppendFormatted(slopeSampleData.SlopeSampleFlowStage.Slope.Magnitude, "F2");
			stringBuilder9.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder10 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder2);
			handler.AppendLiteral("Median Height: ");
			handler.AppendFormatted(slopeSampleData.SlopeSampleFlowStage.Slope.Height);
			stringBuilder10.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder2);
			handler.AppendLiteral("Height Range: ");
			handler.AppendFormatted(slopeSampleData.HeightRange);
			stringBuilder11.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder12 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
			handler.AppendLiteral("Terrain Too Rough: ");
			handler.AppendFormatted(slopeSampleData.IsTerrainTooRoughForStreams);
			stringBuilder12.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder13 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder2);
			handler.AppendLiteral("Lowest Point: (");
			handler.AppendFormatted(slopeSampleData.LowestSampledPointOnChunk.X);
			handler.AppendLiteral(", ");
			handler.AppendFormatted(slopeSampleData.LowestSampledPointOnChunk.Z);
			handler.AppendLiteral(")");
			stringBuilder13.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("No slope sample data (chunk not at SlopeSample stage)");
		}
		stringBuilder.AppendLine();
		if (largeWatershedChunk.DrainPressureData != null)
		{
			DrainPressureData drainPressureData = largeWatershedChunk.DrainPressureData;
			stringBuilder.AppendLine("=== Large Chunk Drain Pressure Data ===");
			if (drainPressureData.ClosestDrainChunk.HasValue)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder14 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder2);
				handler.AppendLiteral("Closest Drain: (");
				handler.AppendFormatted(drainPressureData.ClosestDrainChunk.Value.Coordinate.X);
				handler.AppendLiteral(", ");
				handler.AppendFormatted(drainPressureData.ClosestDrainChunk.Value.Coordinate.Z);
				handler.AppendLiteral(")");
				stringBuilder14.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder15 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
				handler.AppendLiteral("Distance to Drain: ");
				handler.AppendFormatted(drainPressureData.ClosestDrainChunk.Value.DistanceAway);
				handler.AppendLiteral(" chunks");
				stringBuilder15.AppendLine(ref handler);
			}
			else
			{
				stringBuilder.AppendLine("No nearby drain found (or this IS a drain)");
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder16 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
			handler.AppendLiteral("Drain Pressure Direction: ");
			handler.AppendFormatted(Mapping.DegreeAngleToOrdinalDirection(drainPressureData.DrainchunkPressureFlowStage.Slope.DegreesAngle));
			stringBuilder16.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder17 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
			handler.AppendLiteral("Drain Pressure Angle: ");
			handler.AppendFormatted(drainPressureData.DrainchunkPressureFlowStage.Slope.DegreesAngle, "F2");
			handler.AppendLiteral("°");
			stringBuilder17.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder18 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
			handler.AppendLiteral("Drain Pressure Magnitude: ");
			handler.AppendFormatted(drainPressureData.DrainchunkPressureFlowStage.Slope.Magnitude, "F2");
			stringBuilder18.AppendLine(ref handler);
		}
		else
		{
			stringBuilder.AppendLine("No drain pressure data (chunk not at DrainPressure stage)");
		}
		return TextCommandResult.Success(stringBuilder.ToString());
	}

	public TextCommandResult CmdLargeChunkContainedSmallChunks(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ).ToLargeChunkCoordinate();
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(41, 2, stringBuilder2);
		handler.AppendLiteral("Large Chunk (");
		handler.AppendFormatted(largeChunkMapCoordinate.X);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(largeChunkMapCoordinate.Z);
		handler.AppendLiteral(") contains 4 small chunks:");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine();
		SmallChunkMapCoordinate[] containedSmallChunks = largeChunkMapCoordinate.GetContainedSmallChunks();
		for (int i = 0; i < containedSmallChunks.Length; i++)
		{
			SmallChunkMapCoordinate smallChunkMapCoordinate = containedSmallChunks[i];
			string value = i switch
			{
				0 => "Northwest", 
				1 => "Northeast", 
				2 => "Southwest", 
				3 => "Southeast", 
				_ => "Unknown", 
			};
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 3, stringBuilder2);
			handler.AppendFormatted(value);
			handler.AppendLiteral(": (");
			handler.AppendFormatted(smallChunkMapCoordinate.X);
			handler.AppendLiteral(", ");
			handler.AppendFormatted(smallChunkMapCoordinate.Z);
			handler.AppendLiteral(")");
			stringBuilder4.AppendLine(ref handler);
			SmallWatershedChunk smallWatershedChunk = watershedsMod.watershedGeneration.EnsureSmallChunkAtStage(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z, GenerationStage.SmallSlopeSample);
			if (smallWatershedChunk != null)
			{
				if (smallWatershedChunk.SlopeSampleData != null)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder5 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(13, 2, stringBuilder2);
					handler.AppendLiteral("  Slope: ");
					handler.AppendFormatted(Mapping.DegreeAngleToOrdinalDirection(smallWatershedChunk.SlopeSampleData.SlopeSampleFlowStage.Slope.DegreesAngle));
					handler.AppendLiteral(" ");
					handler.AppendLiteral("(");
					handler.AppendFormatted(smallWatershedChunk.SlopeSampleData.SlopeSampleFlowStage.Slope.DegreesAngle, "F1");
					handler.AppendLiteral("°)");
					stringBuilder5.AppendLine(ref handler);
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder6 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder2);
					handler.AppendLiteral("  Height Range: ");
					handler.AppendFormatted(smallWatershedChunk.SlopeSampleData.HeightRange);
					stringBuilder6.AppendLine(ref handler);
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder7 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
					handler.AppendLiteral("  Type: ");
					handler.AppendFormatted(smallWatershedChunk.Type);
					stringBuilder7.AppendLine(ref handler);
				}
			}
			else
			{
				stringBuilder.AppendLine("  Status: Not generated");
			}
			stringBuilder.AppendLine();
		}
		return TextCommandResult.Success(stringBuilder.ToString());
	}

	public TextCommandResult CmdLargeChunkFlowIterationMaps(TextCommandCallingArgs args)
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
			for (int i = 0; i <= WatershedsConfigAccess.FINAL_WATERFLOW_STAGE_INDEX; i++)
			{
				MapLayerDebugLargeChunkFlowIteration mapLayerDebugLargeChunkFlowIteration = new MapLayerDebugLargeChunkFlowIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, i);
				NoiseBase.Debug = true;
				mapLayerDebugLargeChunkFlowIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, $"LargeFlowMapOnIteration{i}");
			}
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough large chunks generated around the player for the waterflow iteration debug maps to be created. Move around to generate enough chunks in the area for the maps.");
		}
		return TextCommandResult.Success("Large-scale flow iteration maps generated.");
	}

	public TextCommandResult CmdLargeChunkStreamPathingIterationMaps(TextCommandCallingArgs args)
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
				MapLayerDebugLargeChunkStreamPathingIteration mapLayerDebugLargeChunkStreamPathingIteration = new MapLayerDebugLargeChunkStreamPathingIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, i, drawFinalStreamPathInstead: false);
				NoiseBase.Debug = true;
				mapLayerDebugLargeChunkStreamPathingIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, $"LargeStreamPathingIteration{i}");
			}
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough large chunks generated around the player for the stream pathing iteration debug maps to be created. Move around to generate enough chunks in the area for the maps.");
		}
		return TextCommandResult.Success("Large-scale stream pathing iteration maps generated.");
	}

	public TextCommandResult CmdLargeChunkStreamPathingFinalMap(TextCommandCallingArgs args)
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
			MapLayerDebugLargeChunkStreamPathingIteration mapLayerDebugLargeChunkStreamPathingIteration = new MapLayerDebugLargeChunkStreamPathingIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, 0, drawFinalStreamPathInstead: true);
			NoiseBase.Debug = true;
			mapLayerDebugLargeChunkStreamPathingIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "LargeStreamPathingFinal");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough large chunks generated around the player for the final stream path debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success("Large-scale final stream path map generated.");
	}
}
