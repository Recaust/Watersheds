using System.Collections.Concurrent;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.DebugMaps;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Terrain;
using Watersheds.WorldGen.Terrain.Erosion;

namespace Watersheds.Commands;

public class ErosionCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public TextCommandResult CmdErosionMapHeightDisplacement(TextCommandCallingArgs args)
	{
		return GenerateErosionMap(args, ErosionDebugMode.HeightDisplacement, "ErosionHeightDisplacement");
	}

	public TextCommandResult CmdErosionMapRidgeMap(TextCommandCallingArgs args)
	{
		return GenerateErosionMap(args, ErosionDebugMode.RidgeMap, "ErosionRidgeMap");
	}

	public TextCommandResult CmdErosionMapCombined(TextCommandCallingArgs args)
	{
		return GenerateErosionMap(args, ErosionDebugMode.Combined, "ErosionCombined");
	}

	public TextCommandResult CmdRidgeSample(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		int value = watershedsMod.terrainSampler.SampleTerrainHeight(num, num2);
		int seaLevel = WatershedsMod.SeaLevel;
		float valleyAltitude = seaLevel;
		float num3 = watershedsMod.serverAPI.WorldManager.MapSizeY;
		ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> slopeCache = new ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult>();
		MultiResolutionSlopeResult multiResolutionSlopeResult = MultiResolutionSlopeCalculator.CalculateInterpolatedSlope(num, num2, WatershedsConfigAccess.EROSION_SLOPE_RESOLUTION, watershedsMod.terrainSampler, watershedsMod.api.World.Seed, slopeCache, ignoreRivers: true);
		int height = multiResolutionSlopeResult.Slope.Height;
		Vec2d vec2d = Mapping.SlopeToCardinalVector(multiResolutionSlopeResult.Slope);
		float num4 = (float)vec2d.X;
		float num5 = (float)vec2d.Y;
		ErosionDiagnostics erosionDiagnostics = RidgeGullyErosionFilter.EvaluateWithDiagnostics(num, num2, height, valleyAltitude, num3, num4, num5);
		RidgeGullyErosionFilter.ErosionResult erosionResult = RidgeGullyErosionFilter.Evaluate(num, num2, height, valleyAltitude, num3, num4, num5);
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(28, 2, stringBuilder2);
		handler.AppendLiteral("=== Ridge Sample at (");
		handler.AppendFormatted(num);
		handler.AppendLiteral(", ");
		handler.AppendFormatted(num2);
		handler.AppendLiteral(") ===");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(68, 4, stringBuilder2);
		handler.AppendLiteral("Raw terrain height: ");
		handler.AppendFormatted(value);
		handler.AppendLiteral(", Interpolated height: ");
		handler.AppendFormatted(height);
		handler.AppendLiteral(", Sea level: ");
		handler.AppendFormatted(seaLevel);
		handler.AppendLiteral(", Peak alt: ");
		handler.AppendFormatted(num3, "F1");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 2, stringBuilder2);
		handler.AppendLiteral("Interpolated slope: mag=");
		handler.AppendFormatted(multiResolutionSlopeResult.Slope.Magnitude, "F4");
		handler.AppendLiteral(", angle=");
		handler.AppendFormatted(multiResolutionSlopeResult.Slope.DegreesAngle, "F1");
		handler.AppendLiteral("°");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder2);
		handler.AppendLiteral("Slope vector: (");
		handler.AppendFormatted(num4, "F4");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(num5, "F4");
		handler.AppendLiteral(")");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder7 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
		handler.AppendLiteral("Initial fade target: ");
		handler.AppendFormatted(erosionDiagnostics.InitialFadeTarget, "F6");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder8 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 2, stringBuilder2);
		handler.AppendLiteral("Slope magnitude: ");
		handler.AppendFormatted(erosionDiagnostics.SlopeMagnitude, "F6");
		handler.AppendLiteral(", Slope frequency scale: ");
		handler.AppendFormatted(erosionDiagnostics.SlopeFrequencyScale, "F6");
		stringBuilder8.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(40, 1, stringBuilder2);
		handler.AppendLiteral("Initial combi mask (slope sensitivity): ");
		handler.AppendFormatted(erosionDiagnostics.InitialCombiMask, "F6");
		stringBuilder9.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(50, 1, stringBuilder2);
		handler.AppendLiteral("Initial ridge map combi mask (slope sensitivity): ");
		handler.AppendFormatted(erosionDiagnostics.InitialRidgeMapCombiMask, "F6");
		stringBuilder10.AppendLine(ref handler);
		stringBuilder.AppendLine();
		for (int i = 0; i < erosionDiagnostics.Octaves.Length; i++)
		{
			OctaveDiagnostic octaveDiagnostic = erosionDiagnostics.Octaves[i];
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 3, stringBuilder2);
			handler.AppendLiteral("--- Octave ");
			handler.AppendFormatted(octaveDiagnostic.Octave);
			handler.AppendLiteral(" (freq=");
			handler.AppendFormatted(octaveDiagnostic.Frequency, "F3");
			handler.AppendLiteral(", amp=");
			handler.AppendFormatted(octaveDiagnostic.Amplitude, "F4");
			handler.AppendLiteral(") ---");
			stringBuilder11.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder12 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 2, stringBuilder2);
			handler.AppendLiteral("  Erosion space: (");
			handler.AppendFormatted(octaveDiagnostic.ErosionSpaceX, "F3");
			handler.AppendLiteral(", ");
			handler.AppendFormatted(octaveDiagnostic.ErosionSpaceZ, "F3");
			handler.AppendLiteral(")");
			stringBuilder12.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder13 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 3, stringBuilder2);
			handler.AppendLiteral("  Flow dir: (");
			handler.AppendFormatted(octaveDiagnostic.FlowDirectionX, "F4");
			handler.AppendLiteral(", ");
			handler.AppendFormatted(octaveDiagnostic.FlowDirectionZ, "F4");
			handler.AppendLiteral("), len=");
			handler.AppendFormatted(octaveDiagnostic.FlowLength, "F4");
			stringBuilder13.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder14 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(35, 3, stringBuilder2);
			handler.AppendLiteral("  Stripe: cosHeight=");
			handler.AppendFormatted(octaveDiagnostic.CosineHeight, "F6");
			handler.AppendLiteral(", sinSlope=(");
			handler.AppendFormatted(octaveDiagnostic.SineSlopeX, "F6");
			handler.AppendLiteral(", ");
			handler.AppendFormatted(octaveDiagnostic.SineSlopeZ, "F6");
			handler.AppendLiteral(")");
			stringBuilder14.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder15 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder2);
			handler.AppendLiteral("  Gully slope: (");
			handler.AppendFormatted(octaveDiagnostic.GullySlopeX, "F6");
			handler.AppendLiteral(", ");
			handler.AppendFormatted(octaveDiagnostic.GullySlopeZ, "F6");
			handler.AppendLiteral(")");
			stringBuilder15.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder16 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
			handler.AppendLiteral("  Raw gully height: ");
			handler.AppendFormatted(octaveDiagnostic.RawGullyHeight, "F6");
			stringBuilder16.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder17 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
			handler.AppendLiteral("  Rounded height: ");
			handler.AppendFormatted(octaveDiagnostic.RoundedHeight, "F6");
			stringBuilder17.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder18 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("  Fade target (before): ");
			handler.AppendFormatted(octaveDiagnostic.FadeTargetBefore, "F6");
			stringBuilder18.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder19 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
			handler.AppendLiteral("  Combi mask (before): ");
			handler.AppendFormatted(octaveDiagnostic.CombiMaskBefore, "F6");
			stringBuilder19.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder20 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("  Faded gully height: ");
			handler.AppendFormatted(octaveDiagnostic.FadedGullyHeight, "F6");
			stringBuilder20.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder21 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder2);
			handler.AppendLiteral("  Sloping (sine slope len): ");
			handler.AppendFormatted(octaveDiagnostic.Sloping, "F6");
			stringBuilder21.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder22 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(32, 1, stringBuilder2);
			handler.AppendLiteral("  New mask (slope sensitivity): ");
			handler.AppendFormatted(octaveDiagnostic.NewMask, "F6");
			stringBuilder22.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder23 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
			handler.AppendLiteral("  Softened existing mask: ");
			handler.AppendFormatted(octaveDiagnostic.SoftenedExistingMask, "F6");
			stringBuilder23.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder24 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("  Combi mask (after): ");
			handler.AppendFormatted(octaveDiagnostic.CombiMaskAfter, "F6");
			stringBuilder24.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder25 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
			handler.AppendLiteral("  Ridge map combi mask (before): ");
			handler.AppendFormatted(octaveDiagnostic.RidgeMapCombiMaskBefore, "F6");
			stringBuilder25.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder26 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("  New ridge map mask: ");
			handler.AppendFormatted(octaveDiagnostic.NewRidgeMapMask, "F6");
			stringBuilder26.AppendLine(ref handler);
			stringBuilder.AppendLine();
		}
		stringBuilder.AppendLine("=== Final Results ===");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder27 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
		handler.AppendLiteral("Ridge map fade target: ");
		handler.AppendFormatted(erosionDiagnostics.FinalRidgeMapFadeTarget, "F6");
		stringBuilder27.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder28 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
		handler.AppendLiteral("Ridge map combi mask: ");
		handler.AppendFormatted(erosionDiagnostics.FinalRidgeMapCombiMask, "F6");
		stringBuilder28.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder29 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
		handler.AppendLiteral("Ridge map value: ");
		handler.AppendFormatted(erosionDiagnostics.FinalRidgeMap, "F6");
		stringBuilder29.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder30 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder2);
		handler.AppendLiteral("Diagnostic absolute height: ");
		handler.AppendFormatted(erosionDiagnostics.FinalAbsoluteHeight, "F3");
		stringBuilder30.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder31 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(49, 2, stringBuilder2);
		handler.AppendLiteral("Normal Evaluate() result: absoluteHeight=");
		handler.AppendFormatted(erosionResult.AbsoluteHeight, "F3");
		handler.AppendLiteral(", ridge=");
		handler.AppendFormatted(erosionResult.RidgeMap, "F6");
		stringBuilder31.AppendLine(ref handler);
		float value2 = (erosionDiagnostics.FinalRidgeMap + 1f) * 0.5f;
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder32 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder2);
		handler.AppendLiteral("Ridge map normalized (0-1): ");
		handler.AppendFormatted(value2, "F6");
		stringBuilder32.AppendLine(ref handler);
		stringBuilder.AppendLine("  (< 0.4 = drainage/blue, >= 0.4 = ridge/warm)");
		return TextCommandResult.Success(stringBuilder.ToString());
	}

	private TextCommandResult GenerateErosionMap(TextCommandCallingArgs args, ErosionDebugMode mode, string filename)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int x = (int)pos.X;
		int z = (int)pos.Z;
		WorldMapCoordinate centerWorldCoordinate = new WorldMapCoordinate(x, z).ToSmallChunkCoordinate().GetCenterWorldCoordinate();
		MapLayerDebugErosion mapLayerDebugErosion = new MapLayerDebugErosion(watershedsMod.api.World.Seed, watershedsMod.serverAPI, watershedsMod.terrainSampler, mode);
		NoiseBase.Debug = true;
		mapLayerDebugErosion.DebugDrawBitmap(DebugDrawMode.RGB, centerWorldCoordinate.X, centerWorldCoordinate.Z, 96, filename);
		return TextCommandResult.Success($"Erosion map ({mode}) saved to game root folder as '{filename}.png'.");
	}
}
