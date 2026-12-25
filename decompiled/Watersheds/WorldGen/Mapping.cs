using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Caching.Memory;
using ProtoBuf;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.WorldGen;

public static class Mapping
{
	public enum CardinalDirection
	{
		SOUTH,
		WEST,
		NORTH,
		EAST
	}

	[ProtoContract]
	public struct MapCoordinateFloat(float X, float Z) : IEquatable<MapCoordinateFloat>
	{
		[ProtoMember(1)]
		public float X { get; set; } = X;

		[ProtoMember(2)]
		public float Z { get; set; } = Z;

		public override readonly string ToString()
		{
			return $"X: {X}, Z: {Z}";
		}

		public static MapCoordinateFloat operator /(MapCoordinateFloat a, float b)
		{
			return new MapCoordinateFloat
			{
				X = a.X / b,
				Z = a.Z / b
			};
		}

		public static MapCoordinateFloat operator *(MapCoordinateFloat a, float b)
		{
			return new MapCoordinateFloat
			{
				X = a.X * b,
				Z = a.Z * b
			};
		}

		public static MapCoordinateFloat operator %(MapCoordinateFloat a, float b)
		{
			return new MapCoordinateFloat
			{
				X = a.X % b,
				Z = a.Z % b
			};
		}

		public static MapCoordinateFloat operator +(MapCoordinateFloat a, MapCoordinateFloat b)
		{
			return new MapCoordinateFloat
			{
				X = a.X + b.X,
				Z = a.Z + b.Z
			};
		}

		public static MapCoordinateFloat operator -(MapCoordinateFloat a, MapCoordinateFloat b)
		{
			return new MapCoordinateFloat
			{
				X = a.X - b.X,
				Z = a.Z - b.Z
			};
		}

		public static bool operator ==(MapCoordinateFloat left, MapCoordinateFloat right)
		{
			if (left.X == right.X)
			{
				return left.Z == right.Z;
			}
			return false;
		}

		public static bool operator !=(MapCoordinateFloat left, MapCoordinateFloat right)
		{
			return !(left == right);
		}

		public readonly bool Equals(MapCoordinateFloat other)
		{
			if (X.Equals(other.X))
			{
				return Z.Equals(other.Z);
			}
			return false;
		}

		public override readonly bool Equals(object obj)
		{
			if (obj is MapCoordinateFloat other)
			{
				return Equals(other);
			}
			return false;
		}

		public override readonly int GetHashCode()
		{
			return HashCode.Combine(X, Z);
		}
	}

	public class CardinalNeighbourCoords
	{
		public readonly SmallChunkMapCoordinate chunkWithNeighbours;

		public readonly SmallChunkMapCoordinate north;

		public readonly SmallChunkMapCoordinate east;

		public readonly SmallChunkMapCoordinate south;

		public readonly SmallChunkMapCoordinate west;

		public readonly List<SmallChunkMapCoordinate> neighbourList;

		public CardinalNeighbourCoords(SmallChunkMapCoordinate chunkWithNeighbours)
		{
			this.chunkWithNeighbours = chunkWithNeighbours;
			north = new SmallChunkMapCoordinate(chunkWithNeighbours.X, chunkWithNeighbours.Z - 1);
			east = new SmallChunkMapCoordinate(chunkWithNeighbours.X + 1, chunkWithNeighbours.Z);
			south = new SmallChunkMapCoordinate(chunkWithNeighbours.X, chunkWithNeighbours.Z + 1);
			west = new SmallChunkMapCoordinate(chunkWithNeighbours.X - 1, chunkWithNeighbours.Z);
			int num = 4;
			List<SmallChunkMapCoordinate> list = new List<SmallChunkMapCoordinate>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<SmallChunkMapCoordinate> span = CollectionsMarshal.AsSpan(list);
			span[0] = north;
			span[1] = east;
			span[2] = south;
			span[3] = west;
			neighbourList = list;
		}
	}

	public struct ThreadLocalTempData
	{
		public double[] LerpedAmplitudes;

		public double[] LerpedThresholds;
	}

