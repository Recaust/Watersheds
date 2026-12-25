using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.Datastructures;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.Config;
using Watersheds.Patches;

namespace Watersheds.WorldGen.GenMapsReplacement;

public class WatershedsGenMaps : ModSystem
{
	private static readonly Lock DebugDrawLock = new Lock();

	private ICoreServerAPI sapi;

	private ICoreClientAPI capi;

	public MapLayerBase upheavelGen;

	public MapLayerBase oceanGen;

	public MapLayerBase coastalGen;

	public MapLayerBase climateGen;

	public MapLayerBase flowerGen;

	public MapLayerBase bushGen;

	public MapLayerBase forestGen;

	public MapLayerBase beachGen;

	public MapLayerBase geologicprovinceGen;

	public MapLayerBase landformsGen;

	public int noiseSizeUpheavel;

	public int noiseSizeOcean;

	public int noiseSizeClimate;

	public int noiseSizeForest;

	public int noiseSizeBeach;

	public int noiseSizeShrubs;

	public int noiseSizeGeoProv;

	public int noiseSizeLandform;

	private LatitudeData latdata = new LatitudeData();

	private readonly List<ForceLandform> forceLandforms = new List<ForceLandform>();

	private readonly List<ForceClimate> forceClimate = new List<ForceClimate>();

	private readonly List<ForceLandform> deferredForceLandforms = new List<ForceLandform>();

	private NormalizedSimplexNoise noisegenX;

	private NormalizedSimplexNoise noisegenZ;

	public List<XZ> requireLandAt = new List<XZ>();

	private readonly Lock requireLandAtSync = new Lock();

	private long oceanSeed;

	private float oceanLandcover;

	private float oceanScaleMul;

	private bool oceanRequiresSpawnOffset;

	private int coastalBlurRadius;

	internal MethodInfo addHeightmapToRegionMethod;

	internal MethodInfo addForcedLandformMethod;

	public static float UpheavelCommonness { get; set; }

	public override bool ShouldLoad(EnumAppSide side)
	{
		return true;
	}

	public override void Start(ICoreAPI api)
	{
		api.Network.RegisterChannel("latitudedata").RegisterMessageType(typeof(LatitudeData));
	}

	public void ForceClimateAt(ForceClimate climate)
	{
		forceClimate.Add(climate);
	}

	public void ForceLandformAt(ForceLandform landform)
	{
		forceLandforms.Add(landform);
		ForceLandAt(landform);
		LandformVariant[] landFormsByIndex = WatershedsNoiseLandforms.Landforms.LandFormsByIndex;
		for (int i = 0; i < landFormsByIndex.Length; i++)
		{
			if (landFormsByIndex[i].Code.Path == landform.LandformCode)
			{
				landform.landFormIndex = i;
				break;
			}
		}
	}

	public void ForceLandAt(ForceLandform fl)
	{
		if (noiseSizeOcean == 0 || sapi == null)
		{
			deferredForceLandforms.Add(fl);
			return;
		}
		if (GameVersion.IsLowerVersionThan(sapi.WorldManager.SaveGame.CreatedGameVersion, "1.20.0-pre.14"))
		{
			int regionSize = sapi.WorldManager.RegionSize;
			int radius = fl.Radius;
			int num = (fl.CenterPos.X - radius) * noiseSizeOcean / regionSize;
			int num2 = (fl.CenterPos.Z - radius) * noiseSizeOcean / regionSize;
			int num3 = (fl.CenterPos.X + radius) * noiseSizeOcean / regionSize;
			int num4 = (fl.CenterPos.Z + radius) * noiseSizeOcean / regionSize;
			using (requireLandAtSync.EnterScope())
			{
				for (int i = num; i <= num3; i++)
				{
					for (int j = num2; j < num4; j++)
					{
						requireLandAt.Add(new XZ(i, j));
					}
				}
			}
		}
		else
		{
			int radius2 = fl.Radius + 32;
			ForceRandomLandArea(fl.CenterPos.X, fl.CenterPos.Z, radius2);
		}
		if (oceanGen != null)
		{
			RebuildOceanLayers();
		}
	}

