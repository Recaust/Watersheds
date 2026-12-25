using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;

namespace Watersheds.Commands;

public class MassiveScaleCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public TextCommandResult CmdMassiveChunkStreamPathingIterationMaps(TextCommandCallingArgs args)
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
				MapLayerDebugMassiveChunkStreamPathingIteration mapLayerDebugMassiveChunkStreamPathingIteration = new MapLayerDebugMassiveChunkStreamPathingIteration(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration, i);
				NoiseBase.Debug = true;
				mapLayerDebugMassiveChunkStreamPathingIteration.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, $"MassiveStreamPathingIteration{i}");
			}
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough massive chunks generated around the player for the stream pathing iteration debug maps to be created. Move around to generate enough chunks in the area for the maps.");
		}
		return TextCommandResult.Success("Massive-scale stream pathing iteration maps generated.");
	}

	public TextCommandResult CmdMassiveChunkFinalStreamPathMap(TextCommandCallingArgs args)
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
			MapLayerDebugMassiveChunkFinalStreamPath mapLayerDebugMassiveChunkFinalStreamPath = new MapLayerDebugMassiveChunkFinalStreamPath(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration);
			NoiseBase.Debug = true;
			mapLayerDebugMassiveChunkFinalStreamPath.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "MassiveFinalStreamPath");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough massive chunks generated around the player for the final stream path debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success("Massive-scale final stream path map generated.");
	}
}
