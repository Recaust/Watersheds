using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using OpenTK.Mathematics;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.Config;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.Patches;

public static class RiversCompatibility
{
	private readonly struct RegionLocalChunkCenter
	{
		public readonly double X;

		public readonly double Z;

		public readonly double RegionOriginX;

		public readonly double RegionOriginZ;

		public RegionLocalChunkCenter(int chunkX, int chunkZ)
		{
			RegionOriginX = (double)(chunkX / _chunksInRegion) * (double)_regionSize;
			RegionOriginZ = (double)(chunkZ / _chunksInRegion) * (double)_regionSize;
			X = (double)chunkX * 32.0 + 16.0 - RegionOriginX;
			Z = (double)chunkZ * 32.0 + 16.0 - RegionOriginZ;
		}
	}

	private readonly struct RiverSegmentGeometry
	{
		public readonly Vector2d SegmentStart;

		public readonly Vector2d SegmentEnd;

		private readonly Vector2d _nodeStart;

		private readonly Vector2d _nodeEnd;

		private readonly float _widthAtNodeStart;

		private readonly float _widthAtNodeEnd;

		public RiverSegmentGeometry(object segment)
		{
			SegmentStart = (Vector2d)_segmentStartPosField.GetValue(segment);
			SegmentEnd = (Vector2d)_segmentEndPosField.GetValue(segment);
			object value = _segmentRiverNodeField.GetValue(segment);
			_widthAtNodeStart = (float)_nodeStartSizeField.GetValue(value);
			_widthAtNodeEnd = (float)_nodeEndSizeField.GetValue(value);
			_nodeStart = (Vector2d)_nodeStartPosField.GetValue(value);
			_nodeEnd = (Vector2d)_nodeEndPosField.GetValue(value);
		}

		public double DistanceToCenterline(double px, double pz)
		{
			return DistanceToLineSegment(px, pz, SegmentStart.X, SegmentStart.Y, SegmentEnd.X, SegmentEnd.Y);
		}

		public float ChannelWidthNear(double px, double pz)
		{
			float num = ProjectionOnLine(px, pz, _nodeStart.X, _nodeStart.Y, _nodeEnd.X, _nodeEnd.Y);
			return _widthAtNodeStart + (_widthAtNodeEnd - _widthAtNodeStart) * num;
		}
	}

	public struct RiverChunkDiagnostics
	{
		public bool HasRiver;

		public bool HasSegments;

		public int TotalNodes;

		public int DownstreamNodes;

		public int UpstreamNodes;

		public int UpstreamChunks;

		public int DownstreamChunks;

		public int SegmentCount;
	}

	private static Type _riversApiType;

	private static Type _riverConfigType;

	private static PropertyInfo _instanceProperty;

	private static MethodInfo _setupRiverLandformsMethod;

	private static MethodInfo _createRiverVariantMethod;

	private static MethodInfo _getSamplesMethod;

	private static MethodInfo _getNoiseMethod;

	private static MethodInfo _getSegmentsInRangeMethod;

	private static MethodInfo _getRiverRegionMethod;

	private static MethodInfo _sampleRiverMethod;

	private static FieldInfo _riverDistanceField;

	private static FieldInfo _bankFactorField;

	private static FieldInfo _flowVectorXField;

	private static FieldInfo _flowVectorZField;

	private static FieldInfo _segmentRiverNodeField;

	private static FieldInfo _segmentStartPosField;

	private static FieldInfo _segmentEndPosField;

	private static FieldInfo _nodeRiverField;

	private static FieldInfo _nodeParentField;

	private static FieldInfo _nodeStartSizeField;

	private static FieldInfo _nodeEndSizeField;

	private static FieldInfo _nodeStartPosField;

	private static FieldInfo _nodeEndPosField;

	private static FieldInfo _riverNodesField;

	private static FieldInfo _valleyNoiseField;

	private static double _maxValleyWidth;