	private void ForceRandomLandArea(int positionX, int positionZ, int radius)
	{
		if (sapi == null)
		{
			return;
		}
		if (WatershedsMod.IsTerraPretyLoaded)
		{
			double num = sapi.WorldManager.RegionSize;
			double num2 = (double)noiseSizeOcean / num;
			using (requireLandAtSync.EnterScope())
			{
				requireLandAt.Add(new XZ((int)((double)positionX * num2), (int)((double)positionZ * num2)));
				return;
			}
		}
		int regionSize = sapi.WorldManager.RegionSize;
		int num3 = (positionX - radius) * noiseSizeOcean / regionSize;
		int num4 = (positionZ - radius) * noiseSizeOcean / regionSize;
		int num5 = (positionX + radius) * noiseSizeOcean / regionSize;
		int num6 = (positionZ + radius) * noiseSizeOcean / regionSize;
		LCGRandom lCGRandom = new LCGRandom(sapi.World.Seed);
		lCGRandom.InitPositionSeed(positionX, positionZ);
		NaturalShape naturalShape = new NaturalShape(lCGRandom);
		int num7 = num5 - num3;
		int num8 = num6 - num4;
		naturalShape.InitSquare(num7, num8);
		naturalShape.Grow(num7 * num8);
		using (requireLandAtSync.EnterScope())
		{
			foreach (Vec2i position in naturalShape.GetPositions())
			{
				requireLandAt.Add(new XZ(num3 + position.X, num4 + position.Y));
			}
		}
	}

	public override void StartClientSide(ICoreClientAPI api)
	{
		api.Network.GetChannel("latitudedata").SetMessageHandler<LatitudeData>(OnLatitudeDataReceived);
		api.Event.LevelFinalize += Event_LevelFinalize;
		capi = api;
	}

	private void Event_LevelFinalize()
	{
		capi.World.Calendar.OnGetLatitude = GetLatitude;
	}

	private void OnLatitudeDataReceived(LatitudeData latdata)
	{
		this.latdata = latdata;
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		sapi = api;
		api.Event.InitWorldGenerator(InitWorldGen, "standard");
		api.Event.InitWorldGenerator(InitWorldGen, "superflat");
		api.Event.MapRegionGeneration(OnMapRegionGen, "standard");
		api.Event.MapRegionGeneration(OnMapRegionGen, "superflat");
		api.Event.PlayerJoin += (IServerPlayer plr) =>
		{
			api.Network.GetChannel("latitudedata").SendPacket(latdata, plr);
		};
	}

