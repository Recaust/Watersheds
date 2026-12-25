using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.Patches;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Large;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Massive;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages.Small;

namespace Watersheds.Commands;

public class SlopeSampleStageCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public TextCommandResult CmdWatershedMap(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		MapLayerDebugSmallChunkSlopes mapLayerDebugSmallChunkSlopes = new MapLayerDebugSmallChunkSlopes(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.terrainSampler);
		NoiseBase.Debug = true;
		mapLayerDebugSmallChunkSlopes.DebugDrawBitmap(DebugDrawMode.RGB, x, z, WatershedsConfigAccess.DEBUG_MAP_RESOLUTION_IN_PIXELS, "slopemap");
		return TextCommandResult.Success();
	}

	public TextCommandResult CmdSmallChunkGenRawSlopeInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate chunkCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		RawSlopeGenerationResult value = SmallSlopeSampleStage.TryGenerateRawChunkSlope(chunkCoordinate, watershedsMod.terrainSampler).Value;
		Slope chunkSlope = value.ChunkSlope;
		string value2 = ((!value.IsTerrainRough) ? "terrain is smooth enough for a stream path." : "terrain is too rough for a stream path.");
		return TextCommandResult.Success($"Raw slope vector for the small chunk (32x32) at X:{chunkCoordinate.X}, Z:{chunkCoordinate.Z}, {Environment.NewLine}angle: ({Mapping.DegreeAngleToOrdinalDirection(chunkSlope.DegreesAngle)}){chunkSlope.DegreesAngle}, {Environment.NewLine}length: {chunkSlope.Magnitude}, {Environment.NewLine}origin height:{chunkSlope.Height}, {Environment.NewLine}height range: {value.HeightRange}, {Environment.NewLine}roughness (RMSE): {value.RoughnessRMSE:F2} (threshold: {WatershedsConfigAccess.SMALL_CHUNK_ROUGHNESS_THRESHOLD}), {Environment.NewLine}{value2}");
	}

	public TextCommandResult CmdLargeChunkGenRawSlopeInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		LargeChunkMapCoordinate chunkCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ).ToLargeChunkCoordinate();
		int seed = watershedsMod.api.World.Seed;
		RawSlopeGenerationResult value = LargeSlopeSampleStage.TryGenerateRawLargeChunkSlope(chunkCoordinate, watershedsMod.terrainSampler, seed).Value;
		Slope chunkSlope = value.ChunkSlope;
		string value2 = ((!value.IsTerrainRough) ? "terrain is smooth enough for a stream path." : "terrain is too rough for a stream path.");
		return TextCommandResult.Success($"Raw slope vector for the large chunk (64x64) at X:{chunkCoordinate.X}, Z:{chunkCoordinate.Z}, {Environment.NewLine}angle: ({Mapping.DegreeAngleToOrdinalDirection(chunkSlope.DegreesAngle)}){chunkSlope.DegreesAngle}, {Environment.NewLine}length: {chunkSlope.Magnitude}, {Environment.NewLine}origin height:{chunkSlope.Height}, {Environment.NewLine}height range: {value.HeightRange}, {Environment.NewLine}roughness (RMSE): {value.RoughnessRMSE:F2} (threshold: {WatershedsConfigAccess.LARGE_CHUNK_ROUGHNESS_THRESHOLD}), {Environment.NewLine}{value2}");
	}

	public TextCommandResult CmdMassiveChunkGenRawSlopeInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		MassiveChunkMapCoordinate chunkCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		int seed = watershedsMod.api.World.Seed;
		RawSlopeGenerationResult value = MassiveSlopeSampleStage.TryGenerateRawMassiveChunkSlope(chunkCoordinate, watershedsMod.terrainSampler, seed).Value;
		Slope chunkSlope = value.ChunkSlope;
		string value2 = ((!value.IsTerrainRough) ? "terrain is smooth enough for a stream path." : "terrain is too rough for a stream path.");
		return TextCommandResult.Success($"Raw slope vector for the massive chunk (128x128) at X:{chunkCoordinate.X}, Z:{chunkCoordinate.Z}, {Environment.NewLine}angle: ({Mapping.DegreeAngleToOrdinalDirection(chunkSlope.DegreesAngle)}){chunkSlope.DegreesAngle}, {Environment.NewLine}length: {chunkSlope.Magnitude}, {Environment.NewLine}origin height:{chunkSlope.Height}, {Environment.NewLine}height range: {value.HeightRange}, {Environment.NewLine}roughness (RMSE): {value.RoughnessRMSE:F2} (threshold: {WatershedsConfigAccess.MASSIVE_CHUNK_ROUGHNESS_THRESHOLD}), {Environment.NewLine}{value2}");
	}

	public TextCommandResult CmdPreWatershedsColumnHeight(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		WorldMapCoordinate playerWorldCoordinate = new WorldMapCoordinate(x, z);
		int preWatershedsBlockColumnHeight = watershedsMod.watershedsGenTerra.GetPreWatershedsBlockColumnHeight(playerWorldCoordinate);
		return TextCommandResult.Success($"Highest block pre-watersheds at X:{playerWorldCoordinate.X}, Z:{playerWorldCoordinate.Z} is Y:{preWatershedsBlockColumnHeight}.");
	}

	public TextCommandResult CmdPostStreamPreGenBlockLayersColumnHeight(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		WorldMapCoordinate playerWorldCoordinate = new WorldMapCoordinate(x, z);
		int postStreamBlockColumnHeight = watershedsMod.watershedsGenTerra.GetPostStreamBlockColumnHeight(playerWorldCoordinate, WatershedsMod.Instance.watershedGeneration);
		return TextCommandResult.Success($"Highest post-stream block at X:{playerWorldCoordinate.X}, Z:{playerWorldCoordinate.Z} is Y:{postStreamBlockColumnHeight}.");
	}

	public TextCommandResult CmdPseudoRandomSampleCheck(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int worldX = (int)pos.X;
		int worldZ = (int)pos.Z;
		SmallChunkMapCoordinate currentChunkCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		PreWatershedsHeightSamples preWatershedsHeightSamples = watershedsMod.terrainSampler.SamplePreWatershedsChunkHeights(currentChunkCoordinate);
		string text = "";
		foreach (KeyValuePair<MapCoordinate, int> heightSample in preWatershedsHeightSamples.HeightSamples)
		{
			int value = heightSample.Key.X - currentChunkCoordinate.X * 32;
			int value2 = heightSample.Key.Z - currentChunkCoordinate.Z * 32;
			text += $"relX:{value} relZ:{value2}";
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdMultiResolutionSlope(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		int num3 = (int)args[0];
		if (!Enum.IsDefined(typeof(TerrainChunkSize), num3))
		{
			return TextCommandResult.Success($"Invalid resolution: {num3}. Valid values: 2, 4, 8, 16, 32, 64.");
		}
		TerrainChunkSize scale = (TerrainChunkSize)num3;
		int num4 = num3;
		int seed = watershedsMod.api.World.Seed;
		MultiResolutionSlopeResult multiResolutionSlopeResult = MultiResolutionSlopeCalculator.CalculateSlope(num, num2, scale, watershedsMod.terrainSampler, seed);
		Slope slope = multiResolutionSlopeResult.Slope;
		int value = (int)Math.Floor((double)num / (double)num4);
		int value2 = (int)Math.Floor((double)num2 / (double)num4);
		return TextCommandResult.Success($"Multi-resolution slope ({num4}x{num4}) at region X:{value}, Z:{value2}, {Environment.NewLine}angle: ({Mapping.DegreeAngleToOrdinalDirection(slope.DegreesAngle)}){slope.DegreesAngle:F2}, {Environment.NewLine}magnitude: {slope.Magnitude:F4}, {Environment.NewLine}median height: {slope.Height}, {Environment.NewLine}height range: {multiResolutionSlopeResult.HeightRange}, {Environment.NewLine}samples: {multiResolutionSlopeResult.SampleCount}");
	}

	public TextCommandResult CmdBlockColumnTerrainHeightInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		int num3 = (int)pos.Y;
		WorldMapCoordinate worldMapCoordinate = new WorldMapCoordinate(num, num2);
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2);
		MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(num % 32, num2 % 32);
		WatershedsGenTerra watershedsGenTerra = watershedsMod.watershedsGenTerra;
		WatershedGeneration watershedGeneration = WatershedsMod.Instance.watershedGeneration;
		bool flag = false;
		if (watershedGeneration.TryFindChunkWithCoordinates(smallChunkMapCoordinate, out var watershedChunk) == TryFindChunkResult.Found && watershedChunk?.StreamsInfluencingThisChunk.Value != null)
		{
			flag = true;
		}
		LargeChunkMapCoordinate largeChunkMapCoordinate = smallChunkMapCoordinate.ToLargeChunkCoordinate();
		LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate.X, Z: largeChunkMapCoordinate.Z));
		if (large?.LargeStreamsInfluencingThisChunk.Value != null)
		{
			flag = true;
		}
		(float largestStreamInfluence, float heightDisplacementFromStream, float streamWidthFactor, float bedAlpha, float bankAlpha, float valleyAlpha, float canyonNoiseReduction) tuple = TerrainGenerationLib.CalculateStreamInfluenceForCoordinate(worldMapCoordinate, flag, watershedChunk, watershedGeneration, large);
		float item = tuple.largestStreamInfluence;
		float item2 = tuple.heightDisplacementFromStream;
		float item3 = tuple.streamWidthFactor;
		float item4 = tuple.bedAlpha;
		float item5 = tuple.bankAlpha;
		float item6 = tuple.valleyAlpha;
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(smallChunkMapCoordinate, watershedsGenTerra.RegionChunkSize, watershedsGenTerra.RegionSize, watershedsGenTerra.LandformMapByRegion, watershedsGenTerra.RegionMapSize, watershedsGenTerra.landforms, watershedsGenTerra.NumberOfOctaves, 32, includeClimate: true);
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple2 = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, worldMapCoordinate, context, watershedsGenTerra, item, item2);
		TerrainGenerationLib.VectorXZ item7 = tuple2.terrainDistortion;
		float item8 = tuple2.heightDistortion;
		float item9 = tuple2.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item10 = tuple2.columnNoise;
		int preWatershedsBlockColumnHeight = watershedsGenTerra.GetPreWatershedsBlockColumnHeight(worldMapCoordinate);
		int postStreamBlockColumnHeight = watershedsGenTerra.GetPostStreamBlockColumnHeight(worldMapCoordinate, watershedGeneration);
		bool isRiversLoaded = WatershedsMod.IsRiversLoaded;
		RiverTerrainInfluence riverTerrainInfluence = ((!isRiversLoaded) ? RiverTerrainInfluence.None : RiversCompatibility.GetRiverTerrainInfluenceAtWorldPosition(num, num2));
		WeightedIndex[] array = context.LandLerpMap[context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * context.ChunkPixelSize * context.ChunkBlockDelta, context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * context.ChunkPixelSize * context.ChunkBlockDelta];
		TerrainGenerationLib.StartSampleDisplacedYThreshold((float)num3 + item8, TerrainGenerationLib.MaxThresholdSampleY(watershedsGenTerra.MapSizeY), out var yBase, out var ySlide);
		double num4 = 0.0;
		for (int i = 0; i < array.Length; i++)
		{
			float weight = array[i].Weight;
			if (weight != 0f)
			{
				float[] terrainYThresholds = watershedsGenTerra.landforms.LandFormsByIndex[array[i].Index].TerrainYThresholds;
				float num5 = TerrainGenerationLib.ContinueSampleDisplacedYThreshold(yBase, ySlide, terrainYThresholds);
				num4 += (double)(num5 * weight);
			}
		}
		double num6 = 0.0 - WatershedsNormalizedSimplexFractalNoise.NoiseValueCurveInverse(num4);
		WatershedsNormalizedSimplexFractalNoise.NoiseSignDiagnostics noiseSignDiagnostics = item10.NoiseSignWithDiagnostics(num3, num6, item);
		float value = context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * context.ChunkPixelSize * context.ChunkBlockDelta;
		float value2 = context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * context.ChunkPixelSize * context.ChunkBlockDelta;
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder2);
		handler.AppendLiteral("=== Terrain Height Info at X:");
		handler.AppendFormatted(num);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(num2);
		handler.AppendLiteral(" ===");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Heights ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
		handler.AppendLiteral("Pre-Watersheds Height: ");
		handler.AppendFormatted(preWatershedsBlockColumnHeight);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
		handler.AppendLiteral("Post-Stream Height: ");
		handler.AppendFormatted(postStreamBlockColumnHeight);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("Height Difference: ");
		handler.AppendFormatted(postStreamBlockColumnHeight - preWatershedsBlockColumnHeight);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
		handler.AppendLiteral("Player Y: ");
		handler.AppendFormatted(num3);
		stringBuilder7.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- River Influence ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("Is Rivers Loaded: ");
		handler.AppendFormatted(isRiversLoaded);
		stringBuilder8.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder2);
		handler.AppendLiteral("River Lerp: ");
		handler.AppendFormatted(riverTerrainInfluence.RiverLerp, "F4");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("Is Inside Channel: ");
		handler.AppendFormatted(riverTerrainInfluence.IsInsideChannel);
		stringBuilder10.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder11 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
		handler.AppendLiteral("Bank Factor: ");
		handler.AppendFormatted(riverTerrainInfluence.BankFactor, "F4");
		stringBuilder11.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Region & Landform Info ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder12 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder2);
		handler.AppendLiteral("Region: X:");
		handler.AppendFormatted(context.RegionCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(context.RegionCoordinate.Z);
		stringBuilder12.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder13 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(23, 2, stringBuilder2);
		handler.AppendLiteral("Chunk in Region: X:");
		handler.AppendFormatted(context.ChunkInRegionCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(context.ChunkInRegionCoordinate.Z);
		stringBuilder13.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder14 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 2, stringBuilder2);
		handler.AppendLiteral("Block in Chunk: X:");
		handler.AppendFormatted(blockColumnInChunkCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(blockColumnInChunkCoordinate.Z);
		stringBuilder14.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder15 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(36, 2, stringBuilder2);
		handler.AppendLiteral("Landform Map Sample Position: X:");
		handler.AppendFormatted(value, "F4");
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(value2, "F4");
		stringBuilder15.AppendLine(ref handler);
		stringBuilder.AppendLine("Landform Weights:");
		for (int j = 0; j < array.Length; j++)
		{
			if (array[j].Weight > 0.001f)
			{
				int index = array[j].Index;
				string path = watershedsGenTerra.landforms.LandFormsByIndex[index].Code.Path;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder16 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(13, 3, stringBuilder2);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(path);
				handler.AppendLiteral(": ");
				handler.AppendFormatted(array[j].Weight, "F4");
				handler.AppendLiteral(" (index ");
				handler.AppendFormatted(index);
				handler.AppendLiteral(")");
				stringBuilder16.AppendLine(ref handler);
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Region Map Corner Values (at chunk corners) ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder17 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 4, stringBuilder2);
		handler.AppendLiteral("Upheaval: UL=");
		handler.AppendFormatted(context.UpheavalMapCorners.UpLeft);
		handler.AppendLiteral(", UR=");
		handler.AppendFormatted(context.UpheavalMapCorners.UpRight);
		handler.AppendLiteral(", BL=");
		handler.AppendFormatted(context.UpheavalMapCorners.BotLeft);
		handler.AppendLiteral(", BR=");
		handler.AppendFormatted(context.UpheavalMapCorners.BotRight);
		stringBuilder17.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder18 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 4, stringBuilder2);
		handler.AppendLiteral("Ocean: UL=");
		handler.AppendFormatted(context.OceanMapCorners.UpLeft);
		handler.AppendLiteral(", UR=");
		handler.AppendFormatted(context.OceanMapCorners.UpRight);
		handler.AppendLiteral(", BL=");
		handler.AppendFormatted(context.OceanMapCorners.BotLeft);
		handler.AppendLiteral(", BR=");
		handler.AppendFormatted(context.OceanMapCorners.BotRight);
		stringBuilder18.AppendLine(ref handler);
		if (context.ClimateMapCorners.UpLeft != 0 || context.ClimateMapCorners.UpRight != 0 || context.ClimateMapCorners.BotLeft != 0 || context.ClimateMapCorners.BotRight != 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder19 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(27, 4, stringBuilder2);
			handler.AppendLiteral("Climate: UL=");
			handler.AppendFormatted(context.ClimateMapCorners.UpLeft);
			handler.AppendLiteral(", UR=");
			handler.AppendFormatted(context.ClimateMapCorners.UpRight);
			handler.AppendLiteral(", BL=");
			handler.AppendFormatted(context.ClimateMapCorners.BotLeft);
			handler.AppendLiteral(", BR=");
			handler.AppendFormatted(context.ClimateMapCorners.BotRight);
			stringBuilder19.AppendLine(ref handler);
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Stream Influence ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder20 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("Stream Influence: ");
		handler.AppendFormatted(item, "F4");
		stringBuilder20.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder21 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("Height Displacement from Stream: ");
		handler.AppendFormatted(item2, "F4");
		stringBuilder21.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder22 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
		handler.AppendLiteral("Stream Width Factor: ");
		handler.AppendFormatted(item3, "F4");
		stringBuilder22.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder23 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder2);
		handler.AppendLiteral("Bed Alpha: ");
		handler.AppendFormatted(item4, "F4");
		stringBuilder23.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder24 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder2);
		handler.AppendLiteral("Bank Alpha: ");
		handler.AppendFormatted(item5, "F4");
		stringBuilder24.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder25 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder2);
		handler.AppendLiteral("Valley Alpha: ");
		handler.AppendFormatted(item6, "F4");
		stringBuilder25.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder26 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(31, 1, stringBuilder2);
		handler.AppendLiteral("Is Chunk Influenced by Stream: ");
		handler.AppendFormatted(flag);
		stringBuilder26.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Config ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder27 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("STREAM_MOUND_CANYONING_STRENGTH: ");
		handler.AppendFormatted(WatershedsConfigAccess.STREAM_MOUND_CANYONING_STRENGTH);
		stringBuilder27.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder28 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("STREAM_MOUND_CANYONING_FADE_END: ");
		handler.AppendFormatted(WatershedsConfigAccess.STREAM_MOUND_CANYONING_FADE_END);
		stringBuilder28.AppendLine(ref handler);
		stringBuilder.AppendLine("STREAM_OCTAVE_CANYONING_FADE_CURVE: Exponential (hardcoded)");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Terrain Distortion ---");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder29 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("Height Distortion: ");
		handler.AppendFormatted(item8, "F4");
		stringBuilder29.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder30 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(27, 2, stringBuilder2);
		handler.AppendLiteral("Terrain Distortion X: ");
		handler.AppendFormatted(item7.X, "F4");
		handler.AppendLiteral(", Z: ");
		handler.AppendFormatted(item7.Z, "F4");
		stringBuilder30.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder31 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("Ocean Distortion: ");
		handler.AppendFormatted(item9, "F4");
		stringBuilder31.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder32 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("--- Noise at Y=");
		handler.AppendFormatted(num3);
		handler.AppendLiteral(" ---");
		stringBuilder32.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder33 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder2);
		handler.AppendLiteral("Threshold at Y: ");
		handler.AppendFormatted(num4, "F6");
		stringBuilder33.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder34 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
		handler.AppendLiteral("Inverse Curved Threshold: ");
		handler.AppendFormatted(num6, "F6");
		stringBuilder34.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder35 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
		handler.AppendLiteral("Final NoiseSign: ");
		handler.AppendFormatted(noiseSignDiagnostics.FinalNoiseSign, "F6");
		stringBuilder35.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder36 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
		handler.AppendLiteral("Is Solid: ");
		handler.AppendFormatted(noiseSignDiagnostics.IsSolid);
		stringBuilder36.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder37 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder2);
		handler.AppendLiteral("--- Octave Breakdown (at Y=");
		handler.AppendFormatted(num3);
		handler.AppendLiteral(") ---");
		stringBuilder37.AppendLine(ref handler);
		for (int k = 0; k < noiseSignDiagnostics.OctaveDetails.Length; k++)
		{
			WatershedsNormalizedSimplexFractalNoise.OctaveDiagnostic octaveDiagnostic = noiseSignDiagnostics.OctaveDetails[k];
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder38 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
			handler.AppendLiteral("  Octave ");
			handler.AppendFormatted(octaveDiagnostic.OctaveIndex);
			handler.AppendLiteral(":");
			stringBuilder38.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder39 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder2);
			handler.AppendLiteral("    Raw Noise: ");
			handler.AppendFormatted(octaveDiagnostic.RawNoiseValue, "F6");
			handler.AppendLiteral(" (");
			handler.AppendFormatted((octaveDiagnostic.RawNoiseValue > 0.0) ? "positive/mound" : "negative/valley");
			handler.AppendLiteral(")");
			stringBuilder39.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder40 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder2);
			handler.AppendLiteral("    Amplitude: ");
			handler.AppendFormatted(octaveDiagnostic.Amplitude, "F6");
			stringBuilder40.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder41 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(43, 2, stringBuilder2);
			handler.AppendLiteral("    Fade-In Factor: ");
			handler.AppendFormatted(octaveDiagnostic.FadeInFactor, "F6");
			handler.AppendLiteral(" (");
			handler.AppendFormatted(octaveDiagnostic.FadeInFactor * 100f, "F2");
			handler.AppendLiteral("% canyoning strength)");
			stringBuilder41.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder42 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
			handler.AppendLiteral("    Effective Amplitude: ");
			handler.AppendFormatted(octaveDiagnostic.EffectiveAmplitude, "F6");
			stringBuilder42.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder43 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("    Canyoning Factor: ");
			handler.AppendFormatted(octaveDiagnostic.CanyoningFactor, "F6");
			stringBuilder43.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder44 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder2);
			handler.AppendLiteral("    Threshold: ");
			handler.AppendFormatted(octaveDiagnostic.Threshold, "F6");
			stringBuilder44.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder45 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
			handler.AppendLiteral("    Carving Applied: ");
			handler.AppendFormatted(octaveDiagnostic.CarvingApplied);
			stringBuilder45.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder46 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
			handler.AppendLiteral("    Contribution: ");
			handler.AppendFormatted(octaveDiagnostic.Contribution, "F6");
			stringBuilder46.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder47 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("    Accumulated Before: ");
			handler.AppendFormatted(octaveDiagnostic.AccumulatedValueBefore, "F6");
			stringBuilder47.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder48 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder2);
			handler.AppendLiteral("    Early Exit Would Trigger: ");
			handler.AppendFormatted(octaveDiagnostic.EarlyExitTriggered);
			stringBuilder48.AppendLine(ref handler);
		}
		return TextCommandResult.Success(stringBuilder.ToString());
	}
}
