using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using Vintagestory.ServerMods;

namespace Watersheds.WorldGen;

public static class StoryStructureStreamExclusion
{
	private readonly struct ExclusionZone(int centerX, int centerZ, int radius)
	{
		public readonly int MinChunkX = (centerX - radius) / 32;

		public readonly int MaxChunkX = (centerX + radius) / 32;

		public readonly int MinChunkZ = (centerZ - radius) / 32;

		public readonly int MaxChunkZ = (centerZ + radius) / 32;

		public readonly int MinLargeChunkX = (centerX - radius) / 64;

		public readonly int MaxLargeChunkX = (centerX + radius) / 64;

		public readonly int MinLargeChunkZ = (centerZ - radius) / 64;

		public readonly int MaxLargeChunkZ = (centerZ + radius) / 64;
	}

	private static ExclusionZone[] _zones = Array.Empty<ExclusionZone>();

	private static volatile bool _initialized;

	private static readonly Lock _initLock = new Lock();

	public static void EnsureInitialized(ICoreServerAPI api)
	{
		if (_initialized)
		{
			return;
		}
		using (_initLock.EnterScope())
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
		_zones = Array.Empty<ExclusionZone>();
		_initialized = false;
	}

	private static void Initialize(ICoreServerAPI api)
	{
		GenStoryStructures modSystem = api.ModLoader.GetModSystem<GenStoryStructures>();
		if (modSystem?.Structures == null)
		{
			return;
		}
		List<ExclusionZone> list = new List<ExclusionZone>();
		foreach (KeyValuePair<string, StoryStructureLocation> structure in modSystem.Structures)
		{
			StoryStructureLocation value = structure.Value;
			if (value?.CenterPos == null)
			{
				continue;
			}
			int x = value.CenterPos.X;
			int z = value.CenterPos.Z;
			if (x != 0 || z != 0)
			{
				int num = Math.Max(value.GenerationRadius, value.LandformRadius);
				if (num <= 0 && value.Location != null)
				{
					int val = (value.Location.X2 - value.Location.X1) / 2;
					int val2 = (value.Location.Z2 - value.Location.Z1) / 2;
					num = Math.Max(val, val2);
				}
				if (num > 0)
				{
					list.Add(new ExclusionZone(x, z, num));
				}
			}
		}
		_zones = list.ToArray();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsExcluded(int chunkX, int chunkZ, ChunkScale scale)
	{
		ExclusionZone[] zones = _zones;
		if (zones.Length == 0)
		{
			return false;
		}
		switch (scale)
		{
		case ChunkScale.Small:
		{
			for (int j = 0; j < zones.Length; j++)
			{
				ref ExclusionZone reference2 = ref zones[j];
				if (chunkX >= reference2.MinChunkX && chunkX <= reference2.MaxChunkX && chunkZ >= reference2.MinChunkZ && chunkZ <= reference2.MaxChunkZ)
				{
					return true;
				}
			}
			break;
		}
		case ChunkScale.Massive:
		{
			int num = chunkX * 2;
			int num2 = num + 1;
			int num3 = chunkZ * 2;
			int num4 = num3 + 1;
			for (int k = 0; k < zones.Length; k++)
			{
				ref ExclusionZone reference3 = ref zones[k];
				if (num2 >= reference3.MinLargeChunkX && num <= reference3.MaxLargeChunkX && num4 >= reference3.MinLargeChunkZ && num3 <= reference3.MaxLargeChunkZ)
				{
					return true;
				}
			}
			break;
		}
		default:
		{
			for (int i = 0; i < zones.Length; i++)
			{
				ref ExclusionZone reference = ref zones[i];
				if (chunkX >= reference.MinLargeChunkX && chunkX <= reference.MaxLargeChunkX && chunkZ >= reference.MinLargeChunkZ && chunkZ <= reference.MaxLargeChunkZ)
				{
					return true;
				}
			}
			break;
		}
		}
		return false;
	}
}