	public void InitWorldGen()
	{
		using (requireLandAtSync.EnterScope())
		{
			requireLandAt.Clear();
		}
		forceLandforms.Clear();
		long seed = sapi.WorldManager.Seed;
		noiseSizeOcean = sapi.WorldManager.RegionSize / TerraGenConfig.oceanMapScale;
		noiseSizeUpheavel = sapi.WorldManager.RegionSize / TerraGenConfig.climateMapScale;
		noiseSizeClimate = sapi.WorldManager.RegionSize / TerraGenConfig.climateMapScale;
		noiseSizeForest = sapi.WorldManager.RegionSize / TerraGenConfig.forestMapScale;
		noiseSizeShrubs = sapi.WorldManager.RegionSize / TerraGenConfig.shrubMapScale;
		noiseSizeGeoProv = sapi.WorldManager.RegionSize / TerraGenConfig.geoProvMapScale;
		noiseSizeLandform = sapi.WorldManager.RegionSize / TerraGenConfig.landformMapScale;
		noiseSizeBeach = sapi.WorldManager.RegionSize / TerraGenConfig.beachMapScale;
		ITreeAttribute worldConfiguration = sapi.WorldManager.SaveGame.WorldConfiguration;
		string text = worldConfiguration.GetString("worldClimate", "realistic");
		float tempModifier = worldConfiguration.GetString("globalTemperature", "1").ToFloat(1f);
		float rainModifier = worldConfiguration.GetString("globalPrecipitation", "1").ToFloat(1f);
		latdata.polarEquatorDistance = worldConfiguration.GetString("polarEquatorDistance", "50000").ToInt(50000);
		UpheavelCommonness = worldConfiguration.GetString("upheavelCommonness", "0.3").ToFloat(0.3f);
		float num = worldConfiguration.GetString("landcover", "1").ToFloat(1f);
		float num2 = worldConfiguration.GetString("oceanscale", "1").ToFloat(1f);
		float landformScale = worldConfiguration.GetString("landformScale", "1.0").ToFloat(1f);
		bool realisticClimate = text == "realistic";
		int spawnMinTemp = 6;
		int spawnMaxTemp = 14;
		if (realisticClimate)
		{
			(spawnMinTemp, spawnMaxTemp) = worldConfiguration.GetString("startingClimate") switch
			{
				"hot" => (28, 32), 
				"warm" => (19, 23), 
				"cool" => (-5, 1), 
				"icy" => (-15, -10), 
				_ => (spawnMinTemp, spawnMaxTemp), 
			};
		}
		double climateNoiseMapSizeZ = (double)sapi.WorldManager.MapSizeZ / (double)TerraGenConfig.climateMapScale / (double)TerraGenConfig.climateMapSubScale;
		int polarEquatorDistance = latdata.polarEquatorDistance;
		float geologicActivityStrength = worldConfiguration.GetString("geologicActivity").ToFloat(0.05f);
		NoiseClimate noiseClimate = CreateConfiguredNoiseClimate();
		if (realisticClimate)
		{
			latdata.isRealisticClimate = true;
			latdata.ZOffset = ((NoiseClimateRealistic)noiseClimate).ZOffset;
		}
		bool flag = GameVersion.IsLowerVersionThan(sapi.WorldManager.SaveGame.CreatedGameVersion, "1.20.0-pre.14");
		if (flag)
		{
			int num3 = sapi.WorldManager.MapSizeX / sapi.WorldManager.RegionSize / 2;
			int num4 = sapi.WorldManager.MapSizeZ / sapi.WorldManager.RegionSize / 2;
			using (requireLandAtSync.EnterScope())
			{
				requireLandAt.Add(new XZ(num3 * noiseSizeOcean, num4 * noiseSizeOcean));
			}
		}
		else
		{
			int radius = 128;
			int positionX = (sapi.WorldManager.MapSizeX + 32) / 2;
			int positionZ = (sapi.WorldManager.MapSizeZ + 32) / 2;
			ForceRandomLandArea(positionX, positionZ, radius);
		}
		ClimateMapCompatibility.Detect(sapi.Logger);
		climateGen = GetClimateMapGen(seed + 1, noiseClimate);
		if (WatershedsMod.IsTerraPretyLoaded)
		{
			upheavelGen = new WatershedsMapLayerZero(seed + 873);
		}
		else
		{
			upheavelGen = GetGeoUpheavelMapGen(seed + 873, TerraGenConfig.geoUpheavelMapScale);
		}
		oceanSeed = seed + 1873;
		oceanLandcover = num;
		oceanScaleMul = num2;
		oceanRequiresSpawnOffset = flag;
		coastalBlurRadius = (WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED ? WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS : 5);
		RebuildOceanLayers();
		forestGen = GetForestMapGen(seed + 2, TerraGenConfig.forestMapScale);
		bushGen = GetForestMapGen(seed + 109, TerraGenConfig.shrubMapScale);
		flowerGen = GetForestMapGen(seed + 223, TerraGenConfig.forestMapScale);
		beachGen = GetBeachMapGen(seed + 2273, TerraGenConfig.beachMapScale);
		geologicprovinceGen = GetGeologicProvinceMapGen(seed + 3, sapi);
		landformsGen = GenMaps.GetLandformMapGen(seed + 4, noiseClimate, sapi, landformScale);
		addHeightmapToRegionMethod = landformsGen.GetType().GetMethod("AddHeightmapToRegion", BindingFlags.Instance | BindingFlags.Public);
		addForcedLandformMethod = landformsGen.GetType().GetMethod("AddForcedLandform", BindingFlags.Instance | BindingFlags.Public);
		TerraPretyCoastMapBridge.Init(sapi, this);
		sapi.World.Calendar.OnGetLatitude = GetLatitude;
		int quantityOctaves = 2;
		float num5 = 2f * (float)TerraGenConfig.landformMapScale;
		float num6 = 0.9f;
		noisegenX = NormalizedSimplexNoise.FromDefaultOctaves(quantityOctaves, 1f / num5, num6, seed + 2);
		noisegenZ = NormalizedSimplexNoise.FromDefaultOctaves(quantityOctaves, 1f / num5, num6, seed + 1231296);
		bool zeroUpheaval = WatershedsMod.IsTerraPretyLoaded;
		Mapping.ThreadSafeRegionCache.RegisterGeneratorFactory("upheaval", () => (!zeroUpheaval) ? GetGeoUpheavelMapGen(seed + 873, TerraGenConfig.geoUpheavelMapScale) : new WatershedsMapLayerZero(seed + 873));
		Mapping.ThreadSafeRegionCache.RegisterGeneratorFactory("climate", () => GetClimateMapGen(seed + 1, CreateConfiguredNoiseClimate()));
		RegisterMapPostProcessors();
		foreach (ForceLandform deferredForceLandform in deferredForceLandforms)
		{
			ForceLandAt(deferredForceLandform);
		}
		deferredForceLandforms.Clear();
		NoiseClimate CreateConfiguredNoiseClimate()
		{
			NoiseClimate noiseClimate2 = ((!realisticClimate) ? new NoiseClimatePatchy(seed) : new NoiseClimateRealistic(seed, climateNoiseMapSizeZ, polarEquatorDistance, spawnMinTemp, spawnMaxTemp)
			{
				GeologicActivityStrength = geologicActivityStrength
			});
			noiseClimate2.rainMul = rainModifier;
			noiseClimate2.tempMul = tempModifier;
			return noiseClimate2;
		}
	}