	private static float _topFactor;

	private static float _valleyStrengthMin;

	private static float _valleyStrengthMax;

	private static float _noiseExpansion;

	private static int _chunksInRegion;

	private static int _regionSize;

	private static bool _initialized;

	private static bool _segmentGeometryReadable;

	private static bool _riverTopologyReadable;

	private static readonly ConcurrentDictionary<(int X, int Z), RiverColumnInfluence[]> _riverChunkCache = new ConcurrentDictionary<(int, int), RiverColumnInfluence[]>();

	private static ICoreServerAPI _eventApi;

	public static int HeightBoost { get; private set; }

	public static float[] RiverTerrainYThresholds { get; private set; }

	public static bool Initialize(Harmony harmony)
	{
		_riversApiType = AccessTools.TypeByName("Rivers.RiversApi");
		_riverConfigType = AccessTools.TypeByName("Rivers.RiverConfig");
		Type type = AccessTools.TypeByName("Rivers.RiverSample");
		Type type2 = AccessTools.TypeByName("Rivers.NewGenTerra");
		Type type3 = AccessTools.TypeByName("Rivers.Noise");
		Type type4 = AccessTools.TypeByName("Rivers.RiverSegment");
		Type type5 = AccessTools.TypeByName("Rivers.RiverNode");
		Type type6 = AccessTools.TypeByName("Rivers.River");
		Type type7 = AccessTools.TypeByName("Rivers.RiverRegion");
		if (_riversApiType == null || type2 == null || type == null || _riverConfigType == null || type3 == null)
		{
			return false;
		}
		_instanceProperty = AccessTools.Property(_riversApiType, "Instance");
		_setupRiverLandformsMethod = AccessTools.Method(_riversApiType, "SetupRiverLandforms");
		_createRiverVariantMethod = AccessTools.Method(_riversApiType, "CreateRiverVariant");
		_getSamplesMethod = AccessTools.Method(_riversApiType, "GetRiverSamplesForChunkAndSetChunkRiverData");
		if (_instanceProperty == null || _setupRiverLandformsMethod == null || _getSamplesMethod == null)
		{
			return false;
		}
		_riverDistanceField = AccessTools.Field(type, "riverDistance");
		_bankFactorField = AccessTools.Field(type, "bankFactor");
		_flowVectorXField = AccessTools.Field(type, "flowVectorX");
		_flowVectorZField = AccessTools.Field(type, "flowVectorZ");
		if (_riverDistanceField == null || _bankFactorField == null || _flowVectorXField == null || _flowVectorZField == null)
		{
			return false;
		}
		_valleyNoiseField = AccessTools.Field(_riversApiType, "valleyNoise");
		_getNoiseMethod = AccessTools.Method(type3, "GetNoise", new Type[2]
		{
			typeof(int),
			typeof(int)
		});
		if (_valleyNoiseField == null || _getNoiseMethod == null)
		{
			return false;
		}
		_getSegmentsInRangeMethod = AccessTools.Method(_riversApiType, "GetSegmentsInRangeOfChunk");
		_getRiverRegionMethod = AccessTools.Method(_riversApiType, "GetRiverRegion");
		if (type4 != null && type7 != null)
		{
			_sampleRiverMethod = AccessTools.Method(_riversApiType, "SampleRiver", new Type[4]
			{
				typeof(int),
				typeof(int),
				type4.MakeArrayType(),
				type7
			});
		}
		if (type4 != null)
		{
			_segmentRiverNodeField = AccessTools.Field(type4, "riverNode");
			_segmentStartPosField = AccessTools.Field(type4, "startPos");
			_segmentEndPosField = AccessTools.Field(type4, "endPos");
		}
		if (type5 != null)
		{
			_nodeRiverField = AccessTools.Field(type5, "river");
			_nodeParentField = AccessTools.Field(type5, "parentNode");
			_nodeStartSizeField = AccessTools.Field(type5, "startSize");
			_nodeEndSizeField = AccessTools.Field(type5, "endSize");
			_nodeStartPosField = AccessTools.Field(type5, "startPos");
			_nodeEndPosField = AccessTools.Field(type5, "endPos");
		}
		if (type6 != null)
		{
			_riverNodesField = AccessTools.Field(type6, "nodes");
		}
		_segmentGeometryReadable = _getSegmentsInRangeMethod != null && _segmentRiverNodeField != null && _segmentStartPosField != null && _segmentEndPosField != null && _nodeStartSizeField != null && _nodeEndSizeField != null && _nodeStartPosField != null && _nodeEndPosField != null;
		_riverTopologyReadable = _getSegmentsInRangeMethod != null && _segmentRiverNodeField != null && _nodeRiverField != null && _nodeParentField != null && _riverNodesField != null;
		DisableRiversTerrainGenerator(harmony, type2);
		CacheRiverModConfig();
		_initialized = true;
		return true;
	}

