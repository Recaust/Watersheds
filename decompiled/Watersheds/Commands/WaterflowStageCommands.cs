using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.Commands;

public class WaterflowStageCommands(WatershedsMod watershedsMod)
{
	public TextCommandResult CmdWatershedFlowIterationMaps(TextCommandCallingArgs args)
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
				MapLayerDebugSmallChunkFlowIteration mapLayerDebugSmallChunkFlowIteration = new MapLayerDebugSmallChunkFlowIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, i);
				NoiseBase.Debug = true;
				mapLayerDebugSmallChunkFlowIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, $"FlowMapOnIteration{i}");
			}
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough chunks generated around the player for the waterflow iteration debug maps to be created. Move around to generate enough chunks in the area for the maps.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdChunkDisplayInitialFlow(TextCommandCallingArgs args)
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
		return TextCommandResult.Success($"SmallWatershedChunk initial flow magnitude:{smallWatershedChunk.TerrainSampleStage.Magnitude}");
	}

	public TextCommandResult CmdChunkDisplayAllFlow(TextCommandCallingArgs args)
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
		if (smallWatershedChunk.WaterFlowData == null)
		{
			return TextCommandResult.Success($"Chunk at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z} has no water flow data (it stopped below the WaterFlow stage).");
		}
		string text = "";
		for (int i = 0; i < smallWatershedChunk.WaterFlowData.FlowStageCount; i++)
		{
			smallWatershedChunk.WaterFlowData.TryGetFlowStage(i, out var stage);
			text += $"{Environment.NewLine}Iteration {i}: {stage.Magnitude}";
		}
		return TextCommandResult.Success("Flow iterations for this chunk: " + text);
	}
}
