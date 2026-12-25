using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.Config;
using Watersheds.Groundwater;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.GenMapsReplacement;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.StreamSystems;
using Watersheds.WorldGen.StreamSystems.StreamMapping;
using Watersheds.WorldGen.Terrain.Erosion;
using Watersheds.WorldGen.Water;
using Watersheds.WorldGen.WatershedChunks;

namespace Watersheds.WorldGen.Terrain;

public class WatershedsGenTerra : ModStdWorldGen
{
	private readonly record struct SingleStreamHeightKey(ChunkScale Scale, int DrainX, int DrainZ, WorldMapCoordinate Coordinate);

	private struct ColumnResult
	{
		public BitArray ColumnBlockSolidities;

		public int WaterBlockID;
	}

	public readonly record struct BlockColumnWaterInfo
	{
		public MapCoordinate BlockColumnInChunkCoordinate { get; init; }

		public WorldMapCoordinate WorldCoordinate { get; init; }

		public StreamMapSample StreamSample { get; init; }

		public int BlockColumnCenterHeight { get; init; }

		public int? UpstreamBankCeiling { get; init; }

		public int? NearestLeftBankHeight { get; init; }

		public int? NearestRightBankHeight { get; init; }

		public int? NearestLeftBankHeightAllStreams { get; init; }

		public int? NearestRightBankHeightAllStreams { get; init; }
	}

	private ICoreServerAPI api;

	private int maxThreads;

	public ConcurrentDictionary<int, LerpedWeightedIndex2DMap> LandformMapByRegion = new ConcurrentDictionary<int, LerpedWeightedIndex2DMap>();

	private readonly ConcurrentDictionary<int, IntDataMap2D> forestMapByRegion = new ConcurrentDictionary<int, IntDataMap2D>();

	private readonly ConcurrentDictionary<int, IntDataMap2D> shrubMapByRegion = new ConcurrentDictionary<int, IntDataMap2D>();

	private readonly BoundedLruDictionary<WorldMapCoordinate, int> postStreamHeightCache = new BoundedLruDictionary<WorldMapCoordinate, int>(32768);

	private readonly BoundedLruDictionary<SingleStreamHeightKey, int> singleStreamHeightCache = new BoundedLruDictionary<SingleStreamHeightKey, int>(32768);

	public LandformsWorldProperty landforms;

	private float[][] terrainYThresholds;

	private IWorldGenBlockAccessor blockAccessor;

	private ColumnResult[] columnResults;

	private int[] borderIndicesByCardinal;

	[ThreadStatic]
	private static WorldMapCoordinate[] tileCoordinatesScratch;

	[ThreadStatic]
	private static TerrainGenerationLib.VectorXZ[] tileDistortionsScratch;

	private const double DrainChunkFlowMagnitude = 99999.0;

	public static WatershedGeneration WatershedGeneration => (WatershedsMod.Instance ?? throw new OperationCanceledException("WatershedsMod disposed during terrain sampling.")).watershedGeneration;

	public int RegionMapSize { get; private set; }

	public int MapSizeY => api.WorldManager.MapSizeY;

	public int RegionSize => api.WorldManager.RegionSize;

	public int RegionChunkSize { get; private set; }

	public float NoiseScale { get; private set; }

	public int NumberOfOctaves { get; private set; }

	public WatershedsNormalizedSimplexFractalNoise TerrainNoise { get; private set; }

	public WatershedsNormalizedSimplexFractalNoise TerrainDepthCappedNoise { get; private set; }

	public SimplexNoise Distort2dx { get; private set; }

	public SimplexNoise Distort2dz { get; private set; }

	public NormalizedSimplexNoise GeoUpheavalNoise { get; private set; }

	public SimplexNoise[] StreamRoughnessOctaves { get; private set; }

	public ThreadLocal<Mapping.ThreadLocalTempData> TempDataThreadLocal { get; private set; }

	public override bool ShouldLoad(EnumAppSide side)
	{
		return side == EnumAppSide.Server;
	}

	public override double ExecuteOrder()
	{
		return 0.0;
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		WatershedsMod.Instance.watershedsGenTerra = this;
		this.api = api;
		api.Event.ServerRunPhase(EnumServerRunPhase.LoadGamePre, LoadGamePre);
		api.Event.InitWorldGenerator(InitWorldGen, "standard");
		api.Event.ChunkColumnGeneration(OnChunkColumnGen, EnumWorldGenPass.Terrain, "standard");
		api.Event.GetWorldgenBlockAccessor(OnWorldGenBlockAccessor);
	}

	private void OnWorldGenBlockAccessor(IChunkProviderThread chunkProvider)
	{
		blockAccessor = chunkProvider.GetBlockAccessor(updateHeightmap: true);
	}

	public override void AssetsFinalize(ICoreAPI coreApi)
	{
		if (coreApi.Side == EnumAppSide.Server)
		{
			api = (ICoreServerAPI)coreApi;
			EnsureSeaLevelSet();
		}
	}

	private void LoadGamePre()
	{
		EnsureSeaLevelSet();
	}

	private void EnsureSeaLevelSet()
	{
		if (!(api.WorldManager.SaveGame.WorldType != "standard"))
		{
			if (api.World.SeaLevel == 110)
			{
				int seaLevel = TerrainGenerationLib.DefaultSeaLevelFor(TerrainGenerationLib.EffectiveMapSizeY(api.WorldManager.MapSizeY));
				api.WorldManager.SetSeaLevel(seaLevel);
			}
			TerraGenConfig.seaLevel = api.World.SeaLevel;
			Climate.Sealevel = api.World.SeaLevel;
		}
	}

	public void InitWorldGen()
	{
		LoadGlobalConfig(api);
		LandformMapByRegion.Clear();
		forestMapByRegion.Clear();
		shrubMapByRegion.Clear();
		postStreamHeightCache.Clear();
		singleStreamHeightCache.Clear();
		WatershedsNoiseLandforms.LoadLandforms(api);
		landforms = WatershedsNoiseLandforms.Landforms;
		terrainYThresholds = new float[landforms.LandFormsByIndex.Length][];
		if (WatershedsMod.IsRiversLoaded)
		{
			RiversCompatibility.SetupRiverLandforms(api, ref terrainYThresholds);
		}
		maxThreads = Math.Min(Environment.ProcessorCount, api.Server.Config.HostedMode ? 4 : 10);
		if (api.Server.ReducedServerThreads && maxThreads > 1)
		{
			maxThreads = 2;
		}
		RegionMapSize = (int)Math.Ceiling((double)api.WorldManager.MapSizeX / (double)api.WorldManager.RegionSize);
		RegionChunkSize = RegionSize / 32;
		NoiseScale = Math.Max(1f, (float)TerrainGenerationLib.EffectiveMapSizeY(api.WorldManager.MapSizeY) / 256f);
		NumberOfOctaves = TerraGenConfig.GetTerrainOctaveCount(TerrainGenerationLib.EffectiveMapSizeY(api.WorldManager.MapSizeY));
		TerrainNoise = WatershedsNormalizedSimplexFractalNoise.FromDefaultOctaves(NumberOfOctaves, 0.00030618621784789723 / (double)NoiseScale, 0.9, api.WorldManager.Seed);
		TerrainDepthCappedNoise = WatershedsNormalizedSimplexFractalNoise.FromDefaultOctaves(NumberOfOctaves, 0.00030618621784789723 / (double)NoiseScale, 0.9, api.WorldManager.Seed);
		Distort2dx = new SimplexNoise(new double[4] { 55.0, 40.0, 30.0, 10.0 }, TerrainGenerationLib.ScaleAdjustedFreqs(new double[4] { 0.2, 0.4, 0.8, 1.5384615384615383 }, NoiseScale), api.World.Seed + 9876);
		Distort2dz = new SimplexNoise(new double[4] { 55.0, 40.0, 30.0, 10.0 }, TerrainGenerationLib.ScaleAdjustedFreqs(new double[4] { 0.2, 0.4, 0.8, 1.5384615384615383 }, NoiseScale), api.World.Seed + 9876 + 2);
		GeoUpheavalNoise = new NormalizedSimplexNoise(new double[6] { 55.0, 40.0, 30.0, 15.0, 7.0, 4.0 }, TerrainGenerationLib.ScaleAdjustedFreqs(new double[6]
		{
			186.0 / 1023.0,
			0.4,
			48.0 / 55.0,
			1.6783216783216783,
			2.6666666666666665,
			4.8
		}, NoiseScale), api.World.Seed + 9876 + 1);
		StreamRoughnessOctaves = CreateStreamRoughnessOctaves();
		TempDataThreadLocal = new ThreadLocal<Mapping.ThreadLocalTempData>(() => new Mapping.ThreadLocalTempData
		{
			LerpedAmplitudes = new double[NumberOfOctaves],
			LerpedThresholds = new double[NumberOfOctaves]
		});
		columnResults = new ColumnResult[1024];
		for (int num = 0; num < 1024; num++)
		{
			columnResults[num].ColumnBlockSolidities = new BitArray(api.WorldManager.MapSizeY);
		}
		borderIndicesByCardinal = new int[8];
		borderIndicesByCardinal[(int)Cardinal.NorthEast] = 992;
		borderIndicesByCardinal[(int)Cardinal.SouthEast] = 0;
		borderIndicesByCardinal[(int)Cardinal.SouthWest] = 31;
		borderIndicesByCardinal[(int)Cardinal.NorthWest] = 1023;
	}

	private SimplexNoise[] CreateStreamRoughnessOctaves()
	{
		SimplexNoise[] array = new SimplexNoise[NumberOfOctaves];
		double num = 0.01 / (double)NoiseScale;
		for (int i = 0; i < NumberOfOctaves; i++)
		{
			double num2 = num * Math.Pow(2.0, i);
			array[i] = new SimplexNoise(new double[1] { 1.0 }, new double[1] { num2 }, api.World.Seed + 54321 + i);
		}
		return array;
	}

	private void OnChunkColumnGen(IChunkColumnGenerateRequest request)
	{
		if (WatershedsMod.Instance == null)
		{
			return;
		}
		try
		{
			StoryStructureCoastalOverride.EnsureInitialized(api);
			StoryStructureStreamExclusion.EnsureInitialized(api);
			EnsureLandformsAndThresholdsInitialized();
			RiverColumnInfluence[] array = null;
			if (WatershedsMod.IsRiversLoaded)
			{
				array = RiversCompatibility.GetRiverInfluenceForChunk(api, request.ChunkX, request.ChunkZ, request.Chunks);
				RiversCompatibility.CacheChunkRiverInfluence(request.ChunkX, request.ChunkZ, array);
			}
			WatershedGeneration.AddWatershedChunkEvent(request);
			Generate(request.Chunks, request.ChunkX, request.ChunkZ, array);
		}
		catch (OperationCanceledException) when (WatershedsMod.Instance == null)
		{
		}
	}

	private void EnsureLandformsAndThresholdsInitialized()
	{
		if (landforms == null)
		{
			if (WatershedsNoiseLandforms.Landforms == null)
			{
				WatershedsNoiseLandforms.LoadLandforms(api);
			}
			landforms = WatershedsNoiseLandforms.Landforms;
			terrainYThresholds = new float[landforms.LandFormsByIndex.Length][];
		}
		if (terrainYThresholds[0] == null)
		{
			for (int i = 0; i < landforms.LandFormsByIndex.Length; i++)
			{
				terrainYThresholds[i] = landforms.LandFormsByIndex[i].TerrainYThresholds;
			}
		}
	}