	private static void DisableRiversTerrainGenerator(Harmony harmony, Type newGenTerraType)
	{
		MethodInfo methodInfo = AccessTools.Method(newGenTerraType, "StartServerSide");
		if (methodInfo != null)
		{
			harmony.Patch(methodInfo, new HarmonyMethod(typeof(RiversCompatibility), "FalseLambdaToSkipOriginalMethod"));
		}
		AccessTools.Property(_riversApiType, "TurnOffGeneration")?.SetValue(null, true);
	}

	public static void ShareOceanMap(ICoreServerAPI sapi, long oceanSeed, float landcover, float oceanScaleMul, List<XZ> requireLandAt, bool requiresSpawnOffset, int noiseSizeOcean)
	{
		if (_initialized)
		{
			GenMaps modSystem = sapi.ModLoader.GetModSystem<GenMaps>();
			if (modSystem != null)
			{
				modSystem.noiseSizeOcean = noiseSizeOcean;
				modSystem.oceanGen = GenMaps.GetOceanMapGen(oceanSeed, landcover, TerraGenConfig.oceanMapScale, oceanScaleMul, requireLandAt, requiresSpawnOffset);
			}
		}
	}

	private static bool FalseLambdaToSkipOriginalMethod()
	{
		return false;
	}

	private static void CacheRiverModConfig()
	{
		PropertyInfo propertyInfo = AccessTools.Property(_riverConfigType, "Loaded");
		if (!(propertyInfo == null))
		{
			object value = propertyInfo.GetValue(null);
			if (value != null)
			{
				_maxValleyWidth = (double)AccessTools.Field(_riverConfigType, "maxValleyWidth").GetValue(value);
				HeightBoost = (int)AccessTools.Field(_riverConfigType, "heightBoost").GetValue(value);
				_topFactor = (float)AccessTools.Field(_riverConfigType, "topFactor").GetValue(value);
				_valleyStrengthMin = (float)AccessTools.Field(_riverConfigType, "valleyStrengthMin").GetValue(value);
				_valleyStrengthMax = (float)AccessTools.Field(_riverConfigType, "valleyStrengthMax").GetValue(value);
				_noiseExpansion = (float)AccessTools.Field(_riverConfigType, "noiseExpansion").GetValue(value);
				int num = (int)AccessTools.Field(_riverConfigType, "zoneSize").GetValue(value);
				int num2 = (int)AccessTools.Field(_riverConfigType, "zonesInRegion").GetValue(value);
				_regionSize = num * num2;
				_chunksInRegion = _regionSize / 32;
			}
		}
	}

	public static void SetupRiverLandforms(ICoreServerAPI sapi, ref float[][] terrainYThresholds)
	{
		if (!_initialized)
		{
			return;
		}
		object value = _instanceProperty.GetValue(null);
		if (value != null)
		{
			object[] array = new object[1] { terrainYThresholds };
			_setupRiverLandformsMethod.Invoke(value, array);
			terrainYThresholds = (float[][])array[0];
			ReanchorRiverLandformToSeaLevel(sapi, value, terrainYThresholds);
			if (terrainYThresholds.Length != 0)
			{
				RiverTerrainYThresholds = terrainYThresholds[^1];
			}
		}
	}