	private void RebuildOceanLayers()
	{
		List<XZ> list;
		using (requireLandAtSync.EnterScope())
		{
			list = requireLandAt.ToList();
		}
		oceanGen = GenMaps.GetOceanMapGen(oceanSeed, oceanLandcover, TerraGenConfig.oceanMapScale, oceanScaleMul, list, oceanRequiresSpawnOffset);
		coastalGen = GetCoastalMapGen(oceanSeed, oceanLandcover, TerraGenConfig.oceanMapScale, oceanScaleMul, list, oceanRequiresSpawnOffset, coastalBlurRadius);
		TerraPretyCoastField.Init(sapi, oceanSeed, oceanLandcover, oceanScaleMul, list, oceanRequiresSpawnOffset);
		TerraPretyCoastMapBridge.OnOceanLayersRebuilt(oceanGen);
		RiversCompatibility.ShareOceanMap(sapi, oceanSeed, oceanLandcover, oceanScaleMul, list, oceanRequiresSpawnOffset, noiseSizeOcean);
	}

	private void RegisterMapPostProcessors()
	{
		int regionsize = sapi.WorldManager.RegionSize;
		Mapping.ThreadSafeRegionCache.RegisterPostProcessor("landform", (IntDataMap2D map, int regionX, int regionZ) =>
		{
			int landformMapPadding = TerraGenConfig.landformMapPadding;
			foreach (ForceLandform forceLandform in forceLandforms)
			{
				ForceLandform(map, regionX, regionZ, landformMapPadding, regionsize, forceLandform);
			}
		});
		Mapping.ThreadSafeRegionCache.RegisterPostProcessor("upheaval", (IntDataMap2D map, int regionX, int regionZ) =>
		{
			int pad = 3;
			foreach (ForceLandform forceLandform2 in forceLandforms)
			{
				ForceNoUpheavel(map, regionX, regionZ, pad, regionsize, forceLandform2);
			}
		});
		Mapping.ThreadSafeRegionCache.RegisterPostProcessor("tpuplift", (IntDataMap2D map, int regionX, int regionZ) =>
		{
			int landformMapPadding = TerraGenConfig.landformMapPadding;
			foreach (ForceLandform forceLandform3 in forceLandforms)
			{
				ForceNoUpheavel(map, regionX, regionZ, landformMapPadding, regionsize, forceLandform3);
			}
		});
		Mapping.ThreadSafeRegionCache.RegisterPostProcessor("climate", (IntDataMap2D map, int regionX, int regionZ) =>
		{
			int landformMapPadding = TerraGenConfig.landformMapPadding;
			foreach (ForceClimate item in forceClimate)
			{
				ForceClimate(map, regionX, regionZ, landformMapPadding, regionsize, item);
			}
		});
	}

	private double GetLatitude(double posZ)
	{
		if (!latdata.isRealisticClimate)
		{
			return 0.5;
		}
		double num = (double)latdata.polarEquatorDistance / (double)TerraGenConfig.climateMapScale / (double)TerraGenConfig.climateMapSubScale;
		double num2 = 2.0;
		double num3 = num;
		double num4 = posZ / (double)TerraGenConfig.climateMapScale / (double)TerraGenConfig.climateMapSubScale + latdata.ZOffset;
		return num2 / num3 * (num3 - Math.Abs(Math.Abs(num4 / 2.0 - num3) % (2.0 * num3) - num3)) - 1.0;
	}

