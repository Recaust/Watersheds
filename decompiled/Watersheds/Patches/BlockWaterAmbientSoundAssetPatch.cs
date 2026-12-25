using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;
using Watersheds.Config;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(SystemClientTickingBlocks), "CommitScan")]
public static class BlockWaterAmbientSoundAssetPatch
{
	private const float MaxStreamWaterDampening = 0.75f;

	private const float WaterfallOnStreamVolumeMultiplier = 3f;

	[HarmonyPrefix]
	public static void Prefix(SystemClientTickingBlocks __instance, Dictionary<FastVec3i, Dictionary<AssetLocation, AmbientSound>> ___currentAmbientSoundsBySection, ClientMain ___game)
	{
		if (WatershedsConfigAccess.InstanceOrNull == null)
		{
			return;
		}
		try
		{
			ModifyAmbientSounds(___currentAmbientSoundsBySection, ___game);
		}
		catch
		{
		}
	}

	private static void ModifyAmbientSounds(Dictionary<FastVec3i, Dictionary<AssetLocation, AmbientSound>> currentAmbientSoundsBySection, ClientMain game)
	{
		IBlockAccessor blockAccessor = game.BlockAccessor;
		int seaLevel = game.SeaLevel;
		float streamSoundDampening = WeatherSimulationSound.roomVolumePitchLoss * 0.75f;
		foreach (KeyValuePair<FastVec3i, Dictionary<AssetLocation, AmbientSound>> item in currentAmbientSoundsBySection)
		{
			Dictionary<AssetLocation, AmbientSound> value = item.Value;
			List<(AssetLocation, AmbientSound)> list = new List<(AssetLocation, AmbientSound)>();
			foreach (KeyValuePair<AssetLocation, AmbientSound> item2 in value)
			{
				AmbientSound value2 = item2.Value;
				AssetLocation key = item2.Key;
				bool flag = (object)key != null && key.Path?.Contains("waterwaves") == true;
				AssetLocation key2 = item2.Key;
				bool flag2 = (object)key2 != null && key2.Path?.Contains("waterfall") == true;
				if (!flag && !flag2)
				{
					continue;
				}
				int minStreamY = (flag ? (seaLevel + 1) : int.MinValue);
				if (CoversAStreamWaterBlock(value2, blockAccessor, minStreamY))
				{
					if (flag)
					{
						list.Add((item2.Key, value2));
					}
					else
					{
						BoostWaterfallOnStreamVolume(value2, streamSoundDampening);
					}
				}
			}
			foreach (var (oldKey, sound) in list)
			{
				RetargetWaterSoundToStreamSound(value, oldKey, sound, streamSoundDampening);
			}
		}
	}

	private static bool CoversAStreamWaterBlock(AmbientSound ambientSound, IBlockAccessor blockAccessor, int minStreamY)
	{
		foreach (Cuboidi boundingBox in ambientSound.BoundingBoxes)
		{
			for (int i = boundingBox.X1; i <= boundingBox.X2; i++)
			{
				for (int j = Math.Max(boundingBox.Y1, minStreamY); j <= boundingBox.Y2; j++)
				{
					for (int k = boundingBox.Z1; k <= boundingBox.Z2; k++)
					{
						if (StreamWaterCache.TryGet(blockAccessor, i, j, k, out var _, out var _))
						{
							return true;
						}
					}
				}
			}
		}
		return false;
	}

	private static void BoostWaterfallOnStreamVolume(AmbientSound waterfallSound, float streamSoundDampening)
	{
		float num = Math.Min(3f, waterfallSound.VolumeMul * 3f);
		waterfallSound.VolumeMul = num * (1f - streamSoundDampening);
	}

	private static void RetargetWaterSoundToStreamSound(Dictionary<AssetLocation, AmbientSound> sectionSounds, AssetLocation oldKey, AmbientSound sound, float streamSoundDampening)
	{
		sectionSounds.Remove(oldKey);
		AssetLocation assetLocation = (WatershedsConfigAccess.STREAM_SOUND_USE_CUSTOM_SOUND ? new AssetLocation("watersheds:sounds/350482__miguelpascucci__medium-river-1") : new AssetLocation("sounds/environment/creek"));
		float volumeMul = (sound.VolumeMul = WatershedsConfigAccess.STREAM_SOUND_MAX_VOLUME * (1f - streamSoundDampening));
		sound.Ratio = 10f;
		if (sectionSounds.TryGetValue(assetLocation, out var value))
		{
			value.BoundingBoxes.AddRange(sound.BoundingBoxes);
			value.QuantityNearbyBlocks += sound.QuantityNearbyBlocks;
			value.VolumeMul = volumeMul;
		}
		else
		{
			sound.AssetLoc = assetLocation;
			sectionSounds[assetLocation] = sound;
		}
	}
}