	private static void ReanchorRiverLandformToSeaLevel(ICoreServerAPI sapi, object apiInstance, float[][] terrainYThresholds)
	{
		if (sapi != null && !(_createRiverVariantMethod == null) && terrainYThresholds.Length != 0 && _createRiverVariantMethod.Invoke(apiInstance, null) is LandformVariant { TerrainYKeyPositions: not null } landformVariant && landformVariant.TerrainYKeyPositions.Length >= 4)
		{
			int num = TerrainGenerationLib.EffectiveMapSizeY(sapi.WorldManager.MapSizeY);
			float num2 = (float)TerraGenConfig.seaLevel / (float)num;
			float num3 = 256f / (float)num;
			float num4 = num2 / 110f * num3;
			landformVariant.TerrainYKeyPositions[0] = num2;
			landformVariant.TerrainYKeyPositions[1] = num2 + num4 * 4f;
			landformVariant.TerrainYKeyPositions[2] = num2 + num4 * 9f;
			landformVariant.TerrainYKeyPositions[3] = num2 + num4 * 15f;
			landformVariant.Init(sapi.WorldManager, 0);
			terrainYThresholds[^1] = landformVariant.TerrainYThresholds;
		}
	}

	public static RiverColumnInfluence[] GetRiverInfluenceForChunk(ICoreServerAPI sapi, int chunkX, int chunkZ, IServerChunk[] chunks)
	{
		if (!_initialized)
		{
			return null;
		}
		if (_instanceProperty.GetValue(null) == null)
		{
			return null;
		}
		object[] parameters = new object[3] { chunkX, chunkZ, chunks };
		if (!(_getSamplesMethod.Invoke(null, parameters) is Array { Length: not 0 } array))
		{
			return null;
		}
		RiverColumnInfluence[] array2 = new RiverColumnInfluence[1024];
		object value = _valleyNoiseField.GetValue(null);
		for (int i = 0; i < array.Length; i++)
		{
			object value2 = array.GetValue(i);
			double riverDistance = (double)_riverDistanceField.GetValue(value2);
			double bankFactor = (double)_bankFactorField.GetValue(value2);
			int worldX = chunkX * 32 + i % 32;
			int worldZ = chunkZ * 32 + i / 32;
			float riverLerp = CalculateRiverLerp(riverDistance, worldX, worldZ, value);
			array2[i] = new RiverColumnInfluence
			{
				RiverDistance = riverDistance,
				BankFactor = bankFactor,
				FlowVectorX = (float)_flowVectorXField.GetValue(value2),
				FlowVectorZ = (float)_flowVectorZField.GetValue(value2),
				RiverLerp = riverLerp
			};
		}
		return array2;
	}

	private static float CalculateRiverLerp(double riverDistance, int worldX, int worldZ, object valleyNoiseInstance)
	{
		if (riverDistance >= _maxValleyWidth)
		{
			return 1f;
		}
		float num = (float)_getNoiseMethod.Invoke(valleyNoiseInstance, new object[2] { worldX, worldZ });
		double num2 = num;
		num2 = Math.Clamp(num2 * (double)_noiseExpansion, -1.0, 1.0);
		num2 = (num2 + 1.0) / 2.0;
		num2 = Map(num2, 0.0, 1.0, 1f - _valleyStrengthMin, 1f - _valleyStrengthMax);
		if (num2 < 0.02)
		{
			num2 = 0.02;
		}
		float x = (float)GameMath.Lerp(num2, 1.0, InverseLerp(riverDistance, 0.0, _maxValleyWidth));
		return MathF.Pow(x, 2f);
	}