	private void OnMapRegionGen(IMapRegion mapRegion, int regionX, int regionZ, ITreeAttribute chunkGenParams = null)
	{
		int geoProvMapPadding = TerraGenConfig.geoProvMapPadding;
		lock (geologicprovinceGen)
		{
			mapRegion.GeologicProvinceMap.Data = geologicprovinceGen.GenLayer(regionX * noiseSizeGeoProv - geoProvMapPadding, regionZ * noiseSizeGeoProv - geoProvMapPadding, noiseSizeGeoProv + 2 * geoProvMapPadding, noiseSizeGeoProv + 2 * geoProvMapPadding);
		}
		mapRegion.GeologicProvinceMap.Size = noiseSizeGeoProv + 2 * geoProvMapPadding;
		mapRegion.GeologicProvinceMap.TopLeftPadding = (mapRegion.GeologicProvinceMap.BottomRightPadding = geoProvMapPadding);
		geoProvMapPadding = 2;
		lock (climateGen)
		{
			mapRegion.ClimateMap.Data = climateGen.GenLayer(regionX * noiseSizeClimate - geoProvMapPadding, regionZ * noiseSizeClimate - geoProvMapPadding, noiseSizeClimate + 2 * geoProvMapPadding, noiseSizeClimate + 2 * geoProvMapPadding);
		}
		mapRegion.ClimateMap.Size = noiseSizeClimate + 2 * geoProvMapPadding;
		mapRegion.ClimateMap.TopLeftPadding = (mapRegion.ClimateMap.BottomRightPadding = geoProvMapPadding);
		mapRegion.ForestMap.Size = noiseSizeForest + 1;
		mapRegion.ForestMap.BottomRightPadding = 1;
		forestGen.SetInputMap(mapRegion.ClimateMap, mapRegion.ForestMap);
		lock (forestGen)
		{
			mapRegion.ForestMap.Data = forestGen.GenLayer(regionX * noiseSizeForest, regionZ * noiseSizeForest, noiseSizeForest + 1, noiseSizeForest + 1);
		}
		int num = 3;
		mapRegion.UpheavelMap.Size = noiseSizeUpheavel + 2 * num;
		mapRegion.UpheavelMap.TopLeftPadding = num;
		mapRegion.UpheavelMap.BottomRightPadding = num;
		lock (upheavelGen)
		{
			mapRegion.UpheavelMap.Data = upheavelGen.GenLayer(regionX * noiseSizeUpheavel - num, regionZ * noiseSizeUpheavel - num, noiseSizeUpheavel + 2 * num, noiseSizeUpheavel + 2 * num);
		}
		int num2 = 5;
		mapRegion.OceanMap.Size = noiseSizeOcean + 2 * num2;
		mapRegion.OceanMap.TopLeftPadding = num2;
		mapRegion.OceanMap.BottomRightPadding = num2;
		MapLayerBase mapLayerBase = oceanGen;
		lock (mapLayerBase)
		{
			mapRegion.OceanMap.Data = mapLayerBase.GenLayer(regionX * noiseSizeOcean - num2, regionZ * noiseSizeOcean - num2, noiseSizeOcean + 2 * num2, noiseSizeOcean + 2 * num2);
		}
		mapRegion.BeachMap.Size = noiseSizeBeach + 1;
		mapRegion.BeachMap.BottomRightPadding = 1;
		lock (beachGen)
		{
			mapRegion.BeachMap.Data = beachGen.GenLayer(regionX * noiseSizeBeach, regionZ * noiseSizeBeach, noiseSizeBeach + 1, noiseSizeBeach + 1);
		}
		mapRegion.ShrubMap.Size = noiseSizeShrubs + 1;
		mapRegion.ShrubMap.BottomRightPadding = 1;
		bushGen.SetInputMap(mapRegion.ClimateMap, mapRegion.ShrubMap);
		lock (bushGen)
		{
			mapRegion.ShrubMap.Data = bushGen.GenLayer(regionX * noiseSizeShrubs, regionZ * noiseSizeShrubs, noiseSizeShrubs + 1, noiseSizeShrubs + 1);
		}
		mapRegion.BiomeMap.Size = noiseSizeForest + 1;
		mapRegion.BiomeMap.BottomRightPadding = 1;
		flowerGen.SetInputMap(mapRegion.ClimateMap, mapRegion.BiomeMap);
		lock (flowerGen)
		{
			mapRegion.BiomeMap.Data = flowerGen.GenLayer(regionX * noiseSizeForest, regionZ * noiseSizeForest, noiseSizeForest + 1, noiseSizeForest + 1);
		}
		geoProvMapPadding = TerraGenConfig.landformMapPadding;
		lock (landformsGen)
		{
			mapRegion.LandformMap.Data = landformsGen.GenLayer(regionX * noiseSizeLandform - geoProvMapPadding, regionZ * noiseSizeLandform - geoProvMapPadding, noiseSizeLandform + 2 * geoProvMapPadding, noiseSizeLandform + 2 * geoProvMapPadding);
		}
		mapRegion.LandformMap.Size = noiseSizeLandform + 2 * geoProvMapPadding;
		mapRegion.LandformMap.TopLeftPadding = (mapRegion.LandformMap.BottomRightPadding = geoProvMapPadding);
		addHeightmapToRegionMethod?.Invoke(landformsGen, new object[1] { mapRegion });
		TerraPretyUpliftBridge.CaptureAfterLandformGen(regionX, regionZ);
		TerraPretyCoastMapBridge.OnMapRegionGen(mapRegion, regionX, regionZ);
		if (chunkGenParams != null && chunkGenParams.HasAttribute("forceLandform"))
		{
			int num3 = chunkGenParams.GetInt("forceLandform");
			for (int i = 0; i < mapRegion.LandformMap.Data.Length; i++)
			{
				mapRegion.LandformMap.Data[i] = num3;
			}
		}
		int regionSize = sapi.WorldManager.RegionSize;
		foreach (ForceLandform forceLandform in forceLandforms)
		{
			ForceLandform(mapRegion.LandformMap, regionX, regionZ, geoProvMapPadding, regionSize, forceLandform);
			IntDataMap2D upheavelMap = mapRegion.UpheavelMap;
			if (upheavelMap?.Data != null)
			{
				ForceNoUpheavel(upheavelMap, regionX, regionZ, upheavelMap.TopLeftPadding, regionSize, forceLandform);
			}
		}
		foreach (ForceClimate item in forceClimate)
		{
			ForceClimate(mapRegion.ClimateMap, regionX, regionZ, geoProvMapPadding, regionSize, item);
		}
		mapRegion.DirtyForSaving = true;
	}