	private void Generate(IServerChunk[] chunks, int chunkX, int chunkZ, RiverColumnInfluence[] riverInfluence)
	{
		SmallChunkMapCoordinate smallChunkMapCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(smallChunkMapCoordinate, RegionChunkSize, RegionSize, LandformMapByRegion, RegionMapSize, landforms, NumberOfOctaves, 32, includeClimate: true);
		ushort[] rainHeightMap = chunks[0].MapChunk.RainHeightMap;
		ushort[] worldGenTerrainHeightMap = chunks[0].MapChunk.WorldGenTerrainHeightMap;
		int mapSizeY = api.WorldManager.MapSizeY;
		int taperThreshold = (int)((float)mapSizeY * 0.9f);
		double geoUpheavalAmplitude = 255.0;
		TpCoastCorners cornersForChunk = TerraPretyCoastMapBridge.GetCornersForChunk(chunks[0].MapChunk.MapRegion, chunkX, chunkZ, RegionChunkSize);
		var (blockColumnsNeedingWater, streamColumnWork, streamBankBlockTracker, isChunkInfluencedByAStream, watershedChunk, largeWatershedChunk, massiveWatershedChunk) = SetupStreamInfluence(smallChunkMapCoordinate);
		var (dictionary, dictionary2, dictionary3) = PreResolveStreamMaps(watershedChunk, largeWatershedChunk, massiveWatershedChunk);
		TerrainPassStreamMaps.Publish(chunkX, chunkZ, dictionary, dictionary2, dictionary3);
		ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache = new ConcurrentDictionary<WorldMapCoordinate, int>();
		ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache = new ConcurrentDictionary<SingleStreamHeightKey, int>();
		bool eROSION_ENABLED = WatershedsConfigAccess.EROSION_ENABLED;
		float erosionValleyAltitude = WatershedsMod.SeaLevel;
		float erosionPeakAltitude = api.WorldManager.MapSizeY;
		GenTerraSampler terrainSampler = WatershedsMod.Instance?.terrainSampler;
		int seed = api.World.Seed;
		ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> erosionSlopeCache = (eROSION_ENABLED ? new ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult>() : null);
		GenerateTerrainColumns(context, mapSizeY, taperThreshold, geoUpheavalAmplitude, blockColumnsNeedingWater, isChunkInfluencedByAStream, watershedChunk, largeWatershedChunk, massiveWatershedChunk, dictionary, dictionary2, dictionary3, blockColumnHeightCache, singleStreamBankHeightCache, riverInfluence, eROSION_ENABLED, erosionValleyAltitude, erosionPeakAltitude, terrainSampler, seed, erosionSlopeCache, cornersForChunk);
		Dictionary<int, List<(BlockPos, int, StreamMapSample)>> streamWaterInAChunkYPositionWithBlockId = ProcessStreamWaterPlacement(context, blockColumnsNeedingWater, streamBankBlockTracker, riverInfluence);
		SetBlocksToChunks(chunks, context, streamWaterInAChunkYPositionWithBlockId, worldGenTerrainHeightMap, rainHeightMap, mapSizeY, streamColumnWork, riverInfluence);
		WatershedsMod.Instance?.watershedGeneration?.StreamColumnHandoff?.Publish(chunkX, chunkZ, streamColumnWork);
		StoreWatershedFlowInChunkModdata(chunks[0], watershedChunk);
		StoreGroundwaterDataInChunkModdata(chunks[0], watershedChunk, rainHeightMap, smallChunkMapCoordinate);
	}