	public struct WeightedTaper
	{
		public float TerrainYPos;

		public float Weight;
	}

	public struct RegionMapCorners
	{
		public int UpLeft = 0;

		public int UpRight = 0;

		public int BotLeft = 0;

		public int BotRight = 0;

		public RegionMapCorners(IntDataMap2D regionMap, int regionChunkSize, MapCoordinate chunkInRegionCoordinate)
		{
			if (regionMap != null && regionMap.Data.Length != 0)
			{
				float num = (float)regionMap.InnerSize / (float)regionChunkSize;
				UpLeft = regionMap.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num), (int)((float)chunkInRegionCoordinate.Z * num));
				UpRight = regionMap.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num + num), (int)((float)chunkInRegionCoordinate.Z * num));
				BotLeft = regionMap.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num), (int)((float)chunkInRegionCoordinate.Z * num + num));
				BotRight = regionMap.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num + num), (int)((float)chunkInRegionCoordinate.Z * num + num));
			}
		}
	}

	public static class ThreadSafeRegionCache
	{
		private static MemoryCache _MasterCache;

		private static readonly object _initLock = new object();

		private const int RegionLockStripeCount = 64;

		private static readonly ConcurrentDictionary<string, object[]> regionLockStripesByType = new ConcurrentDictionary<string, object[]>();

		private static readonly ConcurrentDictionary<string, Func<MapLayerBase>> generatorFactories = new ConcurrentDictionary<string, Func<MapLayerBase>>();

		private static readonly ConcurrentDictionary<string, ThreadLocal<MapLayerBase>> threadLocalGenerators = new ConcurrentDictionary<string, ThreadLocal<MapLayerBase>>();

		private static readonly ConcurrentDictionary<string, Action<IntDataMap2D, int, int>> postProcessors = new ConcurrentDictionary<string, Action<IntDataMap2D, int, int>>();

		private static long residentRegionMapBytes;

		private static MemoryCache MasterCache
		{
			get
			{
				if (_MasterCache == null)
				{
					lock (_initLock)
					{
						if (_MasterCache == null)
						{
							_MasterCache = new MemoryCache(new MemoryCacheOptions
							{
								SizeLimit = WatershedsConfigAccess.REGION_MAP_MASTER_CACHE_SIZE_LIMIT,
								CompactionPercentage = 0.1
							});
						}
					}
				}
				return _MasterCache;
			}
		}

		public static int ResidentRegionMapCount
		{
			get
			{
				try
				{
					return MasterCache.Count;
				}
				catch
				{
					return 0;
				}
			}
		}

		public static long ResidentRegionMapBytes => Math.Max(0L, Interlocked.Read(in residentRegionMapBytes));

		public static int RegionMapEntryLimit => WatershedsConfigAccess.REGION_MAP_MASTER_CACHE_SIZE_LIMIT;

		private static object[] CreateStripePool()
		{
			object[] array = new object[64];
			for (int i = 0; i < 64; i++)
			{
				array[i] = new object();
			}
			return array;
		}

		public static void RegisterPostProcessor(string mapType, Action<IntDataMap2D, int, int> postProcessor)
		{
			postProcessors[mapType] = postProcessor;
		}

		public static void RegisterGeneratorFactory(string mapType, Func<MapLayerBase> factory)
		{
			generatorFactories[mapType] = factory;
			ThreadLocal<MapLayerBase> value = new ThreadLocal<MapLayerBase>(() => factory(), trackAllValues: false);
			if (threadLocalGenerators.TryRemove(mapType, out var value2))
			{
				value2.Dispose();
			}
			threadLocalGenerators[mapType] = value;
		}

		private static MapLayerBase GetThreadLocalGenerator(string mapType)
		{
			if (threadLocalGenerators.TryGetValue(mapType, out var value))
			{
				return value.Value;
			}
			return null;
		}

		private static object GetRegionLock(string mapType, MapCoordinate regionCoordinate)
		{
			object[] orAdd = regionLockStripesByType.GetOrAdd(mapType, (string _) => CreateStripePool());
			int num = HashCode.Combine(regionCoordinate.X, regionCoordinate.Z);
			return orAdd[(uint)num % 64u];
		}

		public static IntDataMap2D GetRegionMap(MapCoordinate regionCoordinate, int regionSize, int padding, int mapScale, MapLayerBase mapGen, string mapType)
		{
			if (mapGen == null)
			{
				throw new ArgumentNullException("mapGen", "Map generator for '" + mapType + "' is null.");
			}
			string text = $"{mapType}:{regionCoordinate.X}:{regionCoordinate.Z}:{mapGen.GetType().Name}";
			try
			{
				if (MasterCache.TryGetValue<IntDataMap2D>(text, out IntDataMap2D value))
				{
					return value;
				}
				object regionLock = GetRegionLock(mapType, regionCoordinate);
				Stopwatch stopwatch = Stopwatch.StartNew();
				lock (regionLock)
				{
					stopwatch.Stop();
					if (MasterCache.TryGetValue<IntDataMap2D>(text, out value))
					{
						return value;
					}
					RecordMapTypeMiss(mapType);
					value = GenerateNewMap(regionCoordinate, regionSize, padding, mapScale, mapGen, mapType);
					CacheRegionMap(text, value);
				}
				return value;
			}
			catch (ObjectDisposedException)
			{
				return GenerateNewMap(regionCoordinate, regionSize, padding, mapScale, mapGen, mapType);
			}
		}

		public static IntDataMap2D GetOrAddRegionMap(string mapType, MapCoordinate regionCoordinate, Func<IntDataMap2D> factory)
		{
			string text = ExternalMapKey(mapType, regionCoordinate);
			try
			{
				if (MasterCache.TryGetValue<IntDataMap2D>(text, out IntDataMap2D value))
				{
					return value;
				}
				lock (GetRegionLock(mapType, regionCoordinate))
				{
					if (MasterCache.TryGetValue<IntDataMap2D>(text, out value))
					{
						return value;
					}
					value = factory();
					if (value == null)
					{
						return null;
					}
					PostProcessAndCacheExternalMap(mapType, regionCoordinate, text, value);
				}
				return value;
			}
			catch (ObjectDisposedException)
			{
				return factory();
			}
		}

		public static void StoreRegionMap(string mapType, MapCoordinate regionCoordinate, IntDataMap2D map)
		{
			if (map == null)
			{
				return;
			}
			try
			{
				PostProcessAndCacheExternalMap(mapType, regionCoordinate, ExternalMapKey(mapType, regionCoordinate), map);
			}
			catch (ObjectDisposedException)
			{
			}
		}

		private static string ExternalMapKey(string mapType, MapCoordinate regionCoordinate)
		{
			return $"{mapType}:{regionCoordinate.X}:{regionCoordinate.Z}";
		}

		private static void PostProcessAndCacheExternalMap(string mapType, MapCoordinate regionCoordinate, string masterKey, IntDataMap2D map)
		{
			if (postProcessors.TryGetValue(mapType, out var value))
			{
				value(map, regionCoordinate.X, regionCoordinate.Z);
			}
			CacheRegionMap(masterKey, map);
		}

		private static void CacheRegionMap(string masterKey, IntDataMap2D map)
		{
			long value = MeasureRegionMapBytes(map);
			MemoryCacheEntryOptions options = new MemoryCacheEntryOptions
			{
				Size = 1L,
				SlidingExpiration = TimeSpan.FromMinutes(30L)
			};
			options.RegisterPostEvictionCallback((object key, object? obj, EvictionReason reason, object? state) =>
			{
				Interlocked.Add(ref residentRegionMapBytes, -MeasureRegionMapBytes(obj as IntDataMap2D));
			});
			Interlocked.Add(ref residentRegionMapBytes, value);
			MasterCache.Set(masterKey, map, options);
		}

		private static long MeasureRegionMapBytes(IntDataMap2D map)
		{
			if (map?.Data == null)
			{
				return 0L;
			}
			return (long)map.Data.Length * 4L + 64;
		}

		private static IntDataMap2D GenerateNewMap(MapCoordinate regionCoordinate, int regionSize, int padding, int mapScale, MapLayerBase mapGen, string mapType)
		{
			IntDataMap2D intDataMap2D = new IntDataMap2D();
			int num = regionSize / mapScale;
			Stopwatch stopwatch = Stopwatch.StartNew();
			MapLayerBase threadLocalGenerator = GetThreadLocalGenerator(mapType);
			if (threadLocalGenerator != null)
			{
				intDataMap2D.Data = threadLocalGenerator.GenLayer(regionCoordinate.X * num - padding, regionCoordinate.Z * num - padding, num + 2 * padding, num + 2 * padding);
			}
			else
			{
				lock (mapGen)
				{
					intDataMap2D.Data = mapGen.GenLayer(regionCoordinate.X * num - padding, regionCoordinate.Z * num - padding, num + 2 * padding, num + 2 * padding);
				}
			}
			stopwatch.Stop();
			switch (mapType)
			{
			default:
				_ = mapType == "climate";
				break;
			case "coastal":
			case "landform":
			case "upheaval":
			case "ocean":
				break;
			}
			intDataMap2D.Size = num + 2 * padding;
			intDataMap2D.TopLeftPadding = padding;
			intDataMap2D.BottomRightPadding = padding;
			if (postProcessors.TryGetValue(mapType, out var value))
			{
				value(intDataMap2D, regionCoordinate.X, regionCoordinate.Z);
			}
			if (mapType == "landform")
			{
				TerraPretyUpliftBridge.CaptureAfterLandformGen(regionCoordinate.X, regionCoordinate.Z);
			}
			return intDataMap2D;
		}

		private static void RecordMapTypeMiss(string mapType)
		{
			switch (mapType)
			{
			case "upheaval":
				return;
			case "ocean":
				return;
			case "coastal":
				return;
			}
			_ = mapType == "climate";
		}

		public static void Dispose()
		{
			_MasterCache?.Dispose();
			_MasterCache = null;
			foreach (KeyValuePair<string, ThreadLocal<MapLayerBase>> threadLocalGenerator in threadLocalGenerators)
			{
				threadLocalGenerator.Value?.Dispose();
			}
			threadLocalGenerators.Clear();
			generatorFactories.Clear();
			postProcessors.Clear();
		}

		public static void ClearMasterCache()
		{
			_MasterCache?.Dispose();
			_MasterCache = null;
		}
	}

	public const int SOUTH_ANGLE = 270;

	public const int WEST_ANGLE = 0;

	public const int NORTH_ANGLE = 90;

	public const int EAST_ANGLE = 180;

	public const int CHUNK_SIZE = 32;

	public static PolarVector CardinalVectorToDegreesPolarVector(Vec2d cardinalVector)
	{
		double num = cardinalVector.Length();
		double num2 = (Math.Atan2(cardinalVector.Y, cardinalVector.X) + Math.PI) * (180.0 / Math.PI);
		return new PolarVector((float)num2, (float)num);
	}

	public static Vec2d SlopeToCardinalVector(Slope slope)
	{
		double num = (slope.DegreesAngle + 180.0) % 360.0;
		double num2 = num * Math.PI / 180.0;
		double x = slope.Magnitude * Math.Cos(num2);
		double y = slope.Magnitude * Math.Sin(num2);
		return new Vec2d(x, y);
	}

	public static double GetDifferenceBetweenDegreeAngles(double fromAngle, double toAngle, bool signed = false)
	{
		double num = fromAngle - toAngle;
		if (num < 0.0)
		{
			num = ((!(num >= -180.0)) ? (0.0 - (360.0 + num)) : (0.0 - num));
		}
		else
		{
			num = ((!(num <= 180.0)) ? (360.0 - num) : (0.0 - num));
		}
		if (!signed)
		{
			num = Math.Abs(num);
		}
		return num;
	}

	public static double AdjustAngle(double angle, double adjustToAngle, double adjustmentRateCoefficient, double adjustmentLimit = double.MaxValue)
	{
		double differenceBetweenDegreeAngles = GetDifferenceBetweenDegreeAngles(angle, adjustToAngle, signed: true);
		double num = ((!(differenceBetweenDegreeAngles >= 0.0)) ? (Math.Max(differenceBetweenDegreeAngles, 0.0 - adjustmentLimit) * adjustmentRateCoefficient) : (Math.Min(differenceBetweenDegreeAngles, adjustmentLimit) * adjustmentRateCoefficient));
		double num2 = (angle + num) % 360.0;
		if (num2 < 0.0)
		{
			num2 = 360.0 + num2;
		}
		return num2;
	}

	public static SmallChunkMapCoordinate WorldToMapChunkCoordinate(int worldX, int worldZ)
	{
		return new SmallChunkMapCoordinate(worldX / 32, worldZ / 32);
	}

	public static float SampleOceanOpacity(int worldX, int worldZ)
	{
		WatershedsMod instance = WatershedsMod.Instance;
		MapLayerBase mapLayerBase = instance?.OceanDepthGenerator;
		if (instance?.serverAPI == null || mapLayerBase == null)
		{
			return 0f;
		}
		SmallChunkMapCoordinate smallChunkMapCoordinate = WorldToMapChunkCoordinate(worldX, worldZ);
		int chunkRegionSizeInChunks = MagicNum.ChunkRegionSizeInChunks;
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / chunkRegionSizeInChunks, smallChunkMapCoordinate.Z / chunkRegionSizeInChunks);
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X % chunkRegionSizeInChunks, smallChunkMapCoordinate.Z % chunkRegionSizeInChunks);
		int regionSize = instance.serverAPI.WorldManager.RegionSize;
		IntDataMap2D regionMap = ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, 5, TerraGenConfig.oceanMapScale, mapLayerBase, "ocean");
		RegionMapCorners regionMapCorners = new RegionMapCorners(regionMap, chunkRegionSizeInChunks, chunkInRegionCoordinate);
		int num = worldX - smallChunkMapCoordinate.X * 32;
		int num2 = worldZ - smallChunkMapCoordinate.Z * 32;
		return GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)num * (1f / 32f), (float)num2 * (1f / 32f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int ChunkIndex3d(int x, int y, int z)
	{
		return (y * 32 + z) * 32 + x;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int ChunkIndex2d(int x, int z)
	{
		return z * 32 + x;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long MapChunkCoordinateIndex2d(SmallChunkMapCoordinate mapCoord, int mapSizeX)
	{
		return (long)mapCoord.Z * (long)mapSizeX + mapCoord.X;
	}

	public static string DegreeAngleToOrdinalDirection(double degreeAngle)
	{
		degreeAngle = Math.Abs(degreeAngle);
		degreeAngle %= 360.0;
		if (degreeAngle >= 22.5 && degreeAngle <= 62.5)
		{
			return "NW";
		}
		if (degreeAngle >= 62.5 && degreeAngle <= 112.5)
		{
			return "N";
		}
		if (degreeAngle >= 112.5 && degreeAngle <= 157.5)
		{
			return "NE";
		}
		if (degreeAngle >= 157.5 && degreeAngle <= 202.5)
		{
			return "E";
		}
		if (degreeAngle >= 202.5 && degreeAngle <= 247.5)
		{
			return "SE";
		}
		if (degreeAngle >= 247.5 && degreeAngle <= 292.5)
		{
			return "S";
		}
		if (degreeAngle >= 292.5 && degreeAngle <= 337.5)
		{
			return "SW";
		}
		if ((degreeAngle >= 337.5 || degreeAngle <= 22.5) ? true : false)
		{
			return "W";
		}
		return null;
	}

	public static bool AreChunksAdjacent(SmallChunkMapCoordinate chunkOneCoord, SmallChunkMapCoordinate chunkTwoCoord)
	{
		int num = Math.Abs(chunkOneCoord.X - chunkTwoCoord.X);
		int num2 = Math.Abs(chunkOneCoord.Z - chunkTwoCoord.Z);
		if (num != 1 || num2 != 0)
		{
			if (num == 0)
			{
				return num2 == 1;
			}
			return false;
		}
		return true;
	}
}