	public static void GetCarveRange(in RiverColumnInfluence influence, int seaLevel, int mapSizeY, out int carveBottom, out int carveTop)
	{
		int num = mapSizeY - seaLevel - TerrainGenerationLib.SeaLevelDropFromWorldLowering(mapSizeY);
		int num2 = (int)(influence.BankFactor * (double)num);
		int num3 = seaLevel + HeightBoost;
		carveBottom = num3 - num2;
		carveTop = num3 + (int)((float)num2 * _topFactor);
	}

	public static bool ShouldBeCarved(in RiverColumnInfluence influence, int posY, int seaLevel, int mapSizeY)
	{
		if (influence.RiverDistance > 0.0)
		{
			return false;
		}
		GetCarveRange(in influence, seaLevel, mapSizeY, out var carveBottom, out var carveTop);
		if (posY >= carveBottom)
		{
			return posY < carveTop;
		}
		return false;
	}

	public static void RegisterEvents(ICoreServerAPI sapi)
	{
		if (_eventApi == null && sapi != null)
		{
			_eventApi = sapi;
			_eventApi.Event.ChunkColumnUnloaded += OnChunkColumnUnloaded;
		}
	}

	private static void OnChunkColumnUnloaded(Vec3i chunkCoordinate)
	{
		_riverChunkCache.TryRemove((chunkCoordinate.X, chunkCoordinate.Z), out var _);
	}

	public static void CacheChunkRiverInfluence(int chunkX, int chunkZ, RiverColumnInfluence[] influence)
	{
		if (influence != null)
		{
			_riverChunkCache[(chunkX, chunkZ)] = influence;
		}
	}

	public static RiverColumnInfluence[] GetCachedRiverInfluence(int chunkX, int chunkZ)
	{
		_riverChunkCache.TryGetValue((chunkX, chunkZ), out var value);
		return value;
	}

	private static bool TryGetSegmentsNearChunk(int chunkX, int chunkZ, out Array segments)
	{
		segments = null;
		if (!_initialized || !_segmentGeometryReadable)
		{
			return false;
		}
		object value = _instanceProperty.GetValue(null);
		if (value == null)
		{
			return false;
		}
		segments = _getSegmentsInRangeMethod.Invoke(value, new object[2] { chunkX, chunkZ }) as Array;
		Array array = segments;
		if (array != null)
		{
			return array.Length > 0;
		}
		return false;
	}

	public static bool IsKnownRiverChunk(int chunkX, int chunkZ)
	{
		if (_riverChunkCache.TryGetValue((chunkX, chunkZ), out var value))
		{
			for (int i = 0; i < value.Length; i++)
			{
				if (value[i].RiverDistance <= 0.0)
				{
					return true;
				}
			}
			return false;
		}
		return HasRiverChannelInChunk(chunkX, chunkZ);
	}

