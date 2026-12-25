using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using Vintagestory.Server;
using Vintagestory.ServerMods;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.Terrain;

public static class StoryStructureCoastalOverride
{
	private readonly struct StructureCoastalInfluence
	{
		public readonly int CenterX;

		public readonly int CenterZ;

		public readonly float InnerRadiusSq;

		public readonly float OuterRadiusSq;

		public readonly float InnerRadius;

		public readonly float FadeRadius;

		public readonly float TargetCoastalOpacity;

		public StructureCoastalInfluence(int centerX, int centerZ, int halfSizeX, int halfSizeZ, int fadeRadius, float targetCoastalOpacity)
		{
			CenterX = centerX;
			CenterZ = centerZ;
			InnerRadius = MathF.Sqrt(halfSizeX * halfSizeX + halfSizeZ * halfSizeZ);
			float num = InnerRadius + (float)fadeRadius;
			InnerRadiusSq = InnerRadius * InnerRadius;
			OuterRadiusSq = num * num;
			FadeRadius = fadeRadius;
			TargetCoastalOpacity = targetCoastalOpacity;
		}
	}

	private static StructureCoastalInfluence[] _influences = Array.Empty<StructureCoastalInfluence>();

	private static volatile bool _initialized;

	private static readonly object _initLock = new object();

	public static void EnsureInitialized(ICoreServerAPI api)
	{
		if (_initialized)
		{
			return;
		}
		lock (_initLock)
		{
			if (!_initialized)
			{
				Initialize(api);
				_initialized = true;
			}
		}
	}

	public static void Reset()
	{
		_influences = Array.Empty<StructureCoastalInfluence>();
		_initialized = false;
	}

	private static void Initialize(ICoreServerAPI api)
	{
		if (!WatershedsConfigAccess.COASTAL_EROSION_SLOPE_ENABLED)
		{
			return;
		}
		GenStoryStructures modSystem = api.ModLoader.GetModSystem<GenStoryStructures>();
		if (modSystem?.Structures == null || modSystem.scfg?.Structures == null)
		{
			return;
		}
		int sTORY_STRUCTURE_COASTAL_SAMPLE_DISTANCE = WatershedsConfigAccess.STORY_STRUCTURE_COASTAL_SAMPLE_DISTANCE;
		int sTORY_STRUCTURE_COASTAL_FADE_RADIUS = WatershedsConfigAccess.STORY_STRUCTURE_COASTAL_FADE_RADIUS;
		int regionSize = api.WorldManager.RegionSize;
		List<StructureCoastalInfluence> list = new List<StructureCoastalInfluence>();
		foreach (KeyValuePair<string, StoryStructureLocation> structure in modSystem.Structures)
		{
			StoryStructureLocation value = structure.Value;
			if (value?.CenterPos == null)
			{
				continue;
			}
			int x = value.CenterPos.X;
			int z = value.CenterPos.Z;
			if (x == 0 && z == 0)
			{
				continue;
			}
			int num;
			int halfSizeZ;
			if (value.Location != null)
			{
				num = (value.Location.X2 - value.Location.X1) / 2;
				halfSizeZ = (value.Location.Z2 - value.Location.Z1) / 2;
			}
			else
			{
				num = ((value.LandformRadius <= 0) ? 16 : value.LandformRadius);
				halfSizeZ = num;
			}
			float num2 = SampleCoastalOpacityAtWorldPos(x, z, regionSize);
			float num3 = num2;
			int[][] array = new int[8][]
			{
				new int[2] { 0, -1 },
				new int[2] { 1, -1 },
				new int[2] { 1, 0 },
				new int[2] { 1, 1 },
				new int[2] { 0, 1 },
				new int[2] { -1, 1 },
				new int[2] { -1, 0 },
				new int[2] { -1, -1 }
			};
			int[][] array2 = array;
			foreach (int[] array3 in array2)
			{
				int worldX = x + array3[0] * sTORY_STRUCTURE_COASTAL_SAMPLE_DISTANCE;
				int worldZ = z + array3[1] * sTORY_STRUCTURE_COASTAL_SAMPLE_DISTANCE;
				float num4 = SampleCoastalOpacityAtWorldPos(worldX, worldZ, regionSize);
				if (num4 > num3)
				{
					num3 = num4;
				}
			}
			if (!(num3 <= num2 + 0.01f))
			{
				list.Add(new StructureCoastalInfluence(x, z, num, halfSizeZ, sTORY_STRUCTURE_COASTAL_FADE_RADIUS, num3));
			}
		}
		_influences = list.ToArray();
	}

	private static float SampleCoastalOpacityAtWorldPos(int worldX, int worldZ, int regionSize)
	{
		SmallChunkMapCoordinate smallChunkMapCoordinate = Mapping.WorldToMapChunkCoordinate(worldX, worldZ);
		int chunkRegionSizeInChunks = MagicNum.ChunkRegionSizeInChunks;
		MapCoordinate regionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X / chunkRegionSizeInChunks, smallChunkMapCoordinate.Z / chunkRegionSizeInChunks);
		MapCoordinate chunkInRegionCoordinate = new MapCoordinate(smallChunkMapCoordinate.X % chunkRegionSizeInChunks, smallChunkMapCoordinate.Z % chunkRegionSizeInChunks);
		int cOASTAL_EROSION_SLOPE_BLUR_RADIUS = WatershedsConfigAccess.COASTAL_EROSION_SLOPE_BLUR_RADIUS;
		IntDataMap2D regionMap = Mapping.ThreadSafeRegionCache.GetRegionMap(regionCoordinate, regionSize, cOASTAL_EROSION_SLOPE_BLUR_RADIUS, TerraGenConfig.oceanMapScale, WatershedsMod.Instance.CoastalGenerator, "coastal");
		Mapping.RegionMapCorners regionMapCorners = new Mapping.RegionMapCorners(regionMap, chunkRegionSizeInChunks, chunkInRegionCoordinate);
		int num = worldX - smallChunkMapCoordinate.X * 32;
		int num2 = worldZ - smallChunkMapCoordinate.Z * 32;
		float num3 = 1f / 32f;
		float num4 = GameMath.BiLerp(regionMapCorners.UpLeft, regionMapCorners.UpRight, regionMapCorners.BotLeft, regionMapCorners.BotRight, (float)num * num3, (float)num2 * num3);
		return num4 / 255f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float GetOverriddenCoastalOpacity(int worldX, int worldZ, float actualCoastalOpacity)
	{
		StructureCoastalInfluence[] influences = _influences;
		if (influences.Length == 0)
		{
			return actualCoastalOpacity;
		}
		for (int i = 0; i < influences.Length; i++)
		{
			ref StructureCoastalInfluence reference = ref influences[i];
			int num = worldX - reference.CenterX;
			int num2 = worldZ - reference.CenterZ;
			float num3 = num * num + num2 * num2;
			if (!(num3 > reference.OuterRadiusSq))
			{
				if (num3 <= reference.InnerRadiusSq)
				{
					return reference.TargetCoastalOpacity;
				}
				float num4 = MathF.Sqrt(num3);
				float num5 = (num4 - reference.InnerRadius) / reference.FadeRadius;
				num5 = num5 * num5 * (3f - 2f * num5);
				return GameMath.Lerp(reference.TargetCoastalOpacity, actualCoastalOpacity, num5);
			}
		}
		return actualCoastalOpacity;
	}
}