	private void ForceNoUpheavel(IntDataMap2D upheavalMap, int regionX, int regionZ, int pad, int regionsize, ForceLandform fl)
	{
		int innerSize = upheavalMap.InnerSize;
		float num = 80f;
		float num2 = (float)pad / (float)noiseSizeUpheavel + num / (float)regionsize;
		float num3 = 0f - num2;
		float num4 = 1f + num2;
		int num5 = fl.Radius + 100;
		float num6 = (float)(fl.CenterPos.X - num5) / (float)regionsize - (float)regionX;
		float num7 = (float)(fl.CenterPos.X + num5) / (float)regionsize - (float)regionX;
		float num8 = (float)(fl.CenterPos.Z - num5) / (float)regionsize - (float)regionZ;
		float num9 = (float)(fl.CenterPos.Z + num5) / (float)regionsize - (float)regionZ;
		if (!(num7 >= num3) || !(num6 <= num4) || !(num9 >= num3) || !(num8 <= num4))
		{
			return;
		}
		double num10 = Math.Pow((double)num5 / (double)regionsize * (double)innerSize, 2.0);
		double num11 = (double)fl.CenterPos.X / (double)regionsize;
		double num12 = (double)fl.CenterPos.Z / (double)regionsize;
		double num13 = num11 - (double)regionX;
		double num14 = num12 - (double)regionZ;
		num13 *= (double)innerSize;
		num14 *= (double)innerSize;
		num6 = GameMath.Clamp(num6, num3, num4) * (float)innerSize - (float)pad;
		num7 = GameMath.Clamp(num7, num3, num4) * (float)innerSize + (float)pad;
		num8 = GameMath.Clamp(num8, num3, num4) * (float)innerSize - (float)pad;
		num9 = GameMath.Clamp(num9, num3, num4) * (float)innerSize + (float)pad;
		for (int i = (int)num6; (float)i < num7; i++)
		{
			for (int j = (int)num8; (float)j < num9; j++)
			{
				double num15 = Math.Pow((double)i - num13, 2.0) + Math.Pow((double)j - num14, 2.0);
				if (num15 < num10)
				{
					double num16 = Math.Pow(1.0 - num15 / num10, 3.0) * 512.0;
					int num17 = i + pad;
					int num18 = j + pad;
					if (num17 >= 0 && num17 < upheavalMap.Size && num18 >= 0 && num18 < upheavalMap.Size)
					{
						upheavalMap.SetInt(num17, num18, (int)Math.Max(0.0, (double)upheavalMap.GetInt(num17, num18) - num16));
					}
				}
			}
		}
	}

