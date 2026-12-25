using System;
using System.Drawing.Imaging;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Watersheds.Config;
using Watersheds.WorldGen;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.Commands;

public class StreamMappingCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public static TextCommandResult CmdCreateExampleStreamMapImageInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(16000, 16000);
		SmallStreamCoordinateTransformer smallStreamCoordinateTransformer = new SmallStreamCoordinateTransformer(smallChunkMapCoordinate, (WatershedsConfigAccess.MAX_STREAM_LENGTH * 2 + 1) * 32, (WatershedsConfigAccess.MAX_STREAM_LENGTH * 2 + 1) * 32, WatershedsConfigAccess.MAX_STREAM_LENGTH);
		StreamChunkSection<SmallChunkMapCoordinate>[] collection = new StreamChunkSection<SmallChunkMapCoordinate>[11]
		{
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16000, 16000), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16000, 16000))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16001, 16000), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16001, 16000))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16002, 16000), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16002, 16000))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16003, 16000), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16003, 16000))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16003, 16001), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16003, 16001))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16004, 16001), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16004, 16001))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16004, 16002), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16004, 16002))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16004, 16003), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16004, 16003))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16003, 16003), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16003, 16003))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16002, 16003), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16002, 16003))),
			new StreamChunkSection<SmallChunkMapCoordinate>(new SmallChunkMapCoordinate(16002, 16004), 0f, 0.0, smallStreamCoordinateTransformer.WorldToPixelCoordinate(new WorldMapCoordinate(16002, 16004)))
		};
		ConcurrentHashSet<StreamChunkSection<SmallChunkMapCoordinate>> streamChunkCoordinates = new ConcurrentHashSet<StreamChunkSection<SmallChunkMapCoordinate>>(collection);
		MainStreamMap<SmallChunkMapCoordinate> mainStreamMap = new MainStreamMap<SmallChunkMapCoordinate>(smallChunkMapCoordinate, streamChunkCoordinates);
		StreamSystem<SmallChunkMapCoordinate> streamSystem = new StreamSystem<SmallChunkMapCoordinate>();
		StreamSystem<SmallChunkMapCoordinate> stream = streamSystem;
		SmallStreamMap smallStreamMap = SmallStreamMap.FromStreamSystem(stream, mainStreamMap);
		smallStreamMap.RenderToImage().Save("example_stream_map.png", ImageFormat.Png);
		return TextCommandResult.Success("Example StreamMap image created in game directory.");
	}

	public TextCommandResult CmdCreateStreamMapImageInfo(TextCommandCallingArgs args)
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
		if (smallWatershedChunk.StreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No stream on chunk at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z}.");
		}
		int num = 1;
		foreach (SmallChunkMapCoordinate item in smallWatershedChunk.StreamsInfluencingThisChunk.Value)
		{
			SmallStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedStreamMapAsync(item).Result;
			if (result != null)
			{
				result.RenderToImage().Save($"stream_map_{num}.png", ImageFormat.Png);
				num++;
			}
		}
		return TextCommandResult.Success("StreamMap image(s) for the stream(s) on the chunk at your position created in game directory.");
	}

	public TextCommandResult CmdStreamMapInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2);
		SmallWatershedChunk small = watershedsMod.watershedGeneration.chunkStorage.GetSmall((X: smallChunkMapCoordinate.X, Z: smallChunkMapCoordinate.Z));
		SmallWatershedChunk smallWatershedChunk = ((small != null) ? small : null);
		if (smallWatershedChunk == null)
		{
			return TextCommandResult.Success($"No chunk found at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z}.");
		}
		if (smallWatershedChunk.StreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No stream on chunk at X:{smallChunkMapCoordinate.X},Z:{smallChunkMapCoordinate.Z}.");
		}
		WorldMapCoordinate worldCoord = new WorldMapCoordinate(num, num2);
		string text = "";
		foreach (SmallChunkMapCoordinate item in smallWatershedChunk.StreamsInfluencingThisChunk.Value)
		{
			SmallStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedStreamMapAsync(item).Result;
			if (result == null)
			{
				continue;
			}
			PixelMapCoordinate? pixelMapCoordinate = result.coordinateTransformer.WorldToPixelCoordinate(worldCoord);
			if (!pixelMapCoordinate.HasValue)
			{
				return TextCommandResult.Success($"Position X:{num},Z:{num2} is outside the stream map bounds.");
			}
			StreamMapSampleWithStream<SmallChunkMapCoordinate> streamMapSampleWithStream = result.SampleAtPoint(pixelMapCoordinate.Value);
			int mAX_STREAM_LENGTH = WatershedsConfigAccess.MAX_STREAM_LENGTH;
			float widthFactor = streamMapSampleWithStream.WidthFactor;
			string value = $"Region: {streamMapSampleWithStream.streamLayer}";
			string value2 = "Parent connection: none (ocean/lake/river drain)";
			ParentStreamConnection parentStreamConnection = watershedsMod.watershedGeneration.chunkStorage.GetDrainChunksStream((X: item.X, Z: item.Z))?.ParentConnection;
			if (parentStreamConnection != null)
			{
				value2 = $"Parent connection: branch of {parentStreamConnection.ParentScale} stream at ({parentStreamConnection.ParentDrainX}, {parentStreamConnection.ParentDrainZ})";
				string text2 = result.MainStreamOfStreamSystem?.ParentConnectionResolutionReport;
				value2 = value2 + "\nMouth resolution: " + (text2 ?? "unavailable (record predates mouth-resolution diagnostics)");
			}
			string value3 = "";
			if (streamMapSampleWithStream.nearestPointOnCurveLine.HasValue)
			{
				value3 = $"Nearest point on stream center: X:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.X},Z:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.Z}";
			}
			string value4 = $"Distance from stream center: {streamMapSampleWithStream.blockDistanceFromCentreStreamLine:F2} blocks";
			string value5 = $"Height displacement: {streamMapSampleWithStream.totalHeightDisplacement:F2} blocks";
			string value6 = $"Slope-based displacement: {streamMapSampleWithStream.slopeBasedDisplacement:F2} blocks (curve point #{streamMapSampleWithStream.nearestCurvePointIndex})";
			string value7 = $"Region-based displacement: {streamMapSampleWithStream.regionBasedDisplacement:F2}";
			string value8 = "Envelope carve: N/A (disabled or no data)";
			if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves.Length)
			{
				float value9 = streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves[streamMapSampleWithStream.nearestCurvePointIndex];
				value8 = $"Envelope carve: {streamMapSampleWithStream.envelopeCarveDisplacement:F2} blocks (raw: {value9:F2}, scaled by bed alpha & mouth fade)";
			}
			string value10 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2}";
			if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights.Length)
			{
				float value11 = WatershedsMod.SeaLevel - streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights[streamMapSampleWithStream.nearestCurvePointIndex];
				value10 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2} (target bed depth {WatershedsConfigAccess.TARGET_BED_DEPTH_BELOW_SEA_LEVEL:F1} below sea, raw terrain {value11:F1} below sea at point #{streamMapSampleWithStream.nearestCurvePointIndex})";
			}
			string value12 = "Pool depth boost: N/A (disabled or no data)";
			if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointPoolDepths != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointPoolDepths.Length)
			{
				float num3 = streamMapSampleWithStream.SampledStream.CurvePointPoolDepths[streamMapSampleWithStream.nearestCurvePointIndex];
				float value13 = num3 * streamMapSampleWithStream.bedAlpha * (1f - streamMapSampleWithStream.streamMouthFade);
				value12 = $"Pool depth boost: {value13:F2} blocks (raw: {num3:F2}, scaled by bed alpha & mouth fade)";
			}
			string text3 = "Curve point terrain heights - Raw: ";
			if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0)
			{
				float value14 = 0f;
				float value15 = 0f;
				if (streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights != null && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights.Length)
				{
					value14 = streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights[streamMapSampleWithStream.nearestCurvePointIndex];
				}
				if (streamMapSampleWithStream.SampledStream.CurvePointSmoothedHeightDifferences != null && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointSmoothedHeightDifferences.Length)
				{
					value15 = streamMapSampleWithStream.SampledStream.CurvePointSmoothedHeightDifferences[streamMapSampleWithStream.nearestCurvePointIndex];
				}
				text3 += $"{value14:F1}, Smoothed difference: {value15:F2}";
			}
			string value16 = "Calculated streambed width at curve point: N/A";
			if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0)
			{
				int num4 = streamMapSampleWithStream.SampledStream.ChunkPoints?.Length ?? 0;
				StreamType streamType = streamMapSampleWithStream.SampledStream.StreamType;
				float num5 = WatershedsConfigAccess.STREAM_BED_WIDTH_AT_ANCHOR(streamType);
				float num6 = WatershedsConfigAccess.STREAM_MINIMUM_BED_WIDTH(streamType);
				int num7 = streamMapSampleWithStream.SampledStream.ChunkSize / 32;
				float num8 = (float)WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH / (float)num7;
				int num9 = streamMapSampleWithStream.SampledStream.CurvePoints?.Length ?? 0;
				if (num9 > 0 && num4 > 0)
				{
					float num10 = (float)num9 / (float)(num4 + 2);
					float num11 = (float)streamMapSampleWithStream.nearestCurvePointIndex / num10;
					float num12 = (float)(num4 + 2) - num11;
					float num13 = num12 / num8;
					float val = num6 + (num5 - num6) * num13;
					val = Math.Max(num6, val);
					value16 = $"Streambed width at curve point: {val:F2} blocks (used for meandering wavelength/amplitude)";
				}
			}
			string value17 = $"Stream Influence at point: {streamMapSampleWithStream.streamInfluenceOnTerrain}";
			string value18 = $"Stream width factor: {widthFactor:F3} (0.0=source, varies by stream length)";
			string value19 = $"Bed opacity at point: {streamMapSampleWithStream.bedAlpha}";
			string value20 = $"Bank opacity at point: {streamMapSampleWithStream.bankAlpha}";
			string value21 = $"Valley opacity at point: {streamMapSampleWithStream.valleyAlpha}";
			string value22 = $"Stream mouth opacity at point: {streamMapSampleWithStream.streamMouthFade}";
			string value23 = $"Bed influence modifier: {streamMapSampleWithStream.bedInfluenceModifier}.";
			string value24 = $"Bank influence modifier: {streamMapSampleWithStream.bankInfluenceModifier}.";
			string value25 = $"Nearest bank positions: left: {streamMapSampleWithStream.nearestLeftBankPoint} right: {streamMapSampleWithStream.nearestRightBankPoint}.";
			text += $"Stream map info for position X:{num},Z:{num2}:\n{value}\n{value2}\n{value3}\n{value4}\n{value5}\n{value7}\n{value6}\n{value8}\n{value10}\n{value12}\n{text3}\n{value16}\n{value17}\n{value18}\n{value19}\n{value20}\n{value21}\n{value22}\n{value23}\n{value24}\n{value25}";
		}
		if (text == "")
		{
			text = "No stream on this chunk.";
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdStreamProfile(TextCommandCallingArgs args)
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
		if (small == null)
		{
			return TextCommandResult.Success($"No watershed data found for chunk ({smallChunkMapCoordinate.X}, {smallChunkMapCoordinate.Z})");
		}
		if (small.StreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No streams influence chunk ({smallChunkMapCoordinate.X}, {smallChunkMapCoordinate.Z})");
		}
		string text = $"Stream Profiling Data for chunk ({smallChunkMapCoordinate.X}, {smallChunkMapCoordinate.Z}):\n";
		text += $"Streams affecting this chunk: {small.StreamsInfluencingThisChunk.Value.Count}\n\n";
		int num = 1;
		foreach (SmallChunkMapCoordinate item in small.StreamsInfluencingThisChunk.Value)
		{
			SmallStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedStreamMapAsync(item).Result;
			if (result != null && result.Profiling != null)
			{
				text += $"=== Stream #{num} ===\n";
				text += result.Profiling.GetProfilingReport();
				text += "\n\n";
			}
			else if (result != null)
			{
				text += $"=== Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  No profiling data available (stream may have been generated before profiling was added)\n\n";
			}
			else
			{
				text += $"=== Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  Stream map not in cache\n\n";
			}
			num++;
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdCreateLargeStreamMapImageInfo(TextCommandCallingArgs args)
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
			return TextCommandResult.Success($"No large chunk found at X:{largeChunkMapCoordinate.X},Z:{largeChunkMapCoordinate.Z}.");
		}
		if (large.LargeStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No large stream on chunk at X:{largeChunkMapCoordinate.X},Z:{largeChunkMapCoordinate.Z}.");
		}
		int num = 1;
		foreach (LargeChunkMapCoordinate item in large.LargeStreamsInfluencingThisChunk.Value)
		{
			LargeStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null)
			{
				result.RenderToImage().Save($"large_stream_map_{num}.png", ImageFormat.Png);
				num++;
			}
		}
		return TextCommandResult.Success($"Large StreamMap image(s) for the large stream(s) on the chunk at your position created in game directory. Total: {num - 1}");
	}

	public TextCommandResult CmdLargeStreamMapInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		LargeChunkMapCoordinate largeChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2).ToLargeChunkCoordinate();
		LargeWatershedChunk large = watershedsMod.watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate.X, Z: largeChunkMapCoordinate.Z));
		if (large == null)
		{
			return TextCommandResult.Success($"No large chunk found at X:{largeChunkMapCoordinate.X},Z:{largeChunkMapCoordinate.Z}.");
		}
		if (large.LargeStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No large stream on chunk at X:{largeChunkMapCoordinate.X},Z:{largeChunkMapCoordinate.Z}.");
		}
		WorldMapCoordinate worldCoord = new WorldMapCoordinate(num, num2);
		string text = "";
		foreach (LargeChunkMapCoordinate item in large.LargeStreamsInfluencingThisChunk.Value)
		{
			LargeStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null)
			{
				PixelMapCoordinate? pixelMapCoordinate = result.coordinateTransformer.WorldToPixelCoordinate(worldCoord);
				if (!pixelMapCoordinate.HasValue)
				{
					return TextCommandResult.Success($"Position X:{num},Z:{num2} is outside the large stream map bounds.");
				}
				StreamMapSampleWithStream<LargeChunkMapCoordinate> streamMapSampleWithStream = result.SampleAtPoint(pixelMapCoordinate.Value);
				float widthFactor = streamMapSampleWithStream.WidthFactor;
				string value = "Stream Scale: LARGE (64x64 chunks)";
				string value2 = $"Region: {streamMapSampleWithStream.streamLayer}";
				string value3 = "Parent connection: none (ocean/lake/river drain)";
				ParentStreamConnection parentStreamConnection = watershedsMod.watershedGeneration.chunkStorage.GetLargeStreamSystem((X: item.X, Z: item.Z))?.ParentConnection;
				if (parentStreamConnection != null)
				{
					value3 = $"Parent connection: branch of {parentStreamConnection.ParentScale} stream at ({parentStreamConnection.ParentDrainX}, {parentStreamConnection.ParentDrainZ})";
					string text2 = result.MainStreamOfStreamSystem?.ParentConnectionResolutionReport;
					value3 = value3 + "\nMouth resolution: " + (text2 ?? "unavailable (record predates mouth-resolution diagnostics)");
				}
				string value4 = "";
				if (streamMapSampleWithStream.nearestPointOnCurveLine.HasValue)
				{
					value4 = $"Nearest point on stream center: X:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.X},Z:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.Z}";
				}
				string value5 = $"Distance from stream center: {streamMapSampleWithStream.blockDistanceFromCentreStreamLine:F2} blocks";
				string value6 = $"Height displacement: {streamMapSampleWithStream.totalHeightDisplacement:F2} blocks";
				string value7 = $"Slope-based displacement: {streamMapSampleWithStream.slopeBasedDisplacement:F2} blocks (curve point #{streamMapSampleWithStream.nearestCurvePointIndex})";
				string value8 = $"Region-based displacement: {streamMapSampleWithStream.regionBasedDisplacement:F2}";
				string value9 = "Envelope carve: N/A (disabled or no data)";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves.Length)
				{
					float value10 = streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves[streamMapSampleWithStream.nearestCurvePointIndex];
					value9 = $"Envelope carve: {streamMapSampleWithStream.envelopeCarveDisplacement:F2} blocks (raw: {value10:F2}, scaled by bed alpha & mouth fade)";
				}
				string value11 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2}";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights.Length)
				{
					float value12 = WatershedsMod.SeaLevel - streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights[streamMapSampleWithStream.nearestCurvePointIndex];
					value11 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2} (target bed depth {WatershedsConfigAccess.TARGET_BED_DEPTH_BELOW_SEA_LEVEL:F1} below sea, raw terrain {value12:F1} below sea at point #{streamMapSampleWithStream.nearestCurvePointIndex})";
				}
				string value13 = "Pool depth boost: N/A (disabled or no data)";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointPoolDepths != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointPoolDepths.Length)
				{
					float num3 = streamMapSampleWithStream.SampledStream.CurvePointPoolDepths[streamMapSampleWithStream.nearestCurvePointIndex];
					float value14 = num3 * streamMapSampleWithStream.bedAlpha * (1f - streamMapSampleWithStream.streamMouthFade);
					value13 = $"Pool depth boost: {value14:F2} blocks (raw: {num3:F2}, scaled by bed alpha & mouth fade)";
				}
				string value15 = $"Stream Influence at point: {streamMapSampleWithStream.streamInfluenceOnTerrain}";
				string value16 = $"Stream width factor: {widthFactor:F3} (0.0=source, varies by stream length)";
				string value17 = $"Bed opacity at point: {streamMapSampleWithStream.bedAlpha}";
				string value18 = $"Bank opacity at point: {streamMapSampleWithStream.bankAlpha}";
				string value19 = $"Valley opacity at point: {streamMapSampleWithStream.valleyAlpha}";
				string value20 = $"Stream mouth opacity at point: {streamMapSampleWithStream.streamMouthFade}";
				string value21 = $"Bed influence modifier: {streamMapSampleWithStream.bedInfluenceModifier}";
				string value22 = $"Bank influence modifier: {streamMapSampleWithStream.bankInfluenceModifier}";
				string value23 = $"Nearest bank positions: left: {streamMapSampleWithStream.nearestLeftBankPoint} right: {streamMapSampleWithStream.nearestRightBankPoint}";
				text += $"Large stream map info for position X:{num},Z:{num2}:\n{value}\n{value2}\n{value3}\n{value4}\n{value5}\n{value6}\n{value8}\n{value7}\n{value9}\n{value11}\n{value13}\n{value15}\n{value16}\n{value17}\n{value18}\n{value19}\n{value20}\n{value21}\n{value22}\n{value23}";
			}
		}
		if (text == "")
		{
			text = "No large stream on this chunk.";
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdDecorationPrerequisites(TextCommandCallingArgs args)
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
		stringBuilder.AppendLine("=== Decoration Prerequisites Debug ===");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(22, 2, stringBuilder2);
		handler.AppendLiteral("World Position: X:");
		handler.AppendFormatted(num);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(num2);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(30, 2, stringBuilder2);
		handler.AppendLiteral("Small Chunk Coordinate: X:");
		handler.AppendFormatted(smallChunkMapCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(smallChunkMapCoordinate.Z);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(30, 2, stringBuilder2);
		handler.AppendLiteral("Large Chunk Coordinate: X:");
		handler.AppendFormatted(largeChunkMapCoordinate.X);
		handler.AppendLiteral(", Z:");
		handler.AppendFormatted(largeChunkMapCoordinate.Z);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder.AppendLine();
		WorldMapCoordinate worldCoord = new WorldMapCoordinate(num, num2);
		bool flag = false;
		stringBuilder.AppendLine("========== SMALL-SCALE STREAMS (32x32) ==========");
		SmallWatershedChunk small = watershedsMod.watershedGeneration.chunkStorage.GetSmall((X: smallChunkMapCoordinate.X, Z: smallChunkMapCoordinate.Z));
		if (small == null)
		{
			stringBuilder.AppendLine("[FAIL] SmallWatershedChunk: NULL - chunk not found in storage");
		}
		else
		{
			stringBuilder.AppendLine("[OK] SmallWatershedChunk: EXISTS");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
			handler.AppendLiteral("     Completed work unit: ");
			handler.AppendFormatted(small.CompletedWorkUnit);
			stringBuilder6.AppendLine(ref handler);
			if (!small.HasWatershedChunkStorageReference())
			{
				stringBuilder.AppendLine("[FAIL] Storage Reference: NULL - chunk cannot load stream influence data!");
			}
			else
			{
				stringBuilder.AppendLine("[OK] Storage Reference: SET");
			}
			StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> streamsInfluencingThisChunk = small.StreamsInfluencingThisChunk;
			int valueOrDefault = (streamsInfluencingThisChunk?.Value?.Count).GetValueOrDefault();
			if (valueOrDefault == 0)
			{
				stringBuilder.AppendLine("[INFO] StreamsInfluencingThisChunk: EMPTY (0 small streams)");
			}
			else
			{
				flag = true;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder7 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(50, 1, stringBuilder2);
				handler.AppendLiteral("[OK] StreamsInfluencingThisChunk: ");
				handler.AppendFormatted(valueOrDefault);
				handler.AppendLiteral(" small stream(s)");
				stringBuilder7.AppendLine(ref handler);
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("--- Small Stream Analysis ---");
				int num3 = 1;
				foreach (SmallChunkMapCoordinate item in streamsInfluencingThisChunk.Value)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder8 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(34, 3, stringBuilder2);
					handler.AppendLiteral("\nSmall Stream #");
					handler.AppendFormatted(num3);
					handler.AppendLiteral(" (drain at X:");
					handler.AppendFormatted(item.X);
					handler.AppendLiteral(", Z:");
					handler.AppendFormatted(item.Z);
					handler.AppendLiteral("):");
					stringBuilder8.AppendLine(ref handler);
					AnalyzeSmallStream(stringBuilder, item, worldCoord);
					num3++;
				}
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("========== LARGE-SCALE STREAMS (64x64) ==========");
		LargeWatershedChunk large = watershedsMod.watershedGeneration.chunkStorage.GetLarge((X: largeChunkMapCoordinate.X, Z: largeChunkMapCoordinate.Z));
		if (large == null)
		{
			stringBuilder.AppendLine("[FAIL] LargeWatershedChunk: NULL - chunk not found in storage");
		}
		else
		{
			stringBuilder.AppendLine("[OK] LargeWatershedChunk: EXISTS");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
			handler.AppendLiteral("     Completed work unit: ");
			handler.AppendFormatted(large.CompletedWorkUnit);
			stringBuilder9.AppendLine(ref handler);
			if (!large.HasWatershedChunkStorageReference())
			{
				stringBuilder.AppendLine("[FAIL] Storage Reference: NULL - chunk cannot load stream influence data!");
			}
			else
			{
				stringBuilder.AppendLine("[OK] Storage Reference: SET");
			}
			StreamsDrainCoordinatesContainer<LargeChunkMapCoordinate> largeStreamsInfluencingThisChunk = large.LargeStreamsInfluencingThisChunk;
			int valueOrDefault2 = (largeStreamsInfluencingThisChunk?.Value?.Count).GetValueOrDefault();
			if (valueOrDefault2 == 0)
			{
				stringBuilder.AppendLine("[INFO] LargeStreamsInfluencingThisChunk: EMPTY (0 large streams)");
			}
			else
			{
				flag = true;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder10 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(55, 1, stringBuilder2);
				handler.AppendLiteral("[OK] LargeStreamsInfluencingThisChunk: ");
				handler.AppendFormatted(valueOrDefault2);
				handler.AppendLiteral(" large stream(s)");
				stringBuilder10.AppendLine(ref handler);
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("--- Large Stream Analysis ---");
				int num4 = 1;
				foreach (LargeChunkMapCoordinate item2 in largeStreamsInfluencingThisChunk.Value)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder11 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(34, 3, stringBuilder2);
					handler.AppendLiteral("\nLarge Stream #");
					handler.AppendFormatted(num4);
					handler.AppendLiteral(" (drain at X:");
					handler.AppendFormatted(item2.X);
					handler.AppendLiteral(", Z:");
					handler.AppendFormatted(item2.Z);
					handler.AppendLiteral("):");
					stringBuilder11.AppendLine(ref handler);
					AnalyzeLargeStream(stringBuilder, item2, worldCoord);
					num4++;
				}
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("=== Summary ===");
		if (!flag)
		{
			stringBuilder.AppendLine("[INFO] No streams (small or large) influence this position.");
			stringBuilder.AppendLine("       Decoration placement will skip this chunk.");
		}
		else
		{
			stringBuilder.AppendLine("If all checks pass but decorations don't appear:");
			stringBuilder.AppendLine("- Check if STREAMBED_DECORATION_ENABLED config is true");
			stringBuilder.AppendLine("- Check if STREAMBANK_VEGETATION_ENABLED config is true");
			stringBuilder.AppendLine("- Check climate requirements (temp/rain) for specific decoration types");
			stringBuilder.AppendLine("- Check if terrain height is within allowed range above water");
		}
		return TextCommandResult.Success(stringBuilder.ToString());
	}

	private void AnalyzeSmallStream(StringBuilder output, SmallChunkMapCoordinate streamDrainCoordinate, WorldMapCoordinate worldCoord)
	{
		SmallStreamMap smallStreamMap = watershedsMod.watershedGeneration.chunkStorage.TryGetCachedStreamMap(streamDrainCoordinate);
		if (smallStreamMap == null)
		{
			output.AppendLine("  [FAIL] StreamMap: NULL - could not retrieve from cache or generate");
			SmallWatershedChunk small = watershedsMod.watershedGeneration.chunkStorage.GetSmall((X: streamDrainCoordinate.X, Z: streamDrainCoordinate.Z));
			if (small == null)
			{
				output.AppendLine("         Drain chunk does not exist in storage");
			}
			else if (small.MainStreamPathingData?.DrainChunkStream == null)
			{
				output.AppendLine("         Drain chunk exists but DrainChunkStream is null");
			}
			else
			{
				output.AppendLine("         Drain chunk and stream exist but map generation failed");
			}
			return;
		}
		output.AppendLine("  [OK] StreamMap: Retrieved successfully");
		PixelMapCoordinate? pixelMapCoordinate = smallStreamMap.coordinateTransformer.WorldToPixelCoordinate(worldCoord);
		if (!pixelMapCoordinate.HasValue)
		{
			output.AppendLine("  [FAIL] Coordinate Transform: Position outside stream map bounds");
			return;
		}
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(39, 2, output);
		handler.AppendLiteral("  [OK] Coordinate Transform: Pixel (");
		handler.AppendFormatted(pixelMapCoordinate.Value.X, "F1");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(pixelMapCoordinate.Value.Z, "F1");
		handler.AppendLiteral(")");
		output.AppendLine(ref handler);
		StreamMapSampleWithStream<SmallChunkMapCoordinate> streamMapSampleWithStream = smallStreamMap.SampleAtPoint(pixelMapCoordinate.Value);
		OutputSampleResults(output, streamMapSampleWithStream.streamLayer, streamMapSampleWithStream.bedAlpha, streamMapSampleWithStream.bankAlpha, streamMapSampleWithStream.valleyAlpha);
	}

	private void AnalyzeLargeStream(StringBuilder output, LargeChunkMapCoordinate largeStreamDrainCoordinate, WorldMapCoordinate worldCoord)
	{
		StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = watershedsMod.watershedGeneration.chunkStorage.GetLargeStreamSystem(largeStreamDrainCoordinate);
		StringBuilder stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler;
		if (largeStreamSystem != null && largeStreamSystem.Validation.Status != StreamSystem<LargeChunkMapCoordinate>.ValidToGenerate.OverrideType.Valid)
		{
			stringBuilder = output;
			StringBuilder stringBuilder2 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(40, 1, stringBuilder);
			handler.AppendLiteral("  [SKIP] Stream is overridden (status: ");
			handler.AppendFormatted(largeStreamSystem.Validation.Status);
			handler.AppendLiteral(")");
			stringBuilder2.AppendLine(ref handler);
			return;
		}
		LargeStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: largeStreamDrainCoordinate.X, Z: largeStreamDrainCoordinate.Z)).Result;
		if (result == null)
		{
			output.AppendLine("  [FAIL] LargeStreamMap: NULL - could not retrieve from cache or generate");
			LargeWatershedChunk large = watershedsMod.watershedGeneration.chunkStorage.GetLarge((X: largeStreamDrainCoordinate.X, Z: largeStreamDrainCoordinate.Z));
			if (large == null)
			{
				output.AppendLine("         Drain chunk does not exist in storage");
			}
			else if (large.LargeMainStreamPathingData?.DrainChunkStream == null)
			{
				output.AppendLine("         Drain chunk exists but DrainChunkStream is null");
			}
			else
			{
				output.AppendLine("         Drain chunk and stream exist but map generation failed");
			}
			return;
		}
		output.AppendLine("  [OK] LargeStreamMap: Retrieved successfully");
		PixelMapCoordinate? pixelMapCoordinate = result.coordinateTransformer.WorldToPixelCoordinate(worldCoord);
		if (!pixelMapCoordinate.HasValue)
		{
			output.AppendLine("  [FAIL] Coordinate Transform: Position outside stream map bounds");
			return;
		}
		stringBuilder = output;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(39, 2, stringBuilder);
		handler.AppendLiteral("  [OK] Coordinate Transform: Pixel (");
		handler.AppendFormatted(pixelMapCoordinate.Value.X, "F1");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(pixelMapCoordinate.Value.Z, "F1");
		handler.AppendLiteral(")");
		stringBuilder3.AppendLine(ref handler);
		StreamMapSampleWithStream<LargeChunkMapCoordinate> streamMapSampleWithStream = result.SampleAtPoint(pixelMapCoordinate.Value);
		OutputSampleResults(output, streamMapSampleWithStream.streamLayer, streamMapSampleWithStream.bedAlpha, streamMapSampleWithStream.bankAlpha, streamMapSampleWithStream.valleyAlpha);
	}

	private static void OutputSampleResults(StringBuilder output, StreamLayerType streamLayer, float bedAlpha, float bankAlpha, float valleyAlpha)
	{
		output.AppendLine("  Sample Results:");
		StringBuilder stringBuilder = output;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
		handler.AppendLiteral("       Stream Layer: ");
		handler.AppendFormatted(streamLayer);
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = output;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(50, 1, stringBuilder);
		handler.AppendLiteral("       Bed Alpha: ");
		handler.AppendFormatted(bedAlpha, "F3");
		handler.AppendLiteral(" (need >0.3 for bed decorations)");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = output;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(52, 1, stringBuilder);
		handler.AppendLiteral("       Bank Alpha: ");
		handler.AppendFormatted(bankAlpha, "F3");
		handler.AppendLiteral(" (need >0.1 for bank decorations)");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = output;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(67, 1, stringBuilder);
		handler.AppendLiteral("       Valley Alpha: ");
		handler.AppendFormatted(valleyAlpha, "F3");
		handler.AppendLiteral(" (need >0.75 for bank decorations if bank<0.1)");
		stringBuilder5.AppendLine(ref handler);
		bool flag = bedAlpha > 0.3f;
		bool flag2 = (bankAlpha > 0.1f || valleyAlpha > 0.75f) && bedAlpha < 0.4f;
		if (flag)
		{
			output.AppendLine("  [OK] Eligible for BED decorations (rocks, aquatic plants, etc.)");
		}
		else
		{
			output.AppendLine("  [--] NOT eligible for bed decorations (bedAlpha <= 0.3)");
		}
		if (flag2)
		{
			output.AppendLine("  [OK] Eligible for BANK decorations (reeds, driftwood, etc.)");
		}
		else if (bedAlpha >= 0.4f)
		{
			output.AppendLine("  [--] NOT eligible for bank decorations (bedAlpha >= 0.4, in streambed)");
		}
		else
		{
			output.AppendLine("  [--] NOT eligible for bank decorations (bankAlpha <= 0.1 and valleyAlpha <= 0.75)");
		}
	}

	public TextCommandResult CmdLargeStreamProfile(TextCommandCallingArgs args)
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
			return TextCommandResult.Success($"No large watershed data found for chunk ({largeChunkMapCoordinate.X}, {largeChunkMapCoordinate.Z})");
		}
		if (large.LargeStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No large streams influence chunk ({largeChunkMapCoordinate.X}, {largeChunkMapCoordinate.Z})");
		}
		string text = $"Large Stream Profiling Data for chunk ({largeChunkMapCoordinate.X}, {largeChunkMapCoordinate.Z}):\n";
		text += $"Large streams affecting this chunk: {large.LargeStreamsInfluencingThisChunk.Value.Count}\n\n";
		int num = 1;
		foreach (LargeChunkMapCoordinate item in large.LargeStreamsInfluencingThisChunk.Value)
		{
			LargeStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null && result.Profiling != null)
			{
				text += $"=== Large Stream #{num} ===\n";
				text += result.Profiling.GetProfilingReport();
				text += "\n\n";
			}
			else if (result != null)
			{
				text += $"=== Large Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  No profiling data available (stream may have been generated before profiling was added)\n\n";
			}
			else
			{
				text += $"=== Large Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  Large stream map not in cache\n\n";
			}
			num++;
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdCreateMassiveStreamMapImageInfo(TextCommandCallingArgs args)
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
			return TextCommandResult.Success($"No massive chunk found at X:{massiveChunkMapCoordinate.X},Z:{massiveChunkMapCoordinate.Z}.");
		}
		if (massive.MassiveStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No massive stream on chunk at X:{massiveChunkMapCoordinate.X},Z:{massiveChunkMapCoordinate.Z}.");
		}
		int num = 1;
		foreach (MassiveChunkMapCoordinate item in massive.MassiveStreamsInfluencingThisChunk.Value)
		{
			MassiveStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null)
			{
				result.RenderToImage().Save($"massive_stream_map_{num}.png", ImageFormat.Png);
				num++;
			}
		}
		return TextCommandResult.Success($"Massive StreamMap image(s) for the massive stream(s) on the chunk at your position created in game directory. Total: {num - 1}");
	}

	public TextCommandResult CmdMassiveStreamMapInfo(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		EntityPos pos = args.Caller.Player.Entity.Pos;
		int num = (int)pos.X;
		int num2 = (int)pos.Z;
		MassiveChunkMapCoordinate massiveChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(num, num2).ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
		MassiveWatershedChunk massive = watershedsMod.watershedGeneration.chunkStorage.GetMassive((X: massiveChunkMapCoordinate.X, Z: massiveChunkMapCoordinate.Z));
		if (massive == null)
		{
			return TextCommandResult.Success($"No massive chunk found at X:{massiveChunkMapCoordinate.X},Z:{massiveChunkMapCoordinate.Z}.");
		}
		if (massive.MassiveStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No massive stream on chunk at X:{massiveChunkMapCoordinate.X},Z:{massiveChunkMapCoordinate.Z}.");
		}
		WorldMapCoordinate worldCoord = new WorldMapCoordinate(num, num2);
		string text = "";
		foreach (MassiveChunkMapCoordinate item in massive.MassiveStreamsInfluencingThisChunk.Value)
		{
			MassiveStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null)
			{
				PixelMapCoordinate? pixelMapCoordinate = result.coordinateTransformer.WorldToPixelCoordinate(worldCoord);
				if (!pixelMapCoordinate.HasValue)
				{
					return TextCommandResult.Success($"Position X:{num},Z:{num2} is outside the massive stream map bounds.");
				}
				StreamMapSampleWithStream<MassiveChunkMapCoordinate> streamMapSampleWithStream = result.SampleAtPoint(pixelMapCoordinate.Value);
				float widthFactor = streamMapSampleWithStream.WidthFactor;
				string value = "Stream Scale: MASSIVE (128x128 chunks)";
				string value2 = $"Region: {streamMapSampleWithStream.streamLayer}";
				string value3 = "Parent connection: none (ocean/lake/river drain)";
				ParentStreamConnection parentStreamConnection = watershedsMod.watershedGeneration.chunkStorage.GetMassiveStreamSystem((X: item.X, Z: item.Z))?.ParentConnection;
				if (parentStreamConnection != null)
				{
					value3 = $"Parent connection: branch of {parentStreamConnection.ParentScale} stream at ({parentStreamConnection.ParentDrainX}, {parentStreamConnection.ParentDrainZ})";
				}
				string value4 = "";
				if (streamMapSampleWithStream.nearestPointOnCurveLine.HasValue)
				{
					value4 = $"Nearest point on stream center: X:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.X},Z:{streamMapSampleWithStream.nearestPointOnCurveLine.Value.Z}";
				}
				string value5 = $"Distance from stream center: {streamMapSampleWithStream.blockDistanceFromCentreStreamLine:F2} blocks";
				string value6 = $"Height displacement: {streamMapSampleWithStream.totalHeightDisplacement:F2} blocks";
				string value7 = $"Slope-based displacement: {streamMapSampleWithStream.slopeBasedDisplacement:F2} blocks (curve point #{streamMapSampleWithStream.nearestCurvePointIndex})";
				string value8 = $"Region-based displacement: {streamMapSampleWithStream.regionBasedDisplacement:F2}";
				string value9 = "Envelope carve: N/A (disabled or no data)";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves.Length)
				{
					float value10 = streamMapSampleWithStream.SampledStream.CurvePointEnvelopeCarves[streamMapSampleWithStream.nearestCurvePointIndex];
					value9 = $"Envelope carve: {streamMapSampleWithStream.envelopeCarveDisplacement:F2} blocks (raw: {value10:F2}, scaled by bed alpha & mouth fade)";
				}
				string value11 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2}";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights.Length)
				{
					float value12 = WatershedsMod.SeaLevel - streamMapSampleWithStream.SampledStream.CurvePointRawTerrainHeights[streamMapSampleWithStream.nearestCurvePointIndex];
					value11 = $"Sea-level fade: {streamMapSampleWithStream.seaLevelFade:F2} (target bed depth {WatershedsConfigAccess.TARGET_BED_DEPTH_BELOW_SEA_LEVEL:F1} below sea, raw terrain {value12:F1} below sea at point #{streamMapSampleWithStream.nearestCurvePointIndex})";
				}
				string value13 = "Pool depth boost: N/A (disabled or no data)";
				if (streamMapSampleWithStream.SampledStream != null && streamMapSampleWithStream.SampledStream.CurvePointPoolDepths != null && streamMapSampleWithStream.nearestCurvePointIndex >= 0 && streamMapSampleWithStream.nearestCurvePointIndex < streamMapSampleWithStream.SampledStream.CurvePointPoolDepths.Length)
				{
					float num3 = streamMapSampleWithStream.SampledStream.CurvePointPoolDepths[streamMapSampleWithStream.nearestCurvePointIndex];
					float value14 = num3 * streamMapSampleWithStream.bedAlpha * (1f - streamMapSampleWithStream.streamMouthFade);
					value13 = $"Pool depth boost: {value14:F2} blocks (raw: {num3:F2}, scaled by bed alpha & mouth fade)";
				}
				string value15 = $"Stream Influence at point: {streamMapSampleWithStream.streamInfluenceOnTerrain}";
				string value16 = $"Stream width factor: {widthFactor:F3} (0.0=source, varies by stream length)";
				string value17 = $"Bed opacity at point: {streamMapSampleWithStream.bedAlpha}";
				string value18 = $"Bank opacity at point: {streamMapSampleWithStream.bankAlpha}";
				string value19 = $"Valley opacity at point: {streamMapSampleWithStream.valleyAlpha}";
				string value20 = $"Stream mouth opacity at point: {streamMapSampleWithStream.streamMouthFade}";
				string value21 = $"Bed influence modifier: {streamMapSampleWithStream.bedInfluenceModifier}";
				string value22 = $"Bank influence modifier: {streamMapSampleWithStream.bankInfluenceModifier}";
				string value23 = $"Nearest bank positions: left: {streamMapSampleWithStream.nearestLeftBankPoint} right: {streamMapSampleWithStream.nearestRightBankPoint}";
				text += $"Massive stream map info for position X:{num},Z:{num2}:\n{value}\n{value2}\n{value3}\n{value4}\n{value5}\n{value6}\n{value8}\n{value7}\n{value9}\n{value11}\n{value13}\n{value15}\n{value16}\n{value17}\n{value18}\n{value19}\n{value20}\n{value21}\n{value22}\n{value23}";
			}
		}
		if (text == "")
		{
			text = "No massive stream on this chunk.";
		}
		return TextCommandResult.Success(text);
	}

	public TextCommandResult CmdMassiveStreamProfile(TextCommandCallingArgs args)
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
			return TextCommandResult.Success($"No massive watershed data found for chunk ({massiveChunkMapCoordinate.X}, {massiveChunkMapCoordinate.Z})");
		}
		if (massive.MassiveStreamsInfluencingThisChunk.Value == null)
		{
			return TextCommandResult.Success($"No massive streams influence chunk ({massiveChunkMapCoordinate.X}, {massiveChunkMapCoordinate.Z})");
		}
		string text = $"Massive Stream Profiling Data for chunk ({massiveChunkMapCoordinate.X}, {massiveChunkMapCoordinate.Z}):\n";
		text += $"Massive streams affecting this chunk: {massive.MassiveStreamsInfluencingThisChunk.Value.Count}\n\n";
		int num = 1;
		foreach (MassiveChunkMapCoordinate item in massive.MassiveStreamsInfluencingThisChunk.Value)
		{
			MassiveStreamMap result = watershedsMod.watershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync((X: item.X, Z: item.Z)).Result;
			if (result != null && result.Profiling != null)
			{
				text += $"=== Massive Stream #{num} ===\n";
				text += result.Profiling.GetProfilingReport();
				text += "\n\n";
			}
			else if (result != null)
			{
				text += $"=== Massive Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  No profiling data available (stream may have been generated before profiling was added)\n\n";
			}
			else
			{
				text += $"=== Massive Stream #{num} ===\n";
				text += $"  Drain at ({item.X}, {item.Z})\n";
				text += "  Massive stream map not in cache\n\n";
			}
			num++;
		}
		return TextCommandResult.Success(text);
	}
}