	private static bool HasRiverChannelInChunk(int chunkX, int chunkZ)
	{
		if (!TryGetSegmentsNearChunk(chunkX, chunkZ, out var segments))
		{
			return false;
		}
		RegionLocalChunkCenter regionLocalChunkCenter = new RegionLocalChunkCenter(chunkX, chunkZ);
		for (int i = 0; i < segments.Length; i++)
		{
			RiverSegmentGeometry riverSegmentGeometry = new RiverSegmentGeometry(segments.GetValue(i));
			if (riverSegmentGeometry.DistanceToCenterline(regionLocalChunkCenter.X, regionLocalChunkCenter.Z) <= (double)riverSegmentGeometry.ChannelWidthNear(regionLocalChunkCenter.X, regionLocalChunkCenter.Z))
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsKnownRiverLargeChunk(int largeChunkX, int largeChunkZ)
	{
		int num = largeChunkX * 2;
		int num2 = largeChunkZ * 2;
		if (!IsKnownRiverChunk(num, num2) && !IsKnownRiverChunk(num + 1, num2) && !IsKnownRiverChunk(num, num2 + 1))
		{
			return IsKnownRiverChunk(num + 1, num2 + 1);
		}
		return true;
	}

	public static float GetRiverWidthAtChunk(int chunkX, int chunkZ)
	{
		if (!TryGetSegmentsNearChunk(chunkX, chunkZ, out var segments))
		{
			return 0f;
		}
		RegionLocalChunkCenter regionLocalChunkCenter = new RegionLocalChunkCenter(chunkX, chunkZ);
		float result = 0f;
		double num = double.MaxValue;
		for (int i = 0; i < segments.Length; i++)
		{
			RiverSegmentGeometry riverSegmentGeometry = new RiverSegmentGeometry(segments.GetValue(i));
			double num2 = riverSegmentGeometry.DistanceToCenterline(regionLocalChunkCenter.X, regionLocalChunkCenter.Z);
			if (num2 < num)
			{
				num = num2;
				result = riverSegmentGeometry.ChannelWidthNear(regionLocalChunkCenter.X, regionLocalChunkCenter.Z);
			}
		}
		return result;
	}

	public static (int worldX, int worldZ)? GetNearestRiverCenterlineWorldCoordinate(int chunkX, int chunkZ, float downstreamOffsetBlocks = 0f)
	{
		if (!TryGetSegmentsNearChunk(chunkX, chunkZ, out var segments))
		{
			return null;
		}
		RegionLocalChunkCenter regionLocalChunkCenter = new RegionLocalChunkCenter(chunkX, chunkZ);
		double num = double.MaxValue;
		double num2 = regionLocalChunkCenter.X;
		double num3 = regionLocalChunkCenter.Z;
		double num4 = 0.0;
		double num5 = 0.0;
		for (int i = 0; i < segments.Length; i++)
		{
			RiverSegmentGeometry riverSegmentGeometry = new RiverSegmentGeometry(segments.GetValue(i));
			double num6 = riverSegmentGeometry.DistanceToCenterline(regionLocalChunkCenter.X, regionLocalChunkCenter.Z);
			if (!(num6 >= num))
			{
				num = num6;
				(double projX, double projZ) tuple = ProjectPointOntoSegment(regionLocalChunkCenter.X, regionLocalChunkCenter.Z, riverSegmentGeometry.SegmentStart.X, riverSegmentGeometry.SegmentStart.Y, riverSegmentGeometry.SegmentEnd.X, riverSegmentGeometry.SegmentEnd.Y);
				num2 = tuple.projX;
				num3 = tuple.projZ;
				double num7 = riverSegmentGeometry.SegmentStart.X - riverSegmentGeometry.SegmentEnd.X;
				double num8 = riverSegmentGeometry.SegmentStart.Y - riverSegmentGeometry.SegmentEnd.Y;
				double num9 = Math.Sqrt(num7 * num7 + num8 * num8);
				if (num9 > double.Epsilon)
				{
					num4 = num7 / num9;
					num5 = num8 / num9;
				}
			}
		}
		double num10 = num2 + num4 * (double)downstreamOffsetBlocks;
		double num11 = num3 + num5 * (double)downstreamOffsetBlocks;
		int item = (int)(num10 + regionLocalChunkCenter.RegionOriginX);
		int item2 = (int)(num11 + regionLocalChunkCenter.RegionOriginZ);
		return (item, item2);
	}

	public static int MaxStreamLengthForRiverWidth(float riverWidth)
	{
		float num = WatershedsConfigAccess.STREAM_MINIMUM_BED_WIDTH(StreamType.Braided);
		float num2 = WatershedsConfigAccess.STREAM_BED_WIDTH_AT_ANCHOR(StreamType.Braided);
		int sTREAM_SCALING_ANCHOR_LENGTH = WatershedsConfigAccess.STREAM_SCALING_ANCHOR_LENGTH;
		float num3 = num2 - num;
		if (num3 <= 0f)
		{
			return 1;
		}
		float num4 = (riverWidth - num) / num3 * (float)sTREAM_SCALING_ANCHOR_LENGTH;
		return Math.Max(1, (int)num4);
	}

	public static int MaxStreamLengthForRiverDrainChunk(int chunkX, int chunkZ)
	{
		float riverWidthAtChunk = GetRiverWidthAtChunk(chunkX, chunkZ);
		if (riverWidthAtChunk <= 0f)
		{
			return 1;
		}
		return MaxStreamLengthForRiverWidth(riverWidthAtChunk);
	}

	public static int MaxStreamLengthForRiverDrainLargeChunk(int largeChunkX, int largeChunkZ)
	{
		int num = largeChunkX * 2;
		int num2 = largeChunkZ * 2;
		float num3 = 0f;
		for (int i = 0; i <= 1; i++)
		{
			for (int j = 0; j <= 1; j++)
			{
				float riverWidthAtChunk = GetRiverWidthAtChunk(num + i, num2 + j);
				if (riverWidthAtChunk > num3)
				{
					num3 = riverWidthAtChunk;
				}
			}
		}
		if (num3 <= 0f)
		{
			return 1;
		}
		return Math.Max(1, MaxStreamLengthForRiverWidth(num3) / 2);
	}

	public static RiverTerrainInfluence GetRiverTerrainInfluenceAtWorldPosition(int worldX, int worldZ)
	{
		if (!_initialized)
		{
			return RiverTerrainInfluence.None;
		}
		int num = worldX / 32;
		int num2 = worldZ / 32;
		if (_riverChunkCache.TryGetValue((num, num2), out var value))
		{
			int num3 = worldX - num * 32;
			int num4 = worldZ - num2 * 32;
			int num5 = num3 + num4 * 32;
			if (num5 >= 0 && num5 < value.Length)
			{
				return new RiverTerrainInfluence(value[num5].RiverLerp, value[num5].RiverDistance <= 0.0, value[num5].BankFactor);
			}
		}
		return ComputeRiverTerrainInfluenceFromSegments(worldX, worldZ, num, num2);
	}

	private static RiverTerrainInfluence ComputeRiverTerrainInfluenceFromSegments(int worldX, int worldZ, int chunkX, int chunkZ)
	{
		if (_getRiverRegionMethod == null || _sampleRiverMethod == null || _riverDistanceField == null || _bankFactorField == null)
		{
			return RiverTerrainInfluence.None;
		}
		object value = _instanceProperty.GetValue(null);
		if (value == null)
		{
			return RiverTerrainInfluence.None;
		}
		object obj = _getRiverRegionMethod.Invoke(value, new object[2] { chunkX, chunkZ });
		if (obj == null)
		{
			return RiverTerrainInfluence.None;
		}
		if (!(_getSegmentsInRangeMethod.Invoke(value, new object[2] { chunkX, chunkZ }) is Array { Length: not 0 } array))
		{
			return RiverTerrainInfluence.None;
		}
		object obj2 = _sampleRiverMethod.Invoke(null, new object[4] { worldX, worldZ, array, obj });
		if (obj2 == null)
		{
			return RiverTerrainInfluence.None;
		}
		double num = (double)_riverDistanceField.GetValue(obj2);
		double bankFactor = (double)_bankFactorField.GetValue(obj2);
		if (num >= _maxValleyWidth)
		{
			return RiverTerrainInfluence.None;
		}
		object value2 = _valleyNoiseField.GetValue(null);
		float riverLerp = CalculateRiverLerp(num, worldX, worldZ, value2);
		bool isInsideChannel = num <= 0.0;
		return new RiverTerrainInfluence(riverLerp, isInsideChannel, bankFactor);
	}

	public static RiverChunkDiagnostics GetRiverDiagnostics(int chunkX, int chunkZ)
	{
		RiverChunkDiagnostics result = new RiverChunkDiagnostics
		{
			HasRiver = IsKnownRiverChunk(chunkX, chunkZ)
		};
		if (!_initialized || !_riverTopologyReadable)
		{
			return result;
		}
		object value = _instanceProperty.GetValue(null);
		if (value == null)
		{
			return result;
		}
		if (!(_getSegmentsInRangeMethod.Invoke(value, new object[2] { chunkX, chunkZ }) is Array { Length: not 0 } array))
		{
			return result;
		}
		result.HasSegments = true;
		result.SegmentCount = array.Length;
		object value2 = array.GetValue(0);
		object value3 = _segmentRiverNodeField.GetValue(value2);
		if (value3 == null)
		{
			return result;
		}
		object value4 = _nodeRiverField.GetValue(value3);
		if (value4 == null)
		{
			return result;
		}
		object value5 = _riverNodesField.GetValue(value4);
		if (!(value5 is ICollection collection))
		{
			return result;
		}
		result.TotalNodes = collection.Count;
		int num = 0;
		object obj = value3;
		while (obj != null && num < 200)
		{
			obj = _nodeParentField.GetValue(obj);
			num++;
		}
		result.DownstreamNodes = num;
		result.UpstreamNodes = Math.Max(0, collection.Count - num);
		result.DownstreamChunks = num * 8;
		result.UpstreamChunks = Math.Max(1, result.UpstreamNodes * 8);
		return result;
	}

	private static double DistanceToLineSegment(double px, double pz, double ax, double az, double bx, double bz)
	{
		double num = bx - ax;
		double num2 = bz - az;
		double num3 = px - ax;
		double num4 = pz - az;
		double num5 = px - bx;
		double num6 = pz - bz;
		if ((ax - bx) * num5 + (az - bz) * num6 <= 0.0)
		{
			return Math.Sqrt(num5 * num5 + num6 * num6);
		}
		if (num * num3 + num2 * num4 <= 0.0)
		{
			return Math.Sqrt(num3 * num3 + num4 * num4);
		}
		return Math.Abs(num2 * num3 - num * num4) / Math.Sqrt(num * num + num2 * num2);
	}

	private static float ProjectionOnLine(double px, double pz, double ax, double az, double bx, double bz)
	{
		double num = bx - ax;
		double num2 = bz - az;
		double num3 = ((px - ax) * num + (pz - az) * num2) / (num * num + num2 * num2);
		return (float)((num3 < 0.0) ? 0.0 : ((num3 > 1.0) ? 1.0 : num3));
	}

	private static (double projX, double projZ) ProjectPointOntoSegment(double px, double pz, double ax, double az, double bx, double bz)
	{
		double num = bx - ax;
		double num2 = bz - az;
		double num3 = num * num + num2 * num2;
		if (num3 < double.Epsilon)
		{
			return (projX: ax, projZ: az);
		}
		double value = ((px - ax) * num + (pz - az) * num2) / num3;
		value = Math.Clamp(value, 0.0, 1.0);
		return (projX: ax + value * num, projZ: az + value * num2);
	}

	private static double Map(double value, double fromMin, double fromMax, double toMin, double toMax)
	{
		return toMin + (value - fromMin) / (fromMax - fromMin) * (toMax - toMin);
	}

	private static double InverseLerp(double value, double min, double max)
	{
		if (Math.Abs(max - min) < double.Epsilon)
		{
			return 0.0;
		}
		return (value - min) / (max - min);
	}

	public static void Reset()
	{
		RiverTerrainYThresholds = null;
		_initialized = false;
		_segmentGeometryReadable = false;
		_riverTopologyReadable = false;
		_riverChunkCache.Clear();
		ICoreServerAPI eventApi = _eventApi;
		if (eventApi != null)
		{
			eventApi.Event.ChunkColumnUnloaded -= OnChunkColumnUnloaded;
		}
		_eventApi = null;
	}
}