	private void ForceClimate(IntDataMap2D climateMap, int regionX, int regionZ, int pad, int regionsize, ForceClimate fl)
	{
		int innerSize = climateMap.InnerSize;
		float num = 80f;
		float num2 = (float)pad / (float)noiseSizeClimate + num / (float)regionsize;
		float num3 = 0f - num2;
		float num4 = 1f + num2;
		float num5 = 300f;
		float num6 = (float)fl.Radius + num5;
		float num7 = ((float)fl.CenterPos.X - num6) / (float)regionsize - (float)regionX;
		float num8 = ((float)fl.CenterPos.X + num6) / (float)regionsize - (float)regionX;
		float num9 = ((float)fl.CenterPos.Z - num6) / (float)regionsize - (float)regionZ;
		float num10 = ((float)fl.CenterPos.Z + num6) / (float)regionsize - (float)regionZ;
		if (!(num8 >= num3) || !(num7 <= num4) || !(num10 >= num3) || !(num9 <= num4))
		{
			return;
		}
		double num11 = Math.Pow((double)num6 / (double)regionsize * (double)innerSize, 2.0);
		double d = Math.Pow((double)num5 / (double)regionsize * (double)innerSize, 2.0);
		double num12 = Math.Sqrt(num11) - Math.Sqrt(d);
		double num13 = (double)fl.CenterPos.X / (double)regionsize;
		double num14 = (double)fl.CenterPos.Z / (double)regionsize;
		double num15 = num13 - (double)regionX;
		double num16 = num14 - (double)regionZ;
		num15 *= (double)innerSize;
		num16 *= (double)innerSize;
		num7 = GameMath.Clamp(num7, num3, num4) * (float)innerSize - (float)pad;
		num8 = GameMath.Clamp(num8, num3, num4) * (float)innerSize + (float)pad;
		num9 = GameMath.Clamp(num9, num3, num4) * (float)innerSize - (float)pad;
		num10 = GameMath.Clamp(num10, num3, num4) * (float)innerSize + (float)pad;
		int num17 = (fl.Climate >> 8) & 0xFF;
		int num18 = (fl.Climate >> 16) & 0xFF;
		for (int i = (int)num7; (float)i < num8; i++)
		{
			for (int j = (int)num9; (float)j < num10; j++)
			{
				double num19 = Math.Pow((double)i - num15, 2.0) + Math.Pow((double)j - num16, 2.0);
				if (num19 < num11)
				{
					int num20 = i + pad;
					int num21 = j + pad;
					if (num20 >= 0 && num20 < climateMap.Size && num21 >= 0 && num21 < climateMap.Size)
					{
						int num22 = climateMap.GetInt(num20, num21);
						int num23 = num22 & 0xFF;
						int num24 = (num22 >> 8) & 0xFF;
						int num25 = (num22 >> 16) & 0xFF;
						double num26 = Math.Sqrt(num19);
						double num27 = Math.Max(0.0, num26 - num12);
						double t = Math.Min(1.0, num27 / num12);
						int num28 = (int)GameMath.Lerp(num18, num25, t);
						int num29 = (int)GameMath.Lerp(num17, num24, t);
						int value = (num28 << 16) + (num29 << 8) + num23;
						climateMap.SetInt(num20, num21, value);
					}
				}
			}
		}
	}

	private void ForceLandform(IntDataMap2D landformMap, int regionX, int regionZ, int pad, int regionsize, ForceLandform fl)
	{
		int innerSize = landformMap.InnerSize;
		float num = 80f;
		float num2 = num / (float)regionsize * (float)innerSize;
		float num3 = (float)pad / (float)noiseSizeLandform + num / (float)regionsize;
		float num4 = 0f - num3;
		float num5 = 1f + num3;
		int radius = fl.Radius;
		float num6 = (float)(fl.CenterPos.X - radius) / (float)regionsize - (float)regionX;
		float num7 = (float)(fl.CenterPos.X + radius) / (float)regionsize - (float)regionX;
		float num8 = (float)(fl.CenterPos.Z - radius) / (float)regionsize - (float)regionZ;
		float num9 = (float)(fl.CenterPos.Z + radius) / (float)regionsize - (float)regionZ;
		if (!(num7 >= num4) || !(num6 <= num5) || !(num9 >= num4) || !(num8 <= num5))
		{
			return;
		}
		num6 = GameMath.Clamp(num6, num4, num5) * (float)innerSize - (float)pad;
		num7 = GameMath.Clamp(num7, num4, num5) * (float)innerSize + (float)pad;
		num8 = GameMath.Clamp(num8, num4, num5) * (float)innerSize - (float)pad;
		num9 = GameMath.Clamp(num9, num4, num5) * (float)innerSize + (float)pad;
		double num10 = Math.Pow((double)radius / (double)regionsize * (double)innerSize, 2.0);
		double num11 = (double)fl.CenterPos.X / (double)regionsize;
		double num12 = (double)fl.CenterPos.Z / (double)regionsize;
		double num13 = num11 - (double)regionX;
		double num14 = num12 - (double)regionZ;
		num13 *= (double)innerSize;
		num14 *= (double)innerSize;
		for (int i = (int)num6; (float)i < num7; i++)
		{
			for (int j = (int)num8; (float)j < num9; j++)
			{
				if (Math.Pow((double)i - num13, 2.0) + Math.Pow((double)j - num14, 2.0) < num10)
				{
					double x = i + regionX * innerSize;
					double y = j + regionZ * innerSize;
					int num15 = (int)((double)num2 * noisegenX.Noise(x, y));
					int num16 = (int)((double)num2 * noisegenZ.Noise(x, y));
					int num17 = i + num15 + pad;
					int num18 = j + num16 + pad;
					if (num17 >= 0 && num17 < landformMap.Size && num18 >= 0 && num18 < landformMap.Size)
					{
						landformMap.SetInt(num17, num18, fl.landFormIndex);
					}
				}
			}
		}
	}

