using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.Groundwater;
using Watersheds.Patches;
using Watersheds.Profiling;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.Commands;

public class UtilityCommands(WatershedsMod watershedsMod)
{
	public TextCommandResult CmdSmallChunkProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate chunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		if (watershedsMod.watershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk) != TryFindChunkResult.Found)
		{
			return TextCommandResult.Error($"No small chunk found at X:{chunkMapCoordinate.X}, Z:{chunkMapCoordinate.Z}");
		}
		return TextCommandResult.Success(watershedChunk.Profile.GetDetailedReport());
	}

	public TextCommandResult CmdLargeChunkProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ).ToLargeChunkCoordinate();
		LargeWatershedChunk large = watershedsMod.watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate.X, Z: largeChunkMapCoordinate.Z));
		if (large == null)
		{
			return TextCommandResult.Error($"No large chunk found at X:{largeChunkMapCoordinate.X}, Z:{largeChunkMapCoordinate.Z}");
		}
		return TextCommandResult.Success(large.Profile.GetDetailedReport());
	}

	public TextCommandResult CmdMassiveChunkProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		MassiveWatershedChunk massive = watershedsMod.watershedGeneration.chunkStorage.GetMassive((X: massiveChunkMapCoordinate.X, Z: massiveChunkMapCoordinate.Z));
		if (massive == null)
		{
			return TextCommandResult.Error($"No massive chunk found at X:{massiveChunkMapCoordinate.X}, Z:{massiveChunkMapCoordinate.Z}");
		}
		return TextCommandResult.Success(massive.Profile.GetDetailedReport());
	}

	public TextCommandResult CmdWatershedChunkProfiledGenTimeMap(TextCommandCallingArgs args)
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
			MapLayerDebugSmallChunkProfiledGenTime mapLayerDebugSmallChunkProfiledGenTime = new MapLayerDebugSmallChunkProfiledGenTime(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration);
			NoiseBase.Debug = true;
			mapLayerDebugSmallChunkProfiledGenTime.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "GenerationPerformanceMap");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough chunks generated around the player for the debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdLargeChunkProfiledGenTimeMap(TextCommandCallingArgs args)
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
			MapLayerDebugLargeChunkProfiledGenTime mapLayerDebugLargeChunkProfiledGenTime = new MapLayerDebugLargeChunkProfiledGenTime(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration);
			NoiseBase.Debug = true;
			mapLayerDebugLargeChunkProfiledGenTime.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "LargeChunkGenerationPerformanceMap");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough large chunks generated around the player for the debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdMassiveChunkProfiledGenTimeMap(TextCommandCallingArgs args)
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
			MapLayerDebugMassiveChunkProfiledGenTime mapLayerDebugMassiveChunkProfiledGenTime = new MapLayerDebugMassiveChunkProfiledGenTime(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration);
			NoiseBase.Debug = true;
			mapLayerDebugMassiveChunkProfiledGenTime.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "MassiveChunkGenerationPerformanceMap");
		}
		catch (ArgumentOutOfRangeException)
		{
			return TextCommandResult.Error("WatershedsMod: Not enough massive chunks generated around the player for the debug map to be created. Move around to generate enough chunks in the area for the map.");
		}
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdIterationNumberMap(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		MapLayerDebugSmallChunkIterationNumbers mapLayerDebugSmallChunkIterationNumbers = new MapLayerDebugSmallChunkIterationNumbers(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.watershedGeneration);
		NoiseBase.Debug = true;
		mapLayerDebugSmallChunkIterationNumbers.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS * 5, "iteration_number_map");
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdGroundwaterFlow(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		IServerPlayer serverPlayer = args.Caller.Player as IServerPlayer;
		if (serverPlayer?.Entity == null)
		{
			return TextCommandResult.Error("Player entity not found");
		}
		BlockPos asBlockPos = serverPlayer.Entity.Pos.AsBlockPos;
		int x = asBlockPos.X;
		int z = asBlockPos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(x, z);
		double chunkFlowMagnitude = GetChunkFlowMagnitude(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		double chunkFlowMagnitude2 = GetChunkFlowMagnitude(smallChunkMapCoordinate.X + 1, smallChunkMapCoordinate.Z);
		double chunkFlowMagnitude3 = GetChunkFlowMagnitude(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z + 1);
		double chunkFlowMagnitude4 = GetChunkFlowMagnitude(smallChunkMapCoordinate.X + 1, smallChunkMapCoordinate.Z + 1);
		int num = x - smallChunkMapCoordinate.X * 32;
		int num2 = z - smallChunkMapCoordinate.Z * 32;
		if (num < 0)
		{
			num += 32;
		}
		if (num2 < 0)
		{
			num2 += 32;
		}
		float num3 = (float)num / 31f;
		float num4 = (float)num2 / 31f;
		double a = Lerp(chunkFlowMagnitude, chunkFlowMagnitude2, num3);
		double b = Lerp(chunkFlowMagnitude3, chunkFlowMagnitude4, num3);
		double num5 = Lerp(a, b, num4);
		double gROUNDWATER_FLOW_THRESHOLD = WatershedsConfigAccess.GROUNDWATER_FLOW_THRESHOLD;
		int gROUNDWATER_MAX_DEPTH = WatershedsConfigAccess.GROUNDWATER_MAX_DEPTH;
		double num6 = Math.Min(num5 / gROUNDWATER_FLOW_THRESHOLD, 1.0);
		int value = ((num5 > 0.0) ? ((int)(num6 * (double)gROUNDWATER_MAX_DEPTH)) : 0);
		string text = "";
		IServerChunk chunk = watershedsMod.serverAPI.WorldManager.GetChunk(smallChunkMapCoordinate.X, 0, smallChunkMapCoordinate.Z);
		if (chunk != null)
		{
			object moddata = chunk.GetModdata("watershedGroundwater");
			if (moddata is byte[] data)
			{
				try
				{
					GroundwaterColumnData groundwaterColumnData = SerializerUtil.Deserialize<GroundwaterColumnData>(data);
					int num7 = num2 * 32 + num;
					int num8 = groundwaterColumnData.SurfaceY[num7];
					int num9 = groundwaterColumnData.GroundwaterDepth[num7];
					if (num9 <= 2)
					{
						text = $"\nStored Data:\n  Surface Y: {num8}\n  Stored depth: {num9} (no groundwater)\n  Player Y: {asBlockPos.Y}";
					}
					else
					{
						int num10 = num8 - 2;
						int num11 = num9 - 2;
						int num12 = num10 - num11;
						bool flag = asBlockPos.Y <= num10 && asBlockPos.Y > num12;
						text = $"\nStored Data:\n  Surface Y: {num8}\n  Stored depth: {num9} ({num11} groundwater blocks)\n  Groundwater zone: Y {num12 + 1} to {num10}\n  Player Y: {asBlockPos.Y} ({(flag ? "IN ZONE" : "outside zone")})";
					}
				}
				catch
				{
					text = "\n(Could not read stored groundwater data)";
				}
			}
		}
		string message = $"Groundwater Flow at ({x}, {z}):\nChunk: ({smallChunkMapCoordinate.X}, {smallChunkMapCoordinate.Z})\nLocal pos: ({num}, {num2})\nCorner flows:\n  NW (current): {chunkFlowMagnitude:F1}\n  NE (+X): {chunkFlowMagnitude2:F1}\n  SW (+Z): {chunkFlowMagnitude3:F1}\n  SE (+X+Z): {chunkFlowMagnitude4:F1}\nInterpolated flow: {num5:F1}\nFlow threshold: {gROUNDWATER_FLOW_THRESHOLD:F1}\nCalculated depth: {value} blocks" + text;
		return TextCommandResult.Success(message);
	}

	private double GetChunkFlowMagnitude(int chunkX, int chunkZ)
	{
		SmallChunkMapCoordinate chunkMapCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		if (watershedsMod.watershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk) != TryFindChunkResult.Found || watershedChunk == null)
		{
			return 0.0;
		}
		if (watershedChunk.Type.IsDrainType())
		{
			return 99999.0;
		}
		if (watershedChunk.WaterFlowData?.CurrentLastFlowStage != null)
		{
			return watershedChunk.WaterFlowData.CurrentLastFlowStage.Magnitude;
		}
		return 0.0;
	}

	private static double Lerp(double a, double b, double t)
	{
		return a + (b - a) * t;
	}

	public TextCommandResult CmdClearStreamMaps(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		try
		{
			watershedsMod.watershedGeneration.chunkStorage.ClearStreamMapCache();
			return TextCommandResult.Success("Stream map caches and streammap db cleared successfully.\nStream maps will regenerate from existing watershed data on next access.");
		}
		catch (Exception ex)
		{
			return TextCommandResult.Error("Failed to clear stream map cache: " + ex.Message);
		}
	}

	public static TextCommandResult CmdGlobalProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		try
		{
			WatershedsMod.Instance?.watershedGeneration?.WorkCoordinator?.UpdateCacheSizesForProfiler();
		}
		catch
		{
		}
		return TextCommandResult.Success(GlobalProfileReport.Build());
	}

	public static TextCommandResult CmdResetGlobalProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		GlobalWorkUnitProfiler.Reset();
		GlobalWorkCoordinatorProfiler.Reset();
		GlobalStreamMapProfiler.Reset();
		GlobalTerrainSampleProfiler.Reset();
		GCAllocationProfiler.Reset();
		GlobalMemoryCacheProfiler.Reset();
		return TextCommandResult.Success("Global profiling counters have been reset (work units, coordinator overhead, stream maps, terrain sampling, memory governance, and GC allocation tracking).");
	}

	public static TextCommandResult CmdCacheProfile(TextCommandCallingArgs args)
	{
		IPlayer player = args.Caller.Player;
		if (player != null && !player.HasPrivilege("admin") && !player.HasPrivilege("root"))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		return TextCommandResult.Success(GlobalMemoryCacheProfiler.GetReport());
	}

	public static TextCommandResult CmdGCProfile(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		return TextCommandResult.Success(GCAllocationProfiler.GetReport());
	}

	public static TextCommandResult CmdGCSnapshot(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		GCAllocationProfiler.TakeSnapshot();
		return TextCommandResult.Success("GC snapshot taken. Use /watersheds gcprofile to view accumulated data.");
	}

	public TextCommandResult CmdOceanMapOpacity(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2);
		int chunkRegionSizeInChunks = MagicNum.ChunkRegionSizeInChunks;
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / chunkRegionSizeInChunks, smallChunkMapCoordinate.Z / chunkRegionSizeInChunks);
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X % chunkRegionSizeInChunks, smallChunkMapCoordinate.Z % chunkRegionSizeInChunks);
		int regionSize = watershedsMod.serverAPI.WorldManager.RegionSize;
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, 5, TerraGenConfig.oceanMapScale, watershedsMod.OceanDepthGenerator, "ocean");
		Mapping.RegionMapCorners regionMapCorners = new Mapping.RegionMapCorners(regionMap, chunkRegionSizeInChunks, chunkInRegionCoordinate);
		int num3 = num - smallChunkMapCoordinate.X * 32;
		int num4 = num2 - smallChunkMapCoordinate.Z * 32;
		float num5 = 1f / 32f;
		float num6 = GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)num3 * num5, (float)num4 * num5);
		string value;
		if (num6 < 1f)
		{
			value = "Land (no ocean)";
		}
		else if (num6 > 254f)
		{
			value = "Full ocean";
		}
		else
		{
			value = ((!(num6 < 128f)) ? "Mostly ocean (coastal)" : "Mostly land (coastal)");
		}
		return TextCommandResult.Success($"Ocean opacity at player position:\n  World pos: X:{num}, Z:{num2}\n  Chunk: X:{smallChunkMapCoordinate.X}, Z:{smallChunkMapCoordinate.Z}\n  Block in chunk: X:{num3}, Z:{num4}\n  Corner values: UL:{regionMapCorners.UpLeft}, UR:{regionMapCorners.UpRight}, BL:{regionMapCorners.BotLeft}, BR:{regionMapCorners.BotRight}\n  Ocean opacity (interpolated): {num6:F1}/255\n  Interpretation: {value}");
	}

	public TextCommandResult CmdQueueStatus(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		try
		{
			string queueStatusSummary = watershedsMod.watershedGeneration.WorkCoordinator.GetQueueStatusSummary();
			return TextCommandResult.Success(queueStatusSummary);
		}
		catch (Exception ex)
		{
			return TextCommandResult.Error("Failed to get queue status: " + ex.Message);
		}
	}

	public TextCommandResult CmdCoastalMapOpacity(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		if (!WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			return TextCommandResult.Success("Coastal Erosion slope is disabled in config.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		SmallChunkMapCoordinate chunkCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2);
		int chunkRegionSizeInChunks = MagicNum.ChunkRegionSizeInChunks;
		MapCoordinate regionCoordinate = new MapCoordinate(chunkCoordinate.X / chunkRegionSizeInChunks, chunkCoordinate.Z / chunkRegionSizeInChunks);
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(chunkCoordinate.X % chunkRegionSizeInChunks, chunkCoordinate.Z % chunkRegionSizeInChunks);
		int cOASTAL_EROSION_SLOPE_BLUR_RADIUS = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS;
		int regionSize = watershedsMod.serverAPI.WorldManager.RegionSize;
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, cOASTAL_EROSION_SLOPE_BLUR_RADIUS, TerraGenConfig.oceanMapScale, watershedsMod.CoastalGenerator, "coastal");
		Mapping.RegionMapCorners regionMapCorners = new Mapping.RegionMapCorners(regionMap, chunkRegionSizeInChunks, chunkInRegionCoordinate);
		int num3 = num - chunkCoordinate.X * 32;
		int num4 = num2 - chunkCoordinate.Z * 32;
		float num5 = 1f / 32f;
		float num6 = GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)num3 * num5, (float)num4 * num5);
		float num7 = num6 / 255f;
		float cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE;
		float cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE;
		float cOASTAL_EROSION_SLOPE_INLAND_MAX_RAISING = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_INLAND_MAX_RAISING;
		float cOASTAL_EROSION_SLOPE_MAX_LOWERING = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_MAX_LOWERING;
		string value;
		if (num7 >= cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE)
		{
			value = "Coastal zone (full lowering)";
		}
		else if (num7 >= cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE)
		{
			value = "Transition zone (lowering fading in)";
		}
		else
		{
			value = ((!(num7 > 0f)) ? "Inland (full raising)" : "Inland zone (raising fading out)");
		}
		float num8 = TerrainGenerationLib.CalcCoastalErosionSlopeDistortion(num7);
		var (num9, num10, value2) = GetCoastalBlacklistFadeoutAt(chunkCoordinate, num3, num4, num8);
		return TextCommandResult.Success($"Coastal map at player position:\n  World pos: X:{num}, Z:{num2}\n  Coastal opacity: {num6:F1}/255 ({num7 * 100f:F1}%)\n  Zone: {value}\nCoastal Distortion:\n  Distortion before blacklist: {num8:F1} blocks ({((num8 < 0f) ? "raising" : ((num8 > 0f) ? "lowering" : "neutral"))})\n  Landform blacklist fadeout: {num9 * 100f:F0}%{value2}\n  Effective distortion: {num10:F1} blocks ({((num10 < 0f) ? "raising" : ((num10 > 0f) ? "lowering" : "neutral"))})\n  Max lowering: {cOASTAL_EROSION_SLOPE_MAX_LOWERING:F1} blocks\n  Max raising: {cOASTAL_EROSION_SLOPE_INLAND_MAX_RAISING:F1} blocks\nConfig:\n  Blur: {cOASTAL_EROSION_SLOPE_BLUR_RADIUS}, Max lower: {cOASTAL_EROSION_SLOPE_MAX_LOWERING}, Max raise: {cOASTAL_EROSION_SLOPE_INLAND_MAX_RAISING}\n  Lowering %: {cOASTAL_EROSION_SLOPE_COASTLINE_PERCENTILE * 100f:F0}%, Lift %: {cOASTAL_EROSION_SLOPE_INLAND_LIFT_PERCENTILE * 100f:F0}%");
	}

	private (float BlacklistWeight, float EffectiveDistortion, string Note) GetCoastalBlacklistFadeoutAt(SmallChunkMapCoordinate chunkCoordinate, int blockInChunkX, int blockInChunkZ, float rawDistortion)
	{
		WatershedsGenTerra watershedsGenTerra = watershedsMod.watershedsGenTerra;
		if (watershedsGenTerra == null)
		{
			return (BlacklistWeight: 0f, EffectiveDistortion: rawDistortion, Note: " (terrain generator not ready)");
		}
		try
		{
			TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(chunkCoordinate, watershedsGenTerra.RegionChunkSize, watershedsGenTerra.RegionSize, watershedsGenTerra.LandformMapByRegion, watershedsGenTerra.RegionMapSize, watershedsGenTerra.landforms, watershedsGenTerra.NumberOfOctaves, 32);
			MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(blockInChunkX, blockInChunkZ);
			float coastalBlacklistedLandformWeight = TerrainGenerationLib.GetCoastalBlacklistedLandformWeight(context, blockColumnInChunkCoordinate);
			return (BlacklistWeight: coastalBlacklistedLandformWeight, EffectiveDistortion: rawDistortion * (1f - coastalBlacklistedLandformWeight), Note: string.Empty);
		}
		catch (Exception ex)
		{
			return (BlacklistWeight: 0f, EffectiveDistortion: rawDistortion, Note: " (unavailable: " + ex.Message + ")");
		}
	}

	public TextCommandResult CmdRegenerateAllClimateMaps(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		MapLayerBase mapLayerBase = watershedsMod.watershedsGenMaps?.climateGen;
		if (mapLayerBase == null)
		{
			return TextCommandResult.Error("Climate generator not initialized. WatershedsGenMaps may not have run InitWorldGen yet.");
		}
		int regionSize = watershedsMod.serverAPI.WorldManager.RegionSize;
		int num = 2;
		int num2 = regionSize / TerraGenConfig.climateMapScale;
		Dictionary<long, IMapRegion> allLoadedMapRegions = watershedsMod.serverAPI.WorldManager.AllLoadedMapRegions;
		if (allLoadedMapRegions == null || allLoadedMapRegions.Count == 0)
		{
			return TextCommandResult.Error("No map regions are currently loaded.");
		}
		int num3 = 0;
		int num4 = 0;
		foreach (KeyValuePair<long, IMapRegion> item in allLoadedMapRegions)
		{
			long key = item.Key;
			IMapRegion value = item.Value;
			if (value == null)
			{
				num4++;
				continue;
			}
			Vec3i vec3i = watershedsMod.serverAPI.WorldManager.MapRegionPosFromIndex2D(key);
			int x = vec3i.X;
			int z = vec3i.Z;
			try
			{
				int[] data;
				lock (mapLayerBase)
				{
					data = mapLayerBase.GenLayer(x * num2 - num, z * num2 - num, num2 + 2 * num, num2 + 2 * num);
				}
				value.ClimateMap.Data = data;
				value.ClimateMap.Size = num2 + 2 * num;
				value.ClimateMap.TopLeftPadding = num;
				value.ClimateMap.BottomRightPadding = num;
				value.DirtyForSaving = true;
				num3++;
			}
			catch (Exception ex)
			{
				watershedsMod.serverAPI.Logger.Warning($"Failed to regenerate climate for region ({x}, {z}): {ex.Message}");
				num4++;
			}
		}
		string text = $"Climate maps regenerated for {num3} loaded regions.";
		if (num4 > 0)
		{
			text += $"\n{num4} regions failed to update.";
		}
		text += "\n\nNote: Existing terrain blocks are unchanged.\nImmediate effects on:\n  - Player body temperature\n  - Crop growth rates\n  - Beehive activity\n  - Ice/snow melting (random ticks)\n  - Entity spawn conditions\n\nUse /wgen regen to also regenerate terrain.";
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdRiverChunk(TextCommandCallingArgs args)
	{
		if (!WatershedsMod.IsRiversLoaded)
		{
			return TextCommandResult.Error("Rivers mod is not loaded.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		RiversCompatibility.RiverChunkDiagnostics riverDiagnostics = RiversCompatibility.GetRiverDiagnostics(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
		string text = $"River chunk info at X:{smallChunkMapCoordinate.X}, Z:{smallChunkMapCoordinate.Z}\n";
		text += $"  Has river (cached): {riverDiagnostics.HasRiver}\n";
		text += $"  Has segments (spatial query): {riverDiagnostics.HasSegments}\n";
		if (riverDiagnostics.HasSegments)
		{
			text += $"  Segments near chunk: {riverDiagnostics.SegmentCount}\n";
			text += $"  River total nodes: {riverDiagnostics.TotalNodes}\n";
			text += $"  Downstream: {riverDiagnostics.DownstreamNodes} nodes (~{riverDiagnostics.DownstreamChunks} chunks)\n";
			text += $"  Upstream: {riverDiagnostics.UpstreamNodes} nodes (~{riverDiagnostics.UpstreamChunks} chunks)\n";
			float riverWidthAtChunk = RiversCompatibility.GetRiverWidthAtChunk(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
			int value = RiversCompatibility.MaxStreamLengthForRiverDrainChunk(smallChunkMapCoordinate.X, smallChunkMapCoordinate.Z);
			text += $"  River width at chunk: {riverWidthAtChunk:F1} blocks\n";
			text += $"  Max stream length for this width: {value} chunks";
		}
		else
		{
			text += "  No river segments found near this chunk.";
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdRiverBlockDebug(TextCommandCallingArgs args)
	{
		if (!WatershedsMod.IsRiversLoaded)
		{
			return TextCommandResult.Error("Rivers mod is not loaded.");
		}
		if (!(watershedsMod.api is ICoreServerAPI coreServerAPI))
		{
			return TextCommandResult.Error("Server API not available.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		int num3 = (int)pos.Y;
		int num4 = num / 32;
		int num5 = num2 / 32;
		int num6 = num - num4 * 32;
		int num7 = num2 - num5 * 32;
		int num8 = num7 * 32 + num6;
		int mapSizeY = coreServerAPI.WorldManager.MapSizeY;
		int seaLevel = WatershedsMod.SeaLevel;
		string text = $"=== River Block Debug at X:{num}, Z:{num2} (Player Y:{num3}) ===\n";
		text += $"Chunk: X:{num4}, Z:{num5} | Local: X:{num6}, Z:{num7} | MapIndex: {num8}\n";
		text += $"SeaLevel: {seaLevel} | MapSizeY: {mapSizeY}\n\n";
		text += "--- Spatial Query (live computation) ---\n";
		RiverTerrainInfluence riverTerrainInfluenceAtWorldPosition = RiversCompatibility.GetRiverTerrainInfluenceAtWorldPosition(num, num2);
		text += $"  RiverLerp: {riverTerrainInfluenceAtWorldPosition.RiverLerp:F6}\n";
		text += $"  IsInsideChannel: {riverTerrainInfluenceAtWorldPosition.IsInsideChannel}\n";
		text += $"  BankFactor: {riverTerrainInfluenceAtWorldPosition.BankFactor:F6}\n\n";
		text += "--- Cached Chunk River Data (from terrain gen) ---\n";
		RiverColumnInfluence[] cachedRiverInfluence = RiversCompatibility.GetCachedRiverInfluence(num4, num5);
		if (cachedRiverInfluence != null && num8 < cachedRiverInfluence.Length)
		{
			RiverColumnInfluence influence = cachedRiverInfluence[num8];
			text += $"  RiverDistance: {influence.RiverDistance:F4}\n";
			text += $"  BankFactor: {influence.BankFactor:F6}\n";
			text += $"  RiverLerp: {influence.RiverLerp:F6}\n";
			text += $"  FlowVector: ({influence.FlowVectorX:F4}, {influence.FlowVectorZ:F4})\n";
			text += "\n--- Carve Range (ShouldBeCarved) ---\n";
			int num9 = mapSizeY - seaLevel;
			int num10 = (int)(influence.BankFactor * (double)num9);
			text += $"  aboveSeaLevel (mapSizeY - seaLevel): {num9}\n";
			text += $"  bankFactorBlocks (BankFactor * aboveSeaLevel): {num10}\n";
			int num11 = seaLevel - num10;
			int num12 = seaLevel + num10;
			text += $"  Carve bottom (seaLevel - bankFactorBlocks): {num11}\n";
			text += $"  Carve top (seaLevel + bankFactorBlocks): {num12}\n";
			text += $"  Inside channel (RiverDistance <= 0): {influence.RiverDistance <= 0.0}\n";
			text += "\n--- ShouldBeCarved at key Y positions ---\n";
			int num13 = Math.Max(1, num11 - 5);
			int num14 = Math.Min(mapSizeY - 2, num12 + 5);
			for (int i = num13; i <= num14; i++)
			{
				bool flag = RiversCompatibility.ShouldBeCarved(in influence, i, seaLevel, mapSizeY);
				string value = ((i == num3) ? " <-- player" : "");
				string value2 = ((i == seaLevel) ? " [SEA LEVEL]" : "");
				text += $"  Y={i}: {(flag ? "CARVE" : "skip")}{value}{value2}\n";
			}
		}
		else
		{
			text += "  No cached river influence found for this chunk.\n";
			text += "  (Chunk may not have been generated with river compat enabled)\n";
		}
		text += "\n--- Chunk Moddata (riverDistance) ---\n";
		IWorldChunk chunk = coreServerAPI.World.BlockAccessor.GetChunk(num4, 0, num5);
		if (chunk?.MapChunk != null)
		{
			ushort[] moddata = chunk.MapChunk.GetModdata<ushort[]>("riverDistance");
			text = ((moddata == null || num8 >= moddata.Length) ? (text + "  riverDistance moddata: " + ((moddata == null) ? "NOT SET" : "set but index out of range") + "\n") : (text + $"  riverDistance[{num8}]: {moddata[num8]}\n"));
			if (num8 < chunk.MapChunk.WorldGenTerrainHeightMap.Length)
			{
				text += $"  WorldGenTerrainHeightMap: {chunk.MapChunk.WorldGenTerrainHeightMap[num8]}\n";
				text += $"  RainHeightMap: {chunk.MapChunk.RainHeightMap[num8]}\n";
			}
		}
		else
		{
			text += "  Chunk not loaded.\n";
		}
		text += "\n--- Actual Blocks (around player Y) ---\n";
		IBlockAccessor blockAccessor = coreServerAPI.World.BlockAccessor;
		int num15 = Math.Max(1, num3 - 10);
		int num16 = Math.Min(mapSizeY - 2, num3 + 10);
		BlockPos blockPos = new BlockPos(num, 0, num2);
		for (int num17 = num16; num17 >= num15; num17--)
		{
			blockPos.Y = num17;
			Block block = blockAccessor.GetBlock(blockPos);
			Block block2 = blockAccessor.GetBlock(blockPos, 2);
			string value3 = ((block.Id == 0) ? "air" : $"{block.Code?.ToShortString() ?? "?"} (id:{block.Id})");
			string value4 = ((block2 != null && block2.Id != 0) ? (" | fluid: " + (block2.Code?.ToShortString() ?? "?")) : "");
			string value5 = ((num17 == num3) ? " <-- player" : "");
			string value6 = ((num17 == seaLevel) ? " [SEA LEVEL]" : "");
			text += $"  Y={num17}: {value3}{value4}{value5}{value6}\n";
		}
		return TextCommandResult.Success(text);
	}
}