	private static (ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, StreamColumnWork columnWork, StreamBankBlockTracker streamBankBlockTracker, bool isChunkInfluencedByAStream, SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk) SetupStreamInfluence(SmallChunkMapCoordinate chunkCoordinate)
	{
		ConcurrentQueue<BlockColumnWaterInfo> item = new ConcurrentQueue<BlockColumnWaterInfo>();
		StreamColumnWork streamColumnWork = null;
		StreamBankBlockTracker item2 = null;
		bool item3 = false;
		MassiveWatershedChunk massiveWatershedChunk = null;
		if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			MassiveChunkMapCoordinate massiveChunkMapCoordinate = chunkCoordinate.ToLargeChunkCoordinate().ToMassiveChunkCoordinate();
			massiveWatershedChunk = WatershedGeneration.EnsureMassiveChunkToCeiling(massiveChunkMapCoordinate.X, massiveChunkMapCoordinate.Z);
			if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk.Value != null)
			{
				item3 = true;
			}
		}
		SmallWatershedChunk smallWatershedChunk = WatershedGeneration.EnsureSmallChunkToCeiling(chunkCoordinate.X, chunkCoordinate.Z);
		if (smallWatershedChunk != null)
		{
			streamColumnWork = new StreamColumnWork();
			if (smallWatershedChunk.StreamsInfluencingThisChunk.Value != null)
			{
				item3 = true;
				item2 = streamColumnWork.BankBlocks;
			}
		}
		LargeChunkMapCoordinate largeChunkMapCoordinate = chunkCoordinate.ToLargeChunkCoordinate();
		LargeWatershedChunk largeWatershedChunk = WatershedGeneration.EnsureLargeChunkToCeiling(largeChunkMapCoordinate.X, largeChunkMapCoordinate.Z);
		if (largeWatershedChunk?.LargeStreamsInfluencingThisChunk.Value != null)
		{
			item3 = true;
		}
		return (blockColumnsNeedingWater: item, columnWork: streamColumnWork, streamBankBlockTracker: item2, isChunkInfluencedByAStream: item3, watershedChunk: smallWatershedChunk, largeWatershedChunk: largeWatershedChunk, massiveWatershedChunk: massiveWatershedChunk);
	}

	private static (Dictionary<(int X, int Z), SmallStreamMap> smallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> largeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> massiveStreamMaps) PreResolveStreamMaps(SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk)
	{
		Dictionary<(int, int), SmallStreamMap> item = ResolveInfluencingStreamMaps(watershedChunk?.StreamsInfluencingThisChunk.Value, ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedStreamMapAsync(drainKey).Result);
		Dictionary<(int, int), LargeStreamMap> item2 = ResolveInfluencingStreamMaps(largeWatershedChunk?.LargeStreamsInfluencingThisChunk.Value, ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync(drainKey).Result);
		Dictionary<(int, int), MassiveStreamMap> item3 = ResolveInfluencingStreamMaps(massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk.Value, ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync(drainKey).Result);
		return (smallStreamMaps: item, largeStreamMaps: item2, massiveStreamMaps: item3);
	}

	private static Dictionary<(int X, int Z), TStreamMap> ResolveInfluencingStreamMaps<TCoordinate, TStreamMap>(IEnumerable<TCoordinate> influencingStreamDrainCoordinates, System.Func<(int X, int Z), TStreamMap> getCachedStreamMap) where TCoordinate : IChunkCoordinate where TStreamMap : class
	{
		if (influencingStreamDrainCoordinates == null)
		{
			return null;
		}
		Dictionary<(int, int), TStreamMap> dictionary = new Dictionary<(int, int), TStreamMap>();
		foreach (TCoordinate influencingStreamDrainCoordinate in influencingStreamDrainCoordinates)
		{
			TStreamMap val = getCachedStreamMap((influencingStreamDrainCoordinate.X, influencingStreamDrainCoordinate.Z));
			if (val != null)
			{
				dictionary[(influencingStreamDrainCoordinate.X, influencingStreamDrainCoordinate.Z)] = val;
			}
		}
		return dictionary;
	}

	private void GenerateTerrainColumns(TerrainGenerationLib.TerrainGenerationContext context, int mapsizeY, int taperThreshold, double geoUpheavalAmplitude, ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, bool isChunkInfluencedByAStream, SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk, Dictionary<(int X, int Z), SmallStreamMap> resolvedSmallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> resolvedLargeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> resolvedMassiveStreamMaps, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache, RiverColumnInfluence[] riverInfluence, bool erosionEnabled, float erosionValleyAltitude, float erosionPeakAltitude, GenTerraSampler terrainSampler, int worldSeed, ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> erosionSlopeCache, TpCoastCorners tpCoastCorners)
	{
		TerrainGenerationLib.VectorXZ[] baseDistortionTile = ComputeChunkBaseDistortionTile(context);
		Parallel.For(0, 1024, new ParallelOptions
		{
			MaxDegreeOfParallelism = maxThreads
		}, (int chunkIndex2d) =>
		{
			MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(chunkIndex2d % 32, chunkIndex2d / 32);
			(int worldX, int worldZ) tuple = TerrainGenerationLib.CalculateWorldCoordinates(context.CurrentChunkCoordinate, new MapCoordinate(blockColumnInChunkCoordinate.X, blockColumnInChunkCoordinate.Z));
			int item = tuple.worldX;
			int item2 = tuple.worldZ;
			WorldMapCoordinate worldCoordinate = new WorldMapCoordinate(item, item2);
			var (streamInfluence, heightDisplacementFromStream, num, num2, num3, num4, canyonNoiseReduction) = TerrainGenerationLib.CalculateStreamInfluenceForCoordinate(worldCoordinate, isChunkInfluencedByAStream, watershedChunk, WatershedGeneration, largeWatershedChunk, StreamRoughnessOctaves, NumberOfOctaves, resolvedSmallStreamMaps, resolvedLargeStreamMaps, massiveWatershedChunk, resolvedMassiveStreamMaps);
			HandleWaterPlacementForColumn(worldCoordinate, blockColumnInChunkCoordinate, isChunkInfluencedByAStream, watershedChunk, largeWatershedChunk, massiveWatershedChunk, resolvedSmallStreamMaps, resolvedLargeStreamMaps, resolvedMassiveStreamMaps, blockColumnsNeedingWater, blockColumnHeightCache, singleStreamBankHeightCache);
			float num5 = context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * context.ChunkPixelSize * context.ChunkBlockDelta;
			float num6 = context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * context.ChunkPixelSize * context.ChunkBlockDelta;
			float num7 = (erosionEnabled ? TerrainGenerationLib.SumErodableLandformWeightsAt(context.LandLerpMap, num5, num6) : 0f);
			float num8 = 0f;
			if (num7 > 0f && terrainSampler != null)
			{
				num8 = CalculateWeightedErosionDisplacement(item, item2, num7, terrainSampler, worldSeed, erosionValleyAltitude, erosionPeakAltitude, erosionSlopeCache);
			}
			float num9 = riverInfluence?[chunkIndex2d].RiverLerp ?? 1f;
			num8 *= num9;
			GenerateWorldGenTerrainForColumn(chunkIndex2d, blockColumnInChunkCoordinate, worldCoordinate, context, num5, num6, streamInfluence, heightDisplacementFromStream, num8, canyonNoiseReduction, mapsizeY, taperThreshold, geoUpheavalAmplitude, num9, tpCoastCorners, baseDistortionTile[chunkIndex2d]);
		});
	}

	private TerrainGenerationLib.VectorXZ[] ComputeChunkBaseDistortionTile(TerrainGenerationLib.TerrainGenerationContext context)
	{
		WorldMapCoordinate[] array = tileCoordinatesScratch ?? (tileCoordinatesScratch = new WorldMapCoordinate[1024]);
		TerrainGenerationLib.VectorXZ[] array2 = tileDistortionsScratch ?? (tileDistortionsScratch = new TerrainGenerationLib.VectorXZ[1024]);
		for (int i = 0; i < array.Length; i++)
		{
			var (x, z) = TerrainGenerationLib.CalculateWorldCoordinates(context.CurrentChunkCoordinate, new MapCoordinate(i % 32, i / 32));
			array[i] = new WorldMapCoordinate(x, z);
		}
		TerrainGenerationLib.ComputeBaseDistortionBatch(array, Distort2dx, Distort2dz, array2);
		return array2;
	}

	private void HandleWaterPlacementForColumn(WorldMapCoordinate worldCoordinate, MapCoordinate blockColumnInChunkCoordinate, bool isChunkInfluencedByAStream, SmallWatershedChunk watershedChunk, LargeWatershedChunk largeWatershedChunk, MassiveWatershedChunk massiveWatershedChunk, Dictionary<(int X, int Z), SmallStreamMap> resolvedSmallStreamMaps, Dictionary<(int X, int Z), LargeStreamMap> resolvedLargeStreamMaps, Dictionary<(int X, int Z), MassiveStreamMap> resolvedMassiveStreamMaps, ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache)
	{
		if (!isChunkInfluencedByAStream)
		{
			return;
		}
		HandleMassiveWaterPlacementForColumn(worldCoordinate, blockColumnInChunkCoordinate, massiveWatershedChunk, resolvedMassiveStreamMaps, blockColumnsNeedingWater, blockColumnHeightCache, singleStreamBankHeightCache);
		if (watershedChunk?.StreamsInfluencingThisChunk.Value == null)
		{
			return;
		}
		foreach (SmallChunkMapCoordinate item in watershedChunk.StreamsInfluencingThisChunk.Value)
		{
			StreamSystem<SmallChunkMapCoordinate> drainChunksStream = WatershedGeneration.chunkStorage.GetDrainChunksStream(item);
			if (!StreamWasOverriddenDuringValidation(drainChunksStream))
			{
				SmallStreamMap smallStreamMap = ResolveStreamMapForColumn(resolvedSmallStreamMaps, (X: item.X, Z: item.Z), ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedStreamMapAsync(drainKey).Result);
				if (smallStreamMap != null)
				{
					QueueWaterPlacementIfColumnIsOnStreamBank(smallStreamMap, worldCoordinate, blockColumnInChunkCoordinate, blockColumnsNeedingWater, blockColumnHeightCache, singleStreamBankHeightCache);
				}
			}
		}
		if (largeWatershedChunk?.LargeStreamsInfluencingThisChunk.Value == null)
		{
			return;
		}
		foreach (LargeChunkMapCoordinate item2 in largeWatershedChunk.LargeStreamsInfluencingThisChunk.Value)
		{
			StreamSystem<LargeChunkMapCoordinate> largeStreamSystem = WatershedGeneration.chunkStorage.GetLargeStreamSystem(item2);
			if (!StreamWasOverriddenDuringValidation(largeStreamSystem))
			{
				LargeStreamMap largeStreamMap = ResolveStreamMapForColumn(resolvedLargeStreamMaps, (X: item2.X, Z: item2.Z), ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedLargeStreamMapAsync(drainKey).Result);
				if (largeStreamMap != null)
				{
					QueueWaterPlacementIfColumnIsOnStreamBank(largeStreamMap, worldCoordinate, blockColumnInChunkCoordinate, blockColumnsNeedingWater, blockColumnHeightCache, singleStreamBankHeightCache);
				}
			}
		}
	}

	private void HandleMassiveWaterPlacementForColumn(WorldMapCoordinate worldCoordinate, MapCoordinate blockColumnInChunkCoordinate, MassiveWatershedChunk massiveWatershedChunk, Dictionary<(int X, int Z), MassiveStreamMap> resolvedMassiveStreamMaps, ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache)
	{
		if (massiveWatershedChunk?.MassiveStreamsInfluencingThisChunk.Value == null)
		{
			return;
		}
		foreach (MassiveChunkMapCoordinate item in massiveWatershedChunk.MassiveStreamsInfluencingThisChunk.Value)
		{
			StreamSystem<MassiveChunkMapCoordinate> massiveStreamSystem = WatershedGeneration.chunkStorage.GetMassiveStreamSystem(item);
			if (!StreamWasOverriddenDuringValidation(massiveStreamSystem))
			{
				MassiveStreamMap massiveStreamMap = ResolveStreamMapForColumn(resolvedMassiveStreamMaps, (X: item.X, Z: item.Z), ((int X, int Z) drainKey) => WatershedGeneration.chunkStorage.GetCachedMassiveStreamMapAsync(drainKey).Result);
				if (massiveStreamMap != null)
				{
					QueueWaterPlacementIfColumnIsOnStreamBank(massiveStreamMap, worldCoordinate, blockColumnInChunkCoordinate, blockColumnsNeedingWater, blockColumnHeightCache, singleStreamBankHeightCache);
				}
			}
		}
	}

	private static bool StreamWasOverriddenDuringValidation<TCoordinate>(StreamSystem<TCoordinate> streamSystem) where TCoordinate : struct, IChunkCoordinate
	{
		if (streamSystem != null)
		{
			return streamSystem.Validation.Status != StreamSystem<TCoordinate>.ValidToGenerate.OverrideType.Valid;
		}
		return false;
	}

	private static TStreamMap ResolveStreamMapForColumn<TStreamMap>(Dictionary<(int X, int Z), TStreamMap> preResolvedStreamMaps, (int X, int Z) drainKey, System.Func<(int X, int Z), TStreamMap> getCachedStreamMap) where TStreamMap : class
	{
		if (preResolvedStreamMaps != null)
		{
			preResolvedStreamMaps.TryGetValue(drainKey, out var value);
			return value;
		}
		return getCachedStreamMap(drainKey);
	}

	private void QueueWaterPlacementIfColumnIsOnStreamBank<TCoordinate>(StreamMap<TCoordinate> streamMap, WorldMapCoordinate worldCoordinate, MapCoordinate blockColumnInChunkCoordinate, ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache) where TCoordinate : IChunkCoordinate
	{
		PixelMapCoordinate? pixelMapCoordinate = streamMap.coordinateTransformer.WorldToPixelCoordinate(worldCoordinate);
		if (pixelMapCoordinate.HasValue)
		{
			StreamMapSampleWithStream<TCoordinate> streamMapSampleWithStream = streamMap.SampleAtPoint(pixelMapCoordinate.Value);
			if (!(streamMapSampleWithStream.bankAlpha <= 0f))
			{
				blockColumnsNeedingWater.Enqueue(new BlockColumnWaterInfo
				{
					BlockColumnInChunkCoordinate = blockColumnInChunkCoordinate,
					WorldCoordinate = worldCoordinate,
					StreamSample = streamMapSampleWithStream,
					BlockColumnCenterHeight = GetCachedBlockColumnHeight(worldCoordinate, blockColumnHeightCache),
					UpstreamBankCeiling = GetUpstreamBankCeiling(streamMap, streamMapSampleWithStream, blockColumnHeightCache, singleStreamBankHeightCache),
					NearestLeftBankHeight = GetBankPointHeight(streamMapSampleWithStream.nearestLeftBankPoint, streamMap, blockColumnHeightCache, singleStreamBankHeightCache),
					NearestRightBankHeight = GetBankPointHeight(streamMapSampleWithStream.nearestRightBankPoint, streamMap, blockColumnHeightCache, singleStreamBankHeightCache),
					NearestLeftBankHeightAllStreams = ((streamMapSampleWithStream.streamMouthFade > 0f && streamMapSampleWithStream.nearestLeftBankPoint.HasValue) ? new int?(GetCachedBlockColumnHeight(streamMapSampleWithStream.nearestLeftBankPoint.Value, blockColumnHeightCache)) : ((int?)null)),
					NearestRightBankHeightAllStreams = ((streamMapSampleWithStream.streamMouthFade > 0f && streamMapSampleWithStream.nearestRightBankPoint.HasValue) ? new int?(GetCachedBlockColumnHeight(streamMapSampleWithStream.nearestRightBankPoint.Value, blockColumnHeightCache)) : ((int?)null))
				});
			}
		}
	}

	private int? GetBankPointHeight<TCoordinate>(WorldMapCoordinate? bankPoint, StreamMap<TCoordinate> streamMap, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache) where TCoordinate : IChunkCoordinate
	{
		if (!bankPoint.HasValue)
		{
			return null;
		}
		return GetCachedBankHeightForStream(bankPoint.Value, streamMap, blockColumnHeightCache, singleStreamBankHeightCache);
	}

	private int GetCachedBankHeightForStream<TCoordinate>(WorldMapCoordinate coordinate, StreamMap<TCoordinate> streamMap, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache) where TCoordinate : IChunkCoordinate
	{
		MainStreamMap<TCoordinate> mainStreamOfStreamSystem = streamMap.MainStreamOfStreamSystem;
		TCoordinate mainStreamDrainChunkCoordinate = mainStreamOfStreamSystem.MainStreamDrainChunkCoordinate;
		SingleStreamHeightKey key = new SingleStreamHeightKey(mainStreamDrainChunkCoordinate.Scale, mainStreamDrainChunkCoordinate.X, mainStreamDrainChunkCoordinate.Z, coordinate);
		if (singleStreamBankHeightCache.TryGetValue(key, out var value))
		{
			return value;
		}
		if (singleStreamHeightCache.TryGetValue(key, out var value2))
		{
			singleStreamBankHeightCache[key] = value2;
			return value2;
		}
		int singleStreamBlockColumnHeight = GetSingleStreamBlockColumnHeight(coordinate, streamMap);
		singleStreamHeightCache.Set(key, singleStreamBlockColumnHeight);
		singleStreamBankHeightCache[key] = singleStreamBlockColumnHeight;
		return singleStreamBlockColumnHeight;
	}

	private int? GetUpstreamBankCeiling<TCoordinate>(StreamMap<TCoordinate> streamMap, StreamMapSampleWithStream<TCoordinate> sampleWithStream, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache) where TCoordinate : IChunkCoordinate
	{
		StreamMapBase<TCoordinate> sampledStream = sampleWithStream.SampledStream;
		if (sampledStream?.CurvePoints == null || sampledStream.CurvePoints.Length == 0)
		{
			return null;
		}
		int[] array = sampledStream.UpstreamBankHeightCeiling;
		if (array == null)
		{
			lock (sampledStream.UpstreamBankHeightCeilingLock)
			{
				array = sampledStream.UpstreamBankHeightCeiling;
				if (array == null)
				{
					array = (sampledStream.UpstreamBankHeightCeiling = BuildUpstreamBankHeightCeiling(streamMap, sampledStream, blockColumnHeightCache, singleStreamBankHeightCache));
				}
			}
		}
		int nearestCurvePointIndex = sampleWithStream.nearestCurvePointIndex;
		if (nearestCurvePointIndex < 0 || nearestCurvePointIndex >= array.Length)
		{
			return null;
		}
		int num = array[nearestCurvePointIndex];
		if (num != int.MaxValue)
		{
			return num;
		}
		return null;
	}

	private int[] BuildUpstreamBankHeightCeiling<TCoordinate>(StreamMap<TCoordinate> streamMap, StreamMapBase<TCoordinate> sampledStream, ConcurrentDictionary<WorldMapCoordinate, int> blockColumnHeightCache, ConcurrentDictionary<SingleStreamHeightKey, int> singleStreamBankHeightCache) where TCoordinate : IChunkCoordinate
	{
		int num = sampledStream.CurvePoints.Length;
		int[] array = new int[num];
		float num2 = WatershedsConfigAccess.UPSTREAM_BANK_HEIGHT_SAMPLE_INTERVAL_BLOCKS(sampledStream.StreamType);
		float cURVE_POINT_SPACING = WatershedsConfigAccess.CURVE_POINT_SPACING;
		int num3 = Math.Max(1, (int)MathF.Round(num2 / cURVE_POINT_SPACING));
		int num4 = num - 1;
		int num5 = int.MaxValue;
		for (int num6 = num4; num6 >= 0; num6--)
		{
			if ((num4 - num6) % num3 == 0)
			{
				var (worldMapCoordinate, worldMapCoordinate2) = streamMap.GetBankPointsForCurveIndex(num6, sampledStream);
				if (worldMapCoordinate.HasValue)
				{
					int cachedBankHeightForStream = GetCachedBankHeightForStream(worldMapCoordinate.Value, streamMap, blockColumnHeightCache, singleStreamBankHeightCache);
					if (cachedBankHeightForStream < num5)
					{
						num5 = cachedBankHeightForStream;
					}
				}
				if (worldMapCoordinate2.HasValue)
				{
					int cachedBankHeightForStream2 = GetCachedBankHeightForStream(worldMapCoordinate2.Value, streamMap, blockColumnHeightCache, singleStreamBankHeightCache);
					if (cachedBankHeightForStream2 < num5)
					{
						num5 = cachedBankHeightForStream2;
					}
				}
			}
			array[num6] = num5;
		}
		return array;
	}

	private void GenerateWorldGenTerrainForColumn(int chunkIndex2d, MapCoordinate blockColumnInChunkCoordinate, WorldMapCoordinate worldCoordinate, TerrainGenerationLib.TerrainGenerationContext context, float landformLookupX, float landformLookupZ, float streamInfluence, float heightDisplacementFromStream, float heightDisplacementFromErosion, float canyonNoiseReduction, int mapsizeY, int taperThreshold, double geoUpheavalAmplitude, float riverLerp, TpCoastCorners tpCoastCorners, TerrainGenerationLib.VectorXZ baseDistortion)
	{
		BitArray columnBlockSolidities = columnResults[chunkIndex2d].ColumnBlockSolidities;
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, worldCoordinate, context, this, streamInfluence, heightDisplacementFromStream, heightDisplacementFromErosion, baseDistortion);
		float heightDistortion = tuple.heightDistortion;
		float item = tuple.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item2 = tuple.columnNoise;
		float item3 = tuple.coastalDistortion;
		columnResults[chunkIndex2d].WaterBlockID = SelectSaltOrFreshWaterBlockId(blockColumnInChunkCoordinate, worldCoordinate, item, tpCoastCorners);
		float[] riverTerrainYThresholds = RiversCompatibility.RiverTerrainYThresholds;
		bool flag = riverLerp < 1f && riverTerrainYThresholds != null;
		if (flag)
		{
			heightDistortion = TerrainGenerationLib.ReduceUpheavalInRiverValleys(heightDistortion, riverLerp, item + item3 + heightDisplacementFromStream + heightDisplacementFromErosion);
		}
		int num = TerrainGenerationLib.MaxTerrainPosY(mapsizeY);
		columnBlockSolidities.SetAll(value: false);
		int columnLandformWeights = TerrainGenerationLib.GetColumnLandformWeights(context.LandLerpMap, landformLookupX, landformLookupZ, landforms.LandFormsByIndex.Length, out var landformIndices, out var landformWeights);
		TerrainGenerationLib.ColumnThresholdSampler thresholdSampler = new TerrainGenerationLib.ColumnThresholdSampler(landforms, landformIndices, landformWeights, columnLandformWeights, heightDistortion, mapsizeY, taperThreshold, geoUpheavalAmplitude, flag, riverLerp, riverTerrainYThresholds, item3, streamInfluence);
		if (streamInfluence <= 0f && TerrainGenerationLib.AreColumnThresholdsMonotone(landforms, landformIndices, columnLandformWeights, flag, riverTerrainYThresholds, mapsizeY))
		{
			(int yLo, int yHi) tuple2 = TerrainGenerationLib.FindColumnThresholdBrackets(in thresholdSampler, item2.BoundMin, item2.BoundMax, num);
			int item4 = tuple2.yLo;
			int item5 = tuple2.yHi;
			for (int i = 1; i <= item4; i++)
			{
				columnBlockSolidities[i] = true;
			}
			for (int j = item4 + 1; j < item5; j++)
			{
				double threshold = thresholdSampler.ThresholdAt(j);
				double num2 = TerrainGenerationLib.FindNoiseSignAtHeight(item2, j, threshold, streamInfluence, canyonNoiseReduction);
				if (num2 > 0.0)
				{
					columnBlockSolidities[j] = true;
				}
			}
			return;
		}
		for (int k = 1; k <= num; k++)
		{
			double threshold2 = thresholdSampler.ThresholdAt(k);
			double num3 = TerrainGenerationLib.FindNoiseSignAtHeight(item2, k, threshold2, streamInfluence, canyonNoiseReduction);
			if (!double.IsNegativeInfinity(num3))
			{
				if (num3 > 0.0)
				{
					columnBlockSolidities[k] = true;
				}
				continue;
			}
			break;
		}
	}

	private int SelectSaltOrFreshWaterBlockId(MapCoordinate blockColumnInChunkCoordinate, WorldMapCoordinate worldCoordinate, float oceanDistortion, TpCoastCorners tpCoastCorners)
	{
		if (tpCoastCorners.Available)
		{
			float num = 1f / 32f;
			float num2 = GameMath.BiLerp(tpCoastCorners.UpLeft, tpCoastCorners.UpRight, tpCoastCorners.BotLeft, tpCoastCorners.BotRight, (float)blockColumnInChunkCoordinate.X * num, (float)blockColumnInChunkCoordinate.Z * num);
			if (!(Math.Round(num2) >= 1.0))
			{
				return gcfg.waterBlockId;
			}
			return gcfg.saltWaterBlockId;
		}
		float oceanicityComparisonThreshold = TerraPretyThreadSafeState.GetOceanicityComparisonThreshold(worldCoordinate.X, worldCoordinate.Z, oceanDistortion);
		if (!(oceanDistortion > oceanicityComparisonThreshold))
		{
			return gcfg.waterBlockId;
		}
		return gcfg.saltWaterBlockId;
	}

	private Dictionary<int, List<(BlockPos, int, StreamMapSample)>> ProcessStreamWaterPlacement(TerrainGenerationLib.TerrainGenerationContext context, ConcurrentQueue<BlockColumnWaterInfo> blockColumnsNeedingWater, StreamBankBlockTracker streamBankBlockTracker, RiverColumnInfluence[] riverInfluence = null)
	{
		Dictionary<int, List<(BlockPos, int, StreamMapSample)>> dictionary = new Dictionary<int, List<(BlockPos, int, StreamMapSample)>>();
		List<BlockColumnWaterInfo> list = new List<BlockColumnWaterInfo>();
		BlockColumnWaterInfo result;
		while (blockColumnsNeedingWater.TryDequeue(out result))
		{
			list.Add(result);
		}
		Dictionary<int, int> dictionary2 = BuildDominantWaterSurfaceByColumn(list);
		foreach (BlockColumnWaterInfo item2 in list)
		{
			BlockColumnWaterInfo waterInfo = item2;
			StreamType streamType = waterInfo.StreamSample.streamType;
			if (waterInfo.StreamSample.bedAlpha < WatershedsConfigAccess.STREAMBED_BLOCK_PLACEMENT_THRESHOLD(streamType))
			{
				continue;
			}
			bool flag = waterInfo.StreamSample.bedAlpha >= WatershedsConfigAccess.STREAMBED_WATER_PLACEMENT_THRESHOLD(streamType);
			int num = waterInfo.BlockColumnCenterHeight - WatershedsConfigAccess.WATER_BELOW_STREAM_BED(streamType);
			int x = waterInfo.BlockColumnInChunkCoordinate.X;
			int z = waterInfo.BlockColumnInChunkCoordinate.Z;
			int num2 = Mapping.ChunkIndex2d(x, z);
			int num3 = dictionary2[num2];
			bool hasTopmostWaterBlockBeenSet = false;
			int searchStart = Math.Clamp(EstimateSurfaceSearchStart(in waterInfo, num3), 0, MapSizeY - 1);
			bool columnHasRiverCarving = false;
			RiverColumnInfluence columnRiverInfluence = default;
			if (riverInfluence != null)
			{
				columnRiverInfluence = riverInfluence[num2];
				columnHasRiverCarving = columnRiverInfluence.RiverDistance <= 0.0;
			}
			ColumnResult columnResult = columnResults[num2];
			int num4 = FindColumnSurfaceHeight(columnResult, searchStart, columnHasRiverCarving, columnRiverInfluence);
			float num5 = WatershedsConfigAccess.PERCENT_OF_STREAM_BED_AS_CORE_AREA(streamType);
			bool flag2 = waterInfo.StreamSample.bedAlpha > num5;
			bool flag3 = num4 >= 0 && num3 <= num4;
			int num6 = WatershedsConfigAccess.CORE_AREA_WATER_ABOVE_WATER_SURFACE();
			int val = ((!flag2) ? num3 : (num3 + num6));
			int val2 = num3;
			if (flag2 & flag3)
			{
				val2 = num4 + 1;
			}
			val2 = Math.Min(val2, val);
			if (val2 < WatershedsMod.SeaLevel)
			{
				val2 = WatershedsMod.SeaLevel - 1;
			}
			if (num4 >= 0)
			{
				int num7 = WatershedsConfigAccess.STREAM_SOIL_BLOCKS_ABOVE_WATER_SURFACE();
				int placeBankBlocksUpTo = Math.Min(num4, val2 + num7);
				if (num4 - num3 <= num7)
				{
					streamBankBlockTracker?.AddStreamBankBlocksFromColumn(waterInfo, num4, placeBankBlocksUpTo);
				}
			}
			if (!flag)
			{
				continue;
			}
			for (int num8 = val2; num8 >= num; num8--)
			{
				int key = num8 / 32;
				int num9 = num8 % 32;
				if ((num9 >= 0 && num9 < 32) || 1 == 0)
				{
					int waterBlockID = columnResult.WaterBlockID;
					int item = DetermineWaterBlockType(waterBlockID, num8, context.CurrentChunkCoordinate, x, z, context.ClimateMapCorners, ref hasTopmostWaterBlockBeenSet);
					if (dictionary.TryGetValue(key, out var value))
					{
						value.Add((new BlockPos(x, num9, z), item, waterInfo.StreamSample));
					}
					else
					{
						int num10 = 1;
						List<(BlockPos, int, StreamMapSample)> list2 = new List<(BlockPos, int, StreamMapSample)>(num10);
						CollectionsMarshal.SetCount(list2, num10);
						CollectionsMarshal.AsSpan(list2)[0] = (new BlockPos(x, num9, z), item, waterInfo.StreamSample);
						value = list2;
						dictionary.TryAdd(key, value);
					}
				}
			}
		}
		return dictionary;
	}

	private static int EstimateSurfaceSearchStart(in BlockColumnWaterInfo waterInfo, int fallbackEstimate)
	{
		int num = 0;
		int num2 = 0;
		if (waterInfo.NearestLeftBankHeight.HasValue)
		{
			num += waterInfo.NearestLeftBankHeight.Value;
			num2++;
		}
		if (waterInfo.NearestRightBankHeight.HasValue)
		{
			num += waterInfo.NearestRightBankHeight.Value;
			num2++;
		}
		if (num2 <= 0)
		{
			return fallbackEstimate;
		}
		return num / num2;
	}

	private int FindColumnSurfaceHeight(ColumnResult columnResult, int searchStart, bool columnHasRiverCarving, RiverColumnInfluence columnRiverInfluence)
	{
		int num = MapSizeY / 4;
		int seaLevel = WatershedsMod.SeaLevel;
		if (IsEffectivelySolid(searchStart))
		{
			for (int i = searchStart + 1; i <= Math.Min(searchStart + num, MapSizeY - 1); i++)
			{
				if (!IsEffectivelySolid(i))
				{
					return i - 1;
				}
			}
			return searchStart;
		}
		for (int num2 = searchStart - 1; num2 >= Math.Max(searchStart - num, 0); num2--)
		{
			if (IsEffectivelySolid(num2))
			{
				return num2;
			}
		}
		return -1;
		bool IsEffectivelySolid(int y)
		{
			if (!columnResult.ColumnBlockSolidities[y])
			{
				return false;
			}
			if (columnHasRiverCarving && RiversCompatibility.ShouldBeCarved(in columnRiverInfluence, y, seaLevel, MapSizeY))
			{
				return false;
			}
			return true;
		}
	}

	private Dictionary<int, int> BuildDominantWaterSurfaceByColumn(List<BlockColumnWaterInfo> waterColumns)
	{
		Dictionary<int, BlockColumnWaterInfo> dictionary = new Dictionary<int, BlockColumnWaterInfo>();
		foreach (BlockColumnWaterInfo waterColumn in waterColumns)
		{
			int key = Mapping.ChunkIndex2d(waterColumn.BlockColumnInChunkCoordinate.X, waterColumn.BlockColumnInChunkCoordinate.Z);
			if (!dictionary.TryGetValue(key, out var value) || !(value.StreamSample.totalHeightDisplacement >= waterColumn.StreamSample.totalHeightDisplacement))
			{
				dictionary[key] = waterColumn;
			}
		}
		Dictionary<int, int> dictionary2 = new Dictionary<int, int>(dictionary.Count);
		foreach (var (key2, waterInfo) in dictionary)
		{
			int waterTopMax = waterInfo.BlockColumnCenterHeight + WatershedsConfigAccess.WATER_ABOVE_STREAM_BED_MAXIMUM(waterInfo.StreamSample.streamType);
			dictionary2[key2] = CalculateWaterHeight(waterInfo, waterTopMax);
		}
		return dictionary2;
	}

	private int CalculateWaterHeight(BlockColumnWaterInfo waterInfo, int waterTopMax)
	{
		int num = waterTopMax;
		if (waterInfo.StreamSample.streamMouthFade > 0.3f)
		{
			int num2 = (int)GameMath.Lerp(WatershedsMod.SeaLevel, waterTopMax, waterInfo.StreamSample.bedAlpha);
			num = num2;
		}
		int num3 = CalculateBankHeightConstraint(waterInfo);
		if (num3 != int.MaxValue)
		{
			int num4 = SinkBankHeightTowardReceivingParentAtTribuatryMouth(in waterInfo, num3);
			num = Math.Min(num, num4 - WatershedsConfigAccess.BANK_TO_WATER_SURFACE_GAP(waterInfo.StreamSample.streamType));
		}
		int num5 = (int)Math.Round(waterInfo.StreamSample.backfillWaterBoost);
		if (num5 > 0)
		{
			num += num5;
		}
		return Math.Max(num, TerraGenConfig.seaLevel - 1);
	}

	private static int CalculateBankHeightConstraint(BlockColumnWaterInfo waterInfo)
	{
		int num = int.MaxValue;
		if (waterInfo.NearestLeftBankHeight.HasValue)
		{
			num = Math.Min(num, waterInfo.NearestLeftBankHeight.Value);
		}
		if (waterInfo.NearestRightBankHeight.HasValue)
		{
			num = Math.Min(num, waterInfo.NearestRightBankHeight.Value);
		}
		if (!waterInfo.UpstreamBankCeiling.HasValue)
		{
			return num;
		}
		if (num == int.MaxValue)
		{
			return waterInfo.UpstreamBankCeiling.Value;
		}
		return Math.Min(num, waterInfo.UpstreamBankCeiling.Value);
	}

	private static int SinkBankHeightTowardReceivingParentAtTribuatryMouth(in BlockColumnWaterInfo waterInfo, int singleStreamBankHeight)
	{
		float streamMouthFade = waterInfo.StreamSample.streamMouthFade;
		if (streamMouthFade <= 0f)
		{
			return singleStreamBankHeight;
		}
		int num = int.MaxValue;
		if (waterInfo.NearestLeftBankHeightAllStreams.HasValue)
		{
			num = Math.Min(num, waterInfo.NearestLeftBankHeightAllStreams.Value);
		}
		if (waterInfo.NearestRightBankHeightAllStreams.HasValue)
		{
			num = Math.Min(num, waterInfo.NearestRightBankHeightAllStreams.Value);
		}
		if (num == int.MaxValue || num >= singleStreamBankHeight)
		{
			return singleStreamBankHeight;
		}
		return (int)GameMath.Lerp(singleStreamBankHeight, num, Math.Clamp(streamMouthFade, 0f, 1f));
	}

	private int DetermineWaterBlockType(int waterID, int waterY, SmallChunkMapCoordinate chunkCoordinate, int blockInChunkX, int blockInChunkZ, Mapping.RegionMapCorners climateMapCorners, ref bool hasTopmostWaterBlockBeenSet)
	{
		if (hasTopmostWaterBlockBeenSet)
		{
			return waterID;
		}
		MapCoordinate blockInChunkCoordinate = new MapCoordinate(blockInChunkX, blockInChunkZ);
		int result = TerrainGenerationLib.DetermineWaterBlockType(waterID, waterY, chunkCoordinate, blockInChunkCoordinate, climateMapCorners, Distort2dx, 32, gcfg.saltWaterBlockId, gcfg.lakeIceBlockId);
		hasTopmostWaterBlockBeenSet = true;
		return result;
	}

	private void SetBlocksToChunks(IServerChunk[] chunks, TerrainGenerationLib.TerrainGenerationContext context, Dictionary<int, List<(BlockPos, int, StreamMapSample)>> streamWaterInAChunkYPositionWithBlockId, ushort[] terrainHeightMap, ushort[] rainHeightMap, int mapsizeY, StreamColumnWork columnWork, RiverColumnInfluence[] riverInfluence)
	{
		SmallChunkMapCoordinate currentChunkCoordinate = context.CurrentChunkCoordinate;
		Mapping.RegionMapCorners climateMapCorners = context.ClimateMapCorners;
		int defaultRockId = gcfg.defaultRockId;
		int num = 0;
		int num2 = 1;
		IChunkBlocks data = chunks[0].Data;
		data.SetBlockBulk(0, 32, 32, gcfg.mantleBlockId);
		Dictionary<int, HashSet<int>> dictionary = new Dictionary<int, HashSet<int>>();
		Array.Clear(rainHeightMap, 0, rainHeightMap.Length);
		int num3 = Math.Min(mapsizeY - 1, chunks.Length * 32);
		for (int i = 1; i < num3; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				for (int k = 0; k < 32; k++)
				{
					int num4 = Mapping.ChunkIndex2d(k, j);
					int num5 = Mapping.ChunkIndex3d(k, num2, j);
					ColumnResult columnResult = columnResults[num4];
					bool flag = columnResult.ColumnBlockSolidities[i];
					int waterBlockID = columnResult.WaterBlockID;
					if (flag)
					{
						terrainHeightMap[num4] = (ushort)i;
						RaiseRainHeight(rainHeightMap, num4, i);
						data[num5] = defaultRockId;
					}
					else
					{
						if (i >= WatershedsMod.SeaLevel)
						{
							continue;
						}
						RaiseRainHeight(rainHeightMap, num4, i);
						if (!dictionary.TryGetValue(num, out var value) || !value.Contains(num5))
						{
							int value2;
							if (i == WatershedsMod.SeaLevel - 1)
							{
								MapCoordinate blockInChunkCoordinate = new MapCoordinate(k, j);
								value2 = TerrainGenerationLib.DetermineWaterBlockType(waterBlockID, i, currentChunkCoordinate, blockInChunkCoordinate, climateMapCorners, Distort2dx, 32, gcfg.saltWaterBlockId, gcfg.lakeIceBlockId);
							}
							else
							{
								value2 = waterBlockID;
							}
							data.SetFluid(num5, value2);
						}
					}
				}
			}
			num2++;
			if (num2 == 32)
			{
				num2 = 0;
				num++;
				if (num >= chunks.Length)
				{
					break;
				}
				data = chunks[num].Data;
				if (streamWaterInAChunkYPositionWithBlockId.TryGetValue(num, out var value3))
				{
					ApplyStreamWaterToChunkYSlice(chunks, num, currentChunkCoordinate, columnWork, value3, dictionary);
				}
			}
		}
		PlaceRapidsAtSteepStreamEdges(chunks, currentChunkCoordinate, streamWaterInAChunkYPositionWithBlockId);
		if (riverInfluence != null)
		{
			CarveRiverChannelsAndStoreRiverDistance(chunks, riverInfluence, terrainHeightMap, rainHeightMap, mapsizeY);
		}
		ushort num6 = 0;
		for (int l = 0; l < rainHeightMap.Length; l++)
		{
			num6 = Math.Max(num6, rainHeightMap[l]);
		}
		chunks[0].MapChunk.YMax = num6;
	}

	private static void RaiseRainHeight(ushort[] rainHeightMap, int mapIndex, int posY)
	{
		if (rainHeightMap[mapIndex] < (ushort)posY)
		{
			rainHeightMap[mapIndex] = (ushort)posY;
		}
	}

	private void ApplyStreamWaterToChunkYSlice(IServerChunk[] chunks, int chunkY, SmallChunkMapCoordinate chunkCoordinate, StreamColumnWork columnWork, List<(BlockPos, int, StreamMapSample)> streamWaterInSlice, Dictionary<int, HashSet<int>> streamPlacedOnTheseBlockIndicesByChunkY)
	{
		IChunkBlocks data = chunks[chunkY].Data;
		if (!streamPlacedOnTheseBlockIndicesByChunkY.TryGetValue(chunkY, out var value))
		{
			value = new HashSet<int>();
			streamPlacedOnTheseBlockIndicesByChunkY.Add(chunkY, value);
		}
		foreach (var item4 in streamWaterInSlice)
		{
			BlockPos item = item4.Item1;
			int item2 = item4.Item2;
			StreamMapSample item3 = item4.Item3;
			int num = Mapping.ChunkIndex3d(item.X, item.Y, item.Z);
			data.SetFluid(num, item2);
			value.Add(num);
			int mapIndex = item.Z * 32 + item.X;
			int num2 = chunkY * 32 + item.Y;
			RaiseRainHeight(chunks[0].MapChunk.RainHeightMap, mapIndex, num2);
			var (num3, num4) = TerrainGenerationLib.CalculateWorldCoordinates(chunkCoordinate, new MapCoordinate(item.X, item.Z));
			blockAccessor.ScheduleBlockUpdate(new BlockPos(num3, num2, num4));
			columnWork?.WaterPositions.Add(new StreamWaterBlockInfo(new BlockPos(item.X, item.Y, item.Z), chunkY, CalculateStreamPushVector(item3), item3.WidthFactor));
			CrossChunkWaterSpreadingSystem crossChunkWaterSpreadingSystem = WatershedGeneration?.CrossChunkWaterSpreading;
			if (crossChunkWaterSpreadingSystem != null)
			{
				QueueWaterSpreadIntoNeighbourChunks(crossChunkWaterSpreadingSystem, chunkCoordinate, item, num3, num2, num4, chunkY, item3);
			}
		}
	}

	private static void QueueWaterSpreadIntoNeighbourChunks(CrossChunkWaterSpreadingSystem spreading, SmallChunkMapCoordinate chunkCoordinate, BlockPos waterPositionInChunk, int worldX, int worldY, int worldZ, int chunkY, StreamMapSample streamSample)
	{
		bool isRapids = WatershedsConfigAccess.USE_RAPIDS_AT_STREAM_EDGES(streamSample.streamType) && streamSample.maxSteepnessNearby >= WatershedsConfigAccess.RAPIDS_STEEPNESS_THRESHOLD(streamSample.streamType);
		bool flag = waterPositionInChunk.X == 0;
		bool flag2 = waterPositionInChunk.X == 31;
		bool flag3 = waterPositionInChunk.Z == 0;
		bool flag4 = waterPositionInChunk.Z == 31;
		if (flag)
		{
			spreading.AddPendingSpread(chunkCoordinate.X - 1, chunkCoordinate.Z, new WaterSpreadPosition(new BlockPos(worldX - 1, worldY, worldZ), 6, chunkY)
			{
				IsRapids = isRapids
			});
		}
		if (flag2)
		{
			spreading.AddPendingSpread(chunkCoordinate.X + 1, chunkCoordinate.Z, new WaterSpreadPosition(new BlockPos(worldX + 1, worldY, worldZ), 6, chunkY)
			{
				IsRapids = isRapids
			});
		}
		if (flag3)
		{
			spreading.AddPendingSpread(chunkCoordinate.X, chunkCoordinate.Z - 1, new WaterSpreadPosition(new BlockPos(worldX, worldY, worldZ - 1), 6, chunkY)
			{
				IsRapids = isRapids
			});
		}
		if (flag4)
		{
			spreading.AddPendingSpread(chunkCoordinate.X, chunkCoordinate.Z + 1, new WaterSpreadPosition(new BlockPos(worldX, worldY, worldZ + 1), 6, chunkY)
			{
				IsRapids = isRapids
			});
		}
	}

	private void PlaceRapidsAtSteepStreamEdges(IServerChunk[] chunks, SmallChunkMapCoordinate chunkCoordinate, Dictionary<int, List<(BlockPos, int, StreamMapSample)>> streamWaterInAChunkYPositionWithBlockId)
	{
		int waterRapidsBlockId = gcfg.waterRapidsBlockId;
		if (waterRapidsBlockId == 0)
		{
			return;
		}
		CrossChunkWaterSpreadingSystem crossChunkWaterSpreadingSystem = WatershedGeneration?.CrossChunkWaterSpreading;
		int[][] array = new int[4][]
		{
			new int[2] { 0, -1 },
			new int[2] { 1, 0 },
			new int[2] { 0, 1 },
			new int[2] { -1, 0 }
		};
		foreach (KeyValuePair<int, List<(BlockPos, int, StreamMapSample)>> item5 in streamWaterInAChunkYPositionWithBlockId)
		{
			int key = item5.Key;
			IChunkBlocks data = chunks[key].Data;
			foreach (var (blockPos, _, streamMapSample) in item5.Value)
			{
				if (!WatershedsConfigAccess.USE_RAPIDS_AT_STREAM_EDGES(streamMapSample.streamType) || !(streamMapSample.maxSteepnessNearby >= WatershedsConfigAccess.RAPIDS_STEEPNESS_THRESHOLD(streamMapSample.streamType)))
				{
					continue;
				}
				for (int i = 0; i < 4; i++)
				{
					int num = blockPos.X + array[i][0];
					int num2 = blockPos.Z + array[i][1];
					if (num >= 0 && num < 32 && num2 >= 0 && num2 < 32)
					{
						int index3d = Mapping.ChunkIndex3d(num, blockPos.Y, num2);
						if (data[index3d] == 0 && data.GetFluid(index3d) == 0)
						{
							data.SetFluid(index3d, waterRapidsBlockId);
							(int worldX, int worldZ) tuple2 = TerrainGenerationLib.CalculateWorldCoordinates(chunkCoordinate, new MapCoordinate(num, num2));
							int item = tuple2.worldX;
							int item2 = tuple2.worldZ;
							int y = key * 32 + blockPos.Y;
							blockAccessor.ScheduleBlockUpdate(new BlockPos(item, y, item2));
						}
					}
					else if (crossChunkWaterSpreadingSystem != null)
					{
						(int worldX, int worldZ) tuple3 = TerrainGenerationLib.CalculateWorldCoordinates(chunkCoordinate, new MapCoordinate(blockPos.X, blockPos.Z));
						int item3 = tuple3.worldX;
						int item4 = tuple3.worldZ;
						int y2 = key * 32 + blockPos.Y;
						int num3 = item3 + array[i][0];
						int num4 = item4 + array[i][1];
						int targetChunkX = num3 >> 5;
						int targetChunkZ = num4 >> 5;
						crossChunkWaterSpreadingSystem.AddPendingSpread(targetChunkX, targetChunkZ, new WaterSpreadPosition(new BlockPos(num3, y2, num4), 7, key)
						{
							IsRapids = true
						});
					}
				}
			}
		}
	}

	private void CarveRiverChannelsAndStoreRiverDistance(IServerChunk[] chunks, RiverColumnInfluence[] riverInfluence, ushort[] terrainHeightMap, ushort[] rainHeightMap, int mapsizeY)
	{
		int seaLevel = WatershedsMod.SeaLevel;
		int waterBlockId = gcfg.waterBlockId;
		ushort[] array = new ushort[1024];
		for (int i = 0; i < riverInfluence.Length; i++)
		{
			double riverDistance = riverInfluence[i].RiverDistance;
			array[i] = (ushort)((!(riverDistance <= 0.0)) ? ((ushort)Math.Min(riverDistance, 65535.0)) : 0);
		}
		chunks[0].MapChunk.SetModdata("riverDistance", array);
		int num = Math.Min(mapsizeY - 1, chunks.Length * 32);
		for (int j = 0; j < 32; j++)
		{
			for (int k = 0; k < 32; k++)
			{
				int num2 = Mapping.ChunkIndex2d(k, j);
				RiverColumnInfluence influence = riverInfluence[num2];
				if (!(influence.RiverDistance <= 0.0))
				{
					continue;
				}
				for (int l = 1; l < num; l++)
				{
					if (RiversCompatibility.ShouldBeCarved(in influence, l, seaLevel, mapsizeY))
					{
						int num3 = l / 32;
						int y = l % 32;
						int index3d = Mapping.ChunkIndex3d(k, y, j);
						bool flag = l < seaLevel;
						chunks[num3].Data[index3d] = 0;
						chunks[num3].Data.SetFluid(index3d, flag ? waterBlockId : 0);
					}
				}
				RiversCompatibility.GetCarveRange(in influence, seaLevel, mapsizeY, out var carveBottom, out var carveTop);
				bool flag2 = terrainHeightMap[num2] >= carveTop;
				bool flag3 = terrainHeightMap[num2] >= carveBottom;
				if (!flag2 & flag3)
				{
					int num4 = Math.Max(carveBottom - 1, 0);
					terrainHeightMap[num2] = (ushort)num4;
					rainHeightMap[num2] = (ushort)Math.Max(num4, seaLevel - 1);
				}
			}
		}
	}

	public TerrainGenerationLib.TerrainOctavesSample SampleTerrainOctavesForColumn(MapCoordinate blockColumnInChunkCoord, TerrainOctaves terrainOctaves)
	{
		float num = 1f / 32f;
		double[] lerpedAmplitudes = TempDataThreadLocal.Value.LerpedAmplitudes;
		double[] lerpedThresholds = TempDataThreadLocal.Value.LerpedThresholds;
		for (int i = 0; i < NumberOfOctaves; i++)
		{
			lerpedAmplitudes[i] = GameMath.BiLerp(terrainOctaves.octNoiseX0[i], terrainOctaves.octNoiseX1[i], terrainOctaves.octNoiseX2[i], terrainOctaves.octNoiseX3[i], (float)blockColumnInChunkCoord.X * num, (float)blockColumnInChunkCoord.Z * num);
			lerpedThresholds[i] = GameMath.BiLerp(terrainOctaves.octThX0[i], terrainOctaves.octThX1[i], terrainOctaves.octThX2[i], terrainOctaves.octThX3[i], (float)blockColumnInChunkCoord.X * num, (float)blockColumnInChunkCoord.Z * num);
		}
		return new TerrainGenerationLib.TerrainOctavesSample(lerpedAmplitudes, lerpedThresholds);
	}

	public (TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion) CreateDistortionEffectsForColumn(WorldMapCoordinate worldCoordinate, MapCoordinate blockColumnInChunkCoordinate, Mapping.RegionMapCorners upheavalMapCorners, Mapping.RegionMapCorners oceanMapCorners, float streamInfluence = 0f)
	{
		TerrainGenerationLib.VectorXZ baseDistortion = TerrainGenerationLib.NewDistortionNoise(worldCoordinate, Distort2dx, Distort2dz);
		return CreateDistortionEffectsForColumn(baseDistortion, worldCoordinate, blockColumnInChunkCoordinate, upheavalMapCorners, oceanMapCorners, streamInfluence);
	}

	public (TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion) CreateDistortionEffectsForColumn(TerrainGenerationLib.VectorXZ baseDistortion, WorldMapCoordinate worldCoordinate, MapCoordinate blockColumnInChunkCoordinate, Mapping.RegionMapCorners upheavalMapCorners, Mapping.RegionMapCorners oceanMapCorners, float streamInfluence = 0f)
	{
		TerrainGenerationLib.VectorXZ item = TerrainGenerationLib.ApplyIsotropicDistortionThreshold(baseDistortion * 4.0, 40.0, 763.6753236814714);
		TerrainGenerationLib.VectorXZ distGeo = TerrainGenerationLib.ApplyIsotropicDistortionThreshold(baseDistortion * 10.0, 10.0, 1909.1883092036783);
		float upheavalDistortion = TerrainGenerationLib.CalcUpheavalDistortion(upheavalMapCorners, blockColumnInChunkCoordinate, worldCoordinate, distGeo, GeoUpheavalNoise, 32);
		upheavalDistortion = TerrainGenerationLib.FadeUpheavalUnderStreams(upheavalDistortion, streamInfluence);
		float num = TerrainGenerationLib.CalcOceanDistortion(oceanMapCorners, blockColumnInChunkCoordinate, 32, MapSizeY);
		float item2 = num + upheavalDistortion;
		return (terrainDistortion: item, heightDistortion: item2, oceanDistortion: num);
	}

	public WatershedsNormalizedSimplexFractalNoise.ColumnNoise CreateColumnNoise(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, WorldMapCoordinate columnWorldCoordinate, TerrainGenerationLib.VectorXZ terrainDistortion)
	{
		double relativeYFrequency = 0.5 / TerraGenConfig.terrainNoiseVerticalScale;
		return TerrainNoise.ForColumn(relativeYFrequency, terrainOctavesSample.lerpedAmplitudes, terrainOctavesSample.lerpedThresholds, (double)columnWorldCoordinate.X + terrainDistortion.X, (double)columnWorldCoordinate.Z + terrainDistortion.Z);
	}

	public int GetPreWatershedsBlockColumnHeight(WorldMapCoordinate playerWorldCoordinate)
	{
		if (WatershedsMod.Instance == null)
		{
			throw new OperationCanceledException("WatershedsMod disposed during terrain sampling.");
		}
		SmallChunkMapCoordinate currentChunkCoordinate = Mapping.WorldToMapChunkCoordinate(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(currentChunkCoordinate, RegionChunkSize, RegionSize, LandformMapByRegion, RegionMapSize, landforms, NumberOfOctaves, 32, includeClimate: true);
		MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(playerWorldCoordinate.X % 32, playerWorldCoordinate.Z % 32);
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, playerWorldCoordinate, context, this);
		float item = tuple.heightDistortion;
		float item2 = tuple.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item3 = tuple.columnNoise;
		float item4 = tuple.coastalDistortion;
		RiverTerrainInfluence riverTerrainInfluenceAt = TerrainGenerationLib.GetRiverTerrainInfluenceAt(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		item = TerrainGenerationLib.ReduceUpheavalInRiverValleys(item, riverTerrainInfluenceAt.RiverLerp, item2 + item4);
		int baseHeight = TerrainGenerationLib.CalculateColumnHeight(blockColumnInChunkCoordinate, context, landforms, item3, item, MapSizeY, 0f, 0f, riverTerrainInfluenceAt.RiverLerp, RiversCompatibility.RiverTerrainYThresholds, item4);
		return TerrainGenerationLib.ApplySeaLevelRiseAdjustmentWithClimate(blockColumnInChunkCoordinate, context, 32, baseHeight, playerWorldCoordinate, Distort2dx, Distort2dz, WatershedsMod.SeaLevel);
	}

	public WatershedsTerrainColumnSample SamplePreWatershedsColumn(WorldMapCoordinate playerWorldCoordinate)
	{
		if (WatershedsMod.Instance == null)
		{
			throw new OperationCanceledException("WatershedsMod disposed during terrain sampling.");
		}
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(smallChunkMapCoordinate, RegionChunkSize, RegionSize, LandformMapByRegion, RegionMapSize, landforms, NumberOfOctaves, 32, includeClimate: true);
		MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(playerWorldCoordinate.X % 32, playerWorldCoordinate.Z % 32);
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, playerWorldCoordinate, context, this);
		float item = tuple.heightDistortion;
		float item2 = tuple.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item3 = tuple.columnNoise;
		float item4 = tuple.coastalDistortion;
		RiverTerrainInfluence riverTerrainInfluenceAt = TerrainGenerationLib.GetRiverTerrainInfluenceAt(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		item = TerrainGenerationLib.ReduceUpheavalInRiverValleys(item, riverTerrainInfluenceAt.RiverLerp, item2 + item4);
		int num = TerrainGenerationLib.CalculateColumnHeight(blockColumnInChunkCoordinate, context, landforms, item3, item, MapSizeY, 0f, 0f, riverTerrainInfluenceAt.RiverLerp, RiversCompatibility.RiverTerrainYThresholds, item4);
		int seaLevel = WatershedsMod.SeaLevel;
		float num2 = TerrainGenerationLib.CalculateRainfallFromClimate(blockColumnInChunkCoordinate, context, 32, num, playerWorldCoordinate, Distort2dx, Distort2dz);
		if (num2 >= 0f)
		{
			num = TerrainGenerationLib.ApplySeaLevelRiseAdjustment(num, num2, seaLevel);
		}
		int num3 = SampleClimateColor(blockColumnInChunkCoordinate, context, 32, playerWorldCoordinate, Distort2dx, Distort2dz);
		SampleForestAndShrubDensity(smallChunkMapCoordinate, blockColumnInChunkCoordinate, out var forestDensity, out var shrubDensity);
		return new WatershedsTerrainColumnSample
		{
			Height = num,
			ClimateColor = num3,
			Rainfall = Math.Clamp(num2, 0f, 1f),
			Temperature = (float)((num3 >> 16) & 0xFF) / 255f,
			ForestDensity = forestDensity,
			ShrubDensity = shrubDensity
		};
	}

	private static int SampleClimateColor(MapCoordinate blockColumnInChunkCoordinate, TerrainGenerationLib.TerrainGenerationContext context, int chunkSize, WorldMapCoordinate worldCoordinate, SimplexNoise distort2dx, SimplexNoise distort2dz)
	{
		if (context.ClimateMapCorners.UpLeft == 0 && context.ClimateMapCorners.UpRight == 0 && context.ClimateMapCorners.BotLeft == 0 && context.ClimateMapCorners.BotRight == 0)
		{
			return 0;
		}
		double num = distort2dx.Noise(worldCoordinate.X, worldCoordinate.Z);
		double num2 = distort2dz.Noise(worldCoordinate.X, worldCoordinate.Z);
		float num3 = 1f / (float)chunkSize;
		float lx = (float)blockColumnInChunkCoordinate.X * num3 + (float)num / (float)chunkSize;
		float ly = (float)blockColumnInChunkCoordinate.Z * num3 + (float)num2 / (float)chunkSize;
		return GameMath.BiLerpRgbColor(lx, ly, context.ClimateMapCorners.UpLeft, context.ClimateMapCorners.UpRight, context.ClimateMapCorners.BotLeft, context.ClimateMapCorners.BotRight);
	}

	private void SampleForestAndShrubDensity(SmallChunkMapCoordinate chunkCoordinate, MapCoordinate blockColumnInChunkCoordinate, out float forestDensity, out float shrubDensity)
	{
		forestDensity = 0f;
		shrubDensity = 0f;
		WatershedsGenMaps watershedsGenMaps = WatershedsMod.Instance?.watershedsGenMaps;
		if (watershedsGenMaps?.climateGen != null && watershedsGenMaps.forestGen != null && watershedsGenMaps.bushGen != null)
		{
			MapCoordinate chunkInRegionCoordinate = new MapCoordinate(chunkCoordinate.X % RegionChunkSize, chunkCoordinate.Z % RegionChunkSize);
			MapCoordinate regionCoordinate = new MapCoordinate(chunkCoordinate.X / RegionChunkSize, chunkCoordinate.Z / RegionChunkSize);
			IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, RegionSize, 2, TerraGenConfig.climateMapScale, watershedsGenMaps.climateGen, "climate");
			IntDataMap2D orCreateClimateDerivedMap = GetOrCreateClimateDerivedMap(forestMapByRegion, regionCoordinate, regionMap, watershedsGenMaps.forestGen, TerraGenConfig.forestMapScale);
			IntDataMap2D orCreateClimateDerivedMap2 = GetOrCreateClimateDerivedMap(shrubMapByRegion, regionCoordinate, regionMap, watershedsGenMaps.bushGen, TerraGenConfig.shrubMapScale);
			forestDensity = SampleDensityMap(orCreateClimateDerivedMap, chunkInRegionCoordinate, blockColumnInChunkCoordinate);
			shrubDensity = SampleDensityMap(orCreateClimateDerivedMap2, chunkInRegionCoordinate, blockColumnInChunkCoordinate);
		}
	}

	private IntDataMap2D GetOrCreateClimateDerivedMap(ConcurrentDictionary<int, IntDataMap2D> cache, MapCoordinate regionCoordinate, IntDataMap2D climateMap, MapLayerBase generator, int scale)
	{
		int key = regionCoordinate.Z * RegionMapSize + regionCoordinate.X;
		return cache.GetOrAdd(key, (int _) =>
		{
			IntDataMap2D intDataMap2D = new IntDataMap2D();
			int num = RegionSize / scale;
			intDataMap2D.Size = num + 1;
			intDataMap2D.BottomRightPadding = 1;
			lock (generator)
			{
				generator.SetInputMap(climateMap, intDataMap2D);
				intDataMap2D.Data = generator.GenLayer(regionCoordinate.X * num, regionCoordinate.Z * num, num + 1, num + 1);
				return intDataMap2D;
			}
		});
	}

	private float SampleDensityMap(IntDataMap2D map, MapCoordinate chunkInRegionCoordinate, MapCoordinate blockColumnInChunkCoordinate)
	{
		float num = (float)map.InnerSize / (float)RegionChunkSize;
		int unpaddedInt = map.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num), (int)((float)chunkInRegionCoordinate.Z * num));
		int unpaddedInt2 = map.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num + num), (int)((float)chunkInRegionCoordinate.Z * num));
		int unpaddedInt3 = map.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num), (int)((float)chunkInRegionCoordinate.Z * num + num));
		int unpaddedInt4 = map.GetUnpaddedInt((int)((float)chunkInRegionCoordinate.X * num + num), (int)((float)chunkInRegionCoordinate.Z * num + num));
		return GameMath.BiLerp(unpaddedInt, unpaddedInt2, unpaddedInt3, unpaddedInt4, (float)blockColumnInChunkCoordinate.X / 32f, (float)blockColumnInChunkCoordinate.Z / 32f) / 255f;
	}

	public int GetPostErosionBlockColumnHeight(WorldMapCoordinate playerWorldCoordinate, float streamInfluence = 0f)
	{
		if (WatershedsMod.Instance == null)
		{
			throw new OperationCanceledException("WatershedsMod disposed during terrain sampling.");
		}
		SmallChunkMapCoordinate currentChunkCoordinate = Mapping.WorldToMapChunkCoordinate(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(currentChunkCoordinate, RegionChunkSize, RegionSize, LandformMapByRegion, RegionMapSize, landforms, NumberOfOctaves, 32, includeClimate: true);
		MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(playerWorldCoordinate.X % 32, playerWorldCoordinate.Z % 32);
		float num = CalculateErosionDisplacement(playerWorldCoordinate.X, playerWorldCoordinate.Z, context, blockColumnInChunkCoordinate);
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, playerWorldCoordinate, context, this, streamInfluence, 0f, num);
		float item = tuple.heightDistortion;
		float item2 = tuple.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item3 = tuple.columnNoise;
		float item4 = tuple.coastalDistortion;
		RiverTerrainInfluence riverTerrainInfluenceAt = TerrainGenerationLib.GetRiverTerrainInfluenceAt(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		item = TerrainGenerationLib.ReduceUpheavalInRiverValleys(item, riverTerrainInfluenceAt.RiverLerp, item2 + item4 + num);
		int baseHeight = TerrainGenerationLib.CalculateColumnHeight(blockColumnInChunkCoordinate, context, landforms, item3, item, MapSizeY, streamInfluence, 0f, riverTerrainInfluenceAt.RiverLerp, RiversCompatibility.RiverTerrainYThresholds, item4);
		return TerrainGenerationLib.ApplySeaLevelRiseAdjustmentWithClimate(blockColumnInChunkCoordinate, context, 32, baseHeight, playerWorldCoordinate, Distort2dx, Distort2dz, WatershedsMod.SeaLevel, streamInfluence);
	}

	private float CalculateErosionDisplacement(int worldX, int worldZ, TerrainGenerationLib.TerrainGenerationContext context, MapCoordinate blockColumnInChunkCoordinate)
	{
		if (!WatershedsConfigAccess.EROSION_ENABLED)
		{
			return 0f;
		}
		float x = context.RegionMapChunkStartCoordinate.X + (float)blockColumnInChunkCoordinate.X * context.ChunkPixelSize * context.ChunkBlockDelta;
		float z = context.RegionMapChunkStartCoordinate.Z + (float)blockColumnInChunkCoordinate.Z * context.ChunkPixelSize * context.ChunkBlockDelta;
		float num = TerrainGenerationLib.SumErodableLandformWeightsAt(context.LandLerpMap, x, z);
		if (num <= 0f)
		{
			return 0f;
		}
		GenTerraSampler genTerraSampler = WatershedsMod.Instance?.terrainSampler;
		if (genTerraSampler == null)
		{
			return 0f;
		}
		float num2 = CalculateWeightedErosionDisplacement(worldX, worldZ, num, genTerraSampler, api.World.Seed, WatershedsMod.SeaLevel, MapSizeY, null);
		float num3 = 1f;
		if (WatershedsMod.IsRiversLoaded)
		{
			num3 = RiversCompatibility.GetRiverTerrainInfluenceAtWorldPosition(worldX, worldZ).RiverLerp;
		}
		return num2 * num3;
	}

	private static float CalculateWeightedErosionDisplacement(int worldX, int worldZ, float erodableWeight, GenTerraSampler terrainSampler, int worldSeed, float valleyAltitude, float peakAltitude, ConcurrentDictionary<(int, int, TerrainChunkSize), MultiResolutionSlopeResult> slopeCache)
	{
		MultiResolutionSlopeResult multiResolutionSlopeResult = MultiResolutionSlopeCalculator.CalculateInterpolatedSlope(worldX, worldZ, WatershedsConfigAccess.EROSION_SLOPE_RESOLUTION, terrainSampler, worldSeed, slopeCache, ignoreRivers: true);
		Vec2d vec2d = Mapping.SlopeToCardinalVector(multiResolutionSlopeResult.Slope);
		return (RidgeGullyErosionFilter.Evaluate(worldX, worldZ, multiResolutionSlopeResult.Slope.Height, valleyAltitude, peakAltitude, (float)vec2d.X, (float)vec2d.Y).AbsoluteHeight - (float)multiResolutionSlopeResult.Slope.Height) * WatershedsConfigAccess.EROSION_STRENGTH * erodableWeight;
	}

	private int GetCachedBlockColumnHeight(WorldMapCoordinate coordinate, ConcurrentDictionary<WorldMapCoordinate, int> heightCache)
	{
		if (heightCache.TryGetValue(coordinate, out var value))
		{
			return value;
		}
		if (postStreamHeightCache.TryGetValue(coordinate, out var value2))
		{
			heightCache[coordinate] = value2;
			return value2;
		}
		int postStreamBlockColumnHeight = GetPostStreamBlockColumnHeight(coordinate, WatershedGeneration);
		postStreamHeightCache.Set(coordinate, postStreamBlockColumnHeight);
		heightCache[coordinate] = postStreamBlockColumnHeight;
		return postStreamBlockColumnHeight;
	}

	public int GetPostStreamBlockColumnHeight(WorldMapCoordinate playerWorldCoordinate, WatershedGeneration watershedGeneration)
	{
		SmallChunkMapCoordinate chunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		bool isChunkInfluencedByAStream = false;
		if (watershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk) == TryFindChunkResult.Found && watershedChunk.StreamsInfluencingThisChunk.Value != null)
		{
			isChunkInfluencedByAStream = true;
		}
		LargeChunkMapCoordinate chunkMapCoordinate2 = chunkMapCoordinate.ToLargeChunkCoordinate();
		if (watershedGeneration.TryFindLargeChunkWithCoordinates(chunkMapCoordinate2, out var largeChunk) == TryFindChunkResult.Found && largeChunk?.LargeStreamsInfluencingThisChunk.Value != null)
		{
			isChunkInfluencedByAStream = true;
		}
		MassiveWatershedChunk massiveChunk = null;
		if (WatershedsConfigAccess.MASSIVE_STREAMS_ENABLED)
		{
			MassiveChunkMapCoordinate chunkMapCoordinate3 = chunkMapCoordinate2.ToMassiveChunkCoordinate();
			if (watershedGeneration.TryFindMassiveChunkWithCoordinates(chunkMapCoordinate3, out massiveChunk) == TryFindChunkResult.Found && massiveChunk?.MassiveStreamsInfluencingThisChunk.Value != null)
			{
				isChunkInfluencedByAStream = true;
			}
		}
		var (streamInfluence, heightDisplacementFromStream, _, bedAlpha, _, _, canyonNoiseReduction) = TerrainGenerationLib.CalculateStreamInfluenceForCoordinate(playerWorldCoordinate, isChunkInfluencedByAStream, watershedChunk, watershedGeneration, largeChunk, StreamRoughnessOctaves, NumberOfOctaves, null, null, massiveChunk);
		return CalculateColumnHeightWithStreamEffects(playerWorldCoordinate, streamInfluence, heightDisplacementFromStream, canyonNoiseReduction, bedAlpha);
	}

	private int GetSingleStreamBlockColumnHeight<TCoordinate>(WorldMapCoordinate coordinate, StreamMap<TCoordinate> streamMap) where TCoordinate : IChunkCoordinate
	{
		var (streamInfluence, heightDisplacementFromStream, _, bedAlpha, _, _, canyonNoiseReduction) = TerrainGenerationLib.CalculateSingleStreamInfluenceForCoordinate(streamMap, coordinate, StreamRoughnessOctaves, NumberOfOctaves);
		return CalculateColumnHeightWithStreamEffects(coordinate, streamInfluence, heightDisplacementFromStream, canyonNoiseReduction, bedAlpha);
	}

	private int CalculateColumnHeightWithStreamEffects(WorldMapCoordinate playerWorldCoordinate, float streamInfluence, float heightDisplacementFromStream, float canyonNoiseReduction, float bedAlpha)
	{
		SmallChunkMapCoordinate currentChunkCoordinate = Mapping.WorldToMapChunkCoordinate(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		MapCoordinate blockColumnInChunkCoordinate = new MapCoordinate(playerWorldCoordinate.X % 32, playerWorldCoordinate.Z % 32);
		TerrainGenerationLib.TerrainGenerationContext context = TerrainGenerationLib.CreateTerrainGenerationContext(currentChunkCoordinate, RegionChunkSize, RegionSize, LandformMapByRegion, RegionMapSize, landforms, NumberOfOctaves, 32, includeClimate: true);
		float num = CalculateErosionDisplacement(playerWorldCoordinate.X, playerWorldCoordinate.Z, context, blockColumnInChunkCoordinate);
		(TerrainGenerationLib.TerrainOctavesSample terrainOctavesSample, TerrainGenerationLib.VectorXZ terrainDistortion, float heightDistortion, float oceanDistortion, WatershedsNormalizedSimplexFractalNoise.ColumnNoise columnNoise, float coastalDistortion) tuple = TerrainGenerationLib.GenerateTerrainNoiseDataForColumn(blockColumnInChunkCoordinate, playerWorldCoordinate, context, this, streamInfluence, heightDisplacementFromStream, num);
		float item = tuple.heightDistortion;
		float item2 = tuple.oceanDistortion;
		WatershedsNormalizedSimplexFractalNoise.ColumnNoise item3 = tuple.columnNoise;
		float item4 = tuple.coastalDistortion;
		RiverTerrainInfluence riverTerrainInfluenceAt = TerrainGenerationLib.GetRiverTerrainInfluenceAt(playerWorldCoordinate.X, playerWorldCoordinate.Z);
		item = TerrainGenerationLib.ReduceUpheavalInRiverValleys(item, riverTerrainInfluenceAt.RiverLerp, item2 + item4 + heightDisplacementFromStream + num);
		int baseHeight = TerrainGenerationLib.CalculateColumnHeight(blockColumnInChunkCoordinate, context, landforms, item3, item, MapSizeY, streamInfluence, canyonNoiseReduction, riverTerrainInfluenceAt.RiverLerp, RiversCompatibility.RiverTerrainYThresholds, item4);
		int seaLevel = WatershedsMod.SeaLevel;
		baseHeight = TerrainGenerationLib.ApplySeaLevelRiseAdjustmentWithClimate(blockColumnInChunkCoordinate, context, 32, baseHeight, playerWorldCoordinate, Distort2dx, Distort2dz, seaLevel, bedAlpha);
		if (riverTerrainInfluenceAt.IsInsideChannel)
		{
			int num2 = (int)(riverTerrainInfluenceAt.BankFactor * (double)(MapSizeY - seaLevel));
			int val = seaLevel - num2 - 1;
			baseHeight = Math.Min(baseHeight, val);
		}
		return baseHeight;
	}

	public static Vec3d CalculateStreamPushVector(StreamMapSample streamSample)
	{
		if (streamSample == null || !streamSample.flowDirection.HasValue)
		{
			return new Vec3d(0.0, 0.0, 0.0);
		}
		StreamType streamType = streamSample.streamType;
		if (!WatershedsConfigAccess.STREAM_WATER_PUSH_ENABLED(streamType))
		{
			return new Vec3d(0.0, 0.0, 0.0);
		}
		float num = WatershedsConfigAccess.STREAM_WATER_PUSH_MAGNITUDE(streamType);
		float widthFactor = streamSample.WidthFactor;
		float num2 = num * widthFactor;
		float num3 = WatershedsConfigAccess.STREAM_WATER_PUSH_BANK_SPEED_FACTOR(streamType);
		float num4 = num3 + streamSample.bedAlpha * (1f - num3);
		num2 *= num4;
		float num5 = (float)streamSample.flowDirection.Value.X / 1000f;
		float num6 = (float)streamSample.flowDirection.Value.Z / 1000f;
		return new Vec3d(num5 * num2, 0.0, num6 * num2);
	}

	private static void StoreWatershedFlowInChunkModdata(IServerChunk chunk, SmallWatershedChunk watershedChunk)
	{
		if (chunk != null && watershedChunk != null)
		{
			byte[] data = SerializerUtil.Serialize(GetChunkFlowMagnitude(watershedChunk));
			chunk.SetModdata("watershedFlowMagnitude", data);
		}
	}

	private static void StoreGroundwaterDataInChunkModdata(IServerChunk chunk, SmallWatershedChunk watershedChunk, ushort[] rainHeightMap, SmallChunkMapCoordinate currentChunkCoordinate)
	{
		if (chunk == null || rainHeightMap == null)
		{
			return;
		}
		GroundwaterColumnData groundwaterColumnData = new GroundwaterColumnData(32);
		double chunkFlowMagnitude = GetChunkFlowMagnitude(watershedChunk);
		double b = 0.0;
		double b2 = 0.0;
		double a = 0.0;
		WatershedGeneration watershedGeneration = WatershedsMod.Instance?.watershedGeneration;
		if (watershedGeneration != null)
		{
			if (WatershedsConfigAccess.GROUNDWATER_ENABLED)
			{
				watershedGeneration.EnsureSmallChunkAtStage(currentChunkCoordinate.X + 1, currentChunkCoordinate.Z, GenerationStage.SmallWaterFlow);
				watershedGeneration.EnsureSmallChunkAtStage(currentChunkCoordinate.X + 1, currentChunkCoordinate.Z + 1, GenerationStage.SmallWaterFlow);
				watershedGeneration.EnsureSmallChunkAtStage(currentChunkCoordinate.X, currentChunkCoordinate.Z + 1, GenerationStage.SmallWaterFlow);
			}
			b = GetNeighborFlowMagnitude(currentChunkCoordinate.X + 1, currentChunkCoordinate.Z);
			b2 = GetNeighborFlowMagnitude(currentChunkCoordinate.X + 1, currentChunkCoordinate.Z + 1);
			a = GetNeighborFlowMagnitude(currentChunkCoordinate.X, currentChunkCoordinate.Z + 1);
		}
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				int num = i * 32 + j;
				groundwaterColumnData.SurfaceY[num] = rainHeightMap[num];
				float num2 = (float)j / 31f;
				float num3 = (float)i / 31f;
				double a2 = Lerp(chunkFlowMagnitude, b, num2);
				double b3 = Lerp(a, b2, num2);
				double flow = Lerp(a2, b3, num3);
				int value = CalculateGroundwaterDepth(flow);
				groundwaterColumnData.GroundwaterDepth[num] = (byte)Math.Clamp(value, 0, 255);
			}
		}
		byte[] data = SerializerUtil.Serialize(groundwaterColumnData);
		chunk.SetModdata("watershedGroundwater", data);
	}

	private static double GetChunkFlowMagnitude(SmallWatershedChunk watershedChunk)
	{
		if (watershedChunk == null)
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

	private static double GetNeighborFlowMagnitude(int chunkX, int chunkZ)
	{
		SmallChunkMapCoordinate chunkMapCoordinate = new SmallChunkMapCoordinate(chunkX, chunkZ);
		if (WatershedGeneration.TryFindChunkWithCoordinates(chunkMapCoordinate, out var watershedChunk) != TryFindChunkResult.Found)
		{
			return 0.0;
		}
		return GetChunkFlowMagnitude(watershedChunk);
	}

	private static double Lerp(double a, double b, double t)
	{
		return a + (b - a) * t;
	}

	private static int CalculateGroundwaterDepth(double flow)
	{
		if (flow <= 0.0)
		{
			return 0;
		}
		double num = Math.Min(flow / WatershedsConfigAccess.GROUNDWATER_FLOW_THRESHOLD, 1.0);
		return (int)(num * (double)WatershedsConfigAccess.GROUNDWATER_MAX_DEPTH);
	}

	public override void Dispose()
	{
		StoryStructureCoastalOverride.Reset();
		StoryStructureStreamExclusion.Reset();
		TempDataThreadLocal?.Dispose();
		TempDataThreadLocal = null;
		base.Dispose();
	}
}
