using System;
using System.Reflection;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.Config;
using Watersheds.WorldGen.Terrain;

namespace Watersheds.WorldGen.GenMapsReplacement;

public class WatershedsNoiseLandforms : NoiseBase
{
	private static readonly object _loadLock = new object();

	[ThreadStatic]
	private static double[] _weightTemp;

	private readonly long _mapGenSeed;

	public float scale;

	public static LandformsWorldProperty Landforms { get; set; }

	public WatershedsNoiseLandforms(long seed, ICoreServerAPI api, float scale)
		: base(seed)
	{
		_mapGenSeed = PositionalLcgRng.DeriveMapGenSeed(seed);
		LoadLandforms(api);
		this.scale = scale;
	}

	public static void LoadLandforms(ICoreServerAPI api)
	{
		lock (_loadLock)
		{
			Landforms = api.Assets.Get("worldgen/landforms.json").ToObject<LandformsWorldProperty>();
			Type type = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
			if (type != null)
			{
				type.GetField("landforms", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, Landforms);
			}
			int num = 0;
			for (int i = 0; i < Landforms.Variants.Length; i++)
			{
				LandformVariant landformVariant = Landforms.Variants[i];
				landformVariant.index = i;
				landformVariant.Init(api.WorldManager, i);
				if (landformVariant.Mutations != null)
				{
					num += landformVariant.Mutations.Length;
				}
			}
			Landforms.LandFormsByIndex = new LandformVariant[num + Landforms.Variants.Length];
			for (int j = 0; j < Landforms.Variants.Length; j++)
			{
				Landforms.LandFormsByIndex[j] = Landforms.Variants[j];
			}
			int num2 = Landforms.Variants.Length;
			for (int k = 0; k < Landforms.Variants.Length; k++)
			{
				LandformVariant landformVariant2 = Landforms.Variants[k];
				if (landformVariant2.Mutations == null)
				{
					continue;
				}
				for (int l = 0; l < landformVariant2.Mutations.Length; l++)
				{
					LandformVariant landformVariant3 = landformVariant2.Mutations[l];
					LandformVariant landformVariant4 = landformVariant3;
					if (landformVariant4.TerrainOctaves == null)
					{
						landformVariant4.TerrainOctaves = landformVariant2.TerrainOctaves;
					}
					landformVariant4 = landformVariant3;
					if (landformVariant4.TerrainOctaveThresholds == null)
					{
						landformVariant4.TerrainOctaveThresholds = landformVariant2.TerrainOctaveThresholds;
					}
					landformVariant4 = landformVariant3;
					if (landformVariant4.TerrainYKeyPositions == null)
					{
						landformVariant4.TerrainYKeyPositions = landformVariant2.TerrainYKeyPositions;
					}
					landformVariant4 = landformVariant3;
					if (landformVariant4.TerrainYKeyThresholds == null)
					{
						landformVariant4.TerrainYKeyThresholds = landformVariant2.TerrainYKeyThresholds;
					}
					Landforms.LandFormsByIndex[num2] = landformVariant3;
					landformVariant3.Init(api.WorldManager, num2);
					num2++;
				}
			}
			Type type2 = typeof(GenMaps).Assembly.GetType("Vintagestory.ServerMods.NoiseLandforms");
			if (type2 != null && type2.GetField("landforms", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) is LandformsWorldProperty landformsWorldProperty)
			{
				landformsWorldProperty.LandFormsByIndex = Landforms.LandFormsByIndex;
			}
			if (WatershedsConfigAccess.InstanceOrNull != null)
			{
				TerrainGenerationLib.BuildLandformIndexSets(Landforms);
			}
		}
	}

	public int GetLandformIndexAt(int unscaledXpos, int unscaledZpos, int temp, int rain)
	{
		float num = (float)unscaledXpos / scale;
		int num2 = (int)((float)unscaledZpos / scale);
		int xpos = (int)num;
		int zpos = num2;
		int parentLandformIndexAt = GetParentLandformIndexAt(xpos, zpos, temp, rain);
		LandformVariant[] mutations = Landforms.Variants[parentLandformIndexAt].Mutations;
		if (mutations != null && mutations.Length != 0)
		{
			long num3 = PositionalLcgRng.ThreadLocalPositionSeed(_mapGenSeed, unscaledXpos / 2, unscaledZpos / 2);
			float num4 = (float)PositionalLcgRng.ThreadLocalNextInt(ref num3, _mapGenSeed, 101) / 100f;
			for (int i = 0; i < mutations.Length; i++)
			{
				LandformVariant landformVariant = mutations[i];
				if (landformVariant.UseClimateMap)
				{
					bool flag = rain - GameMath.Clamp(rain, landformVariant.MinRain, landformVariant.MaxRain) != 0;
					double num5 = (float)temp - GameMath.Clamp(temp, landformVariant.MinTemp, landformVariant.MaxTemp);
					if (flag || num5 != 0.0)
					{
						continue;
					}
				}
				num4 -= mutations[i].Chance;
				if (num4 <= 0f)
				{
					return mutations[i].index;
				}
			}
		}
		return parentLandformIndexAt;
	}

	public int GetParentLandformIndexAt(int xpos, int zpos, int temp, int rain)
	{
		long num = PositionalLcgRng.ThreadLocalPositionSeed(_mapGenSeed, xpos, zpos);
		int num2 = Landforms.Variants.Length;
		if (_weightTemp == null || _weightTemp.Length < num2)
		{
			_weightTemp = new double[num2];
		}
		double num3 = 0.0;
		for (int i = 0; i < num2; i++)
		{
			double num4 = Landforms.Variants[i].Weight;
			if (Landforms.Variants[i].UseClimateMap)
			{
				bool flag = rain - GameMath.Clamp(rain, Landforms.Variants[i].MinRain, Landforms.Variants[i].MaxRain) != 0;
				double num5 = (float)temp - GameMath.Clamp(temp, Landforms.Variants[i].MinTemp, Landforms.Variants[i].MaxTemp);
				if (flag || num5 != 0.0)
				{
					num4 = 0.0;
				}
			}
			_weightTemp[i] = num4;
			num3 += num4;
		}
		double num6 = num3 * (double)PositionalLcgRng.ThreadLocalNextInt(ref num, _mapGenSeed, 10000) / 10000.0;
		for (int i = 0; i < num2; i++)
		{
			num6 -= _weightTemp[i];
			if (num6 <= 0.0)
			{
				return Landforms.Variants[i].index;
			}
		}
		return Landforms.Variants[^1].index;
	}
}