	public static MapLayerBase GetDebugWindMap(long seed)
	{
		WatershedsMapLayerDebugWind watershedsMapLayerDebugWind = new WatershedsMapLayerDebugWind(seed + 1);
		using (DebugDrawLock.EnterScope())
		{
			watershedsMapLayerDebugWind.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, "Wind 1 - Wind");
			return watershedsMapLayerDebugWind;
		}
	}

	public static MapLayerBase GetClimateMapGen(long seed, NoiseClimate climateNoise)
	{
		if (ClimateMapCompatibility.UseBasegameClimateLayer)
		{
			using (DebugDrawLock.EnterScope())
			{
				return GenMaps.GetClimateMapGen(seed, climateNoise);
			}
		}
		MapLayerBase mapLayerBase = new WatershedsMapLayerClimate(seed + 1, climateNoise);
		using (DebugDrawLock.EnterScope())
		{
			mapLayerBase.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, "Climate 1 - Noise");
		}
		mapLayerBase = new MapLayerPerlinWobble(seed + 2, mapLayerBase, 6, 0.7f, TerraGenConfig.climateMapWobbleScale, (float)TerraGenConfig.climateMapWobbleScale * 0.15f);
		using (DebugDrawLock.EnterScope())
		{
			mapLayerBase.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, "Climate 2 - Perlin Wobble");
			return mapLayerBase;
		}
	}

	public static MapLayerBase GetOreMap(long seed, NoiseOre oreNoise, float scaleMul, float contrast, float sub)
	{
		MapLayerBase mapLayerBase = new WatershedsMapLayerOre(seed + 1, oreNoise, scaleMul, contrast, sub);
		using (DebugDrawLock.EnterScope())
		{
			mapLayerBase.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, 512, "Ore 1 - Noise");
		}
		mapLayerBase = new MapLayerPerlinWobble(seed + 2, mapLayerBase, 5, 0.85f, TerraGenConfig.oreMapWobbleScale, (float)TerraGenConfig.oreMapWobbleScale * 0.15f);
		using (DebugDrawLock.EnterScope())
		{
			mapLayerBase.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, 512, "Ore 1 - Perlin Wobble");
			return mapLayerBase;
		}
	}

	public static MapLayerBase GetDepositVerticalDistort(long seed)
	{
		double[] thresholds = new double[4] { 0.1, 0.1, 0.1, 0.1 };
		MapLayerPerlin mapLayerPerlin = new MapLayerPerlin(seed + 1, 4, 0.8f, 25 * TerraGenConfig.depositVerticalDistortScale, 40, thresholds);
		using (DebugDrawLock.EnterScope())
		{
			mapLayerPerlin.DebugDrawBitmap(DebugDrawMode.RGB, 0, 0, "Vertical Distort");
			return mapLayerPerlin;
		}
	}

	public static MapLayerBase GetForestMapGen(long seed, int scale)
	{
		return new MapLayerWobbledForest(seed + 1, 3, 0.9f, scale, 600f, -100);
	}

	public static MapLayerBase GetGeoUpheavelMapGen(long seed, int scale)
	{
		MapLayerPerlinUpheavel parent = new MapLayerPerlinUpheavel(seed, UpheavelCommonness, scale, 600f, -300);
		return new WatershedsMapLayerBlur(0L, parent, 3);
	}

	public static MapLayerBase GetCoastalMapGen(long seed, float landcover, int oceanMapScale, float oceanScaleMul, List<XZ> requireLandAt, bool requiresSpawnOffset, int blurRadius)
	{
		MapLayerBase oceanMapGen = GenMaps.GetOceanMapGen(seed, landcover, oceanMapScale, oceanScaleMul, requireLandAt, requiresSpawnOffset);
		int range = ((blurRadius % 2 == 0) ? (blurRadius + 1) : blurRadius);
		return new WatershedsMapLayerBlur(0L, oceanMapGen, range);
	}

	public static MapLayerBase GetBeachMapGen(long seed, int scale)
	{
		MapLayerPerlin parent = new MapLayerPerlin(seed + 1, 6, 0.9f, scale / 3, 255, new double[6] { 0.20000000298023224, 0.20000000298023224, 0.20000000298023224, 0.20000000298023224, 0.20000000298023224, 0.20000000298023224 });
		return new MapLayerPerlinWobble(seed + 986876, parent, 4, 0.9f, scale / 2);
	}

	public static MapLayerBase GetGeologicProvinceMapGen(long seed, ICoreServerAPI api)
	{
		WatershedsMapLayerGeoProvince watershedsMapLayerGeoProvince = new WatershedsMapLayerGeoProvince(seed + 5, api);
		using (DebugDrawLock.EnterScope())
		{
			watershedsMapLayerGeoProvince.DebugDrawBitmap(DebugDrawMode.ProvinceRGB, 0, 0, "Geologic Province 1 - WobbleProvinces");
			return watershedsMapLayerGeoProvince;
		}
	}
}
