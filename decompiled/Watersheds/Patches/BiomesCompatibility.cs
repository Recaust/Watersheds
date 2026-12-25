using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Util;

namespace Watersheds.Patches;

public static class BiomesCompatibility
{
	private const string BiomeDataChunkKey = "biomes:biomedata";

	private const int AllRealmsMask = 65535;

	private const string EntityRealmAttribute = "biorealm";

	private static readonly Dictionary<string, int> _realmIndexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, int> _blockPatchRealmMasks = new Dictionary<string, int>();

	private static MethodInfo _getBiomeDataModdata;

	private static object _defaultBiomeData;

	private static FieldInfo _biomeDataValueField;

	private static PropertyInfo _bitVectorDataProp;

	public static bool IsActive { get; private set; }

	public static bool Initialize(ICoreAPI api)
	{
		Type type = AccessTools.TypeByName("Biomes.Api.BiomeData");
		Type type2 = AccessTools.TypeByName("Biomes.Api.ExternalRegistry");
		if (type == null || type2 == null)
		{
			return false;
		}
		try
		{
			if (!CacheRealmIndexes(type2) || !CacheBiomeDataReaders(type))
			{
				Reset();
				return false;
			}
		}
		catch
		{
			Reset();
			return false;
		}
		IsActive = true;
		CacheBlockPatchRealms(api);
		return true;
	}

	private static bool CacheRealmIndexes(Type externalRegistryType)
	{
		if (!(AccessTools.Property(externalRegistryType, "RealmIndexes")?.GetValue(null) is IEnumerable enumerable))
		{
			return false;
		}
		foreach (object item in enumerable)
		{
			Type type = item.GetType();
			if (type.GetProperty("Key")?.GetValue(item) is string key && type.GetProperty("Value")?.GetValue(item) is int value)
			{
				_realmIndexes[key] = value;
			}
		}
		return _realmIndexes.Count > 0;
	}

	private static bool CacheBiomeDataReaders(Type biomeDataType)
	{
		_defaultBiomeData = Activator.CreateInstance(biomeDataType, 0);
		_biomeDataValueField = AccessTools.Field(biomeDataType, "Value");
		if (_biomeDataValueField == null)
		{
			return false;
		}
		_bitVectorDataProp = AccessTools.Property(_biomeDataValueField.FieldType, "Data");
		if (_bitVectorDataProp == null)
		{
			return false;
		}
		MethodInfo methodInfo = FindGetModdataWithDefault();
		if (methodInfo == null)
		{
			return false;
		}
		_getBiomeDataModdata = methodInfo.MakeGenericMethod(biomeDataType);
		return _defaultBiomeData != null;
	}

	private static void CacheBlockPatchRealms(ICoreAPI api)
	{
		try
		{
			Type type = AccessTools.TypeByName("Biomes.BiomesModSystem");
			Type type2 = AccessTools.TypeByName("Biomes.ConfigItem");
			if (type == null || type2 == null)
			{
				return;
			}
			object obj = null;
			foreach (ModSystem system in api.ModLoader.Systems)
			{
				if (system.GetType() == type)
				{
					obj = system;
					break;
				}
			}
			if (obj == null)
			{
				return;
			}
			object obj2 = AccessTools.Field(type, "Config")?.GetValue(obj);
			if (obj2 == null || !(AccessTools.Field(obj2.GetType(), "BlockPatches")?.GetValue(obj2) is IDictionary dictionary))
			{
				return;
			}
			FieldInfo fieldInfo = AccessTools.Field(type2, "biorealm");
			if (fieldInfo == null)
			{
				return;
			}
			foreach (DictionaryEntry item in dictionary)
			{
				if (item.Key is string key && fieldInfo.GetValue(item.Value) is IEnumerable<string> realmNames)
				{
					_blockPatchRealmMasks[key] = ResolveRealmMask(realmNames);
				}
			}
		}
		catch
		{
			_blockPatchRealmMasks.Clear();
		}
	}

	private static MethodInfo FindGetModdataWithDefault()
	{
		MethodInfo[] methods = typeof(IMapChunk).GetMethods();
		foreach (MethodInfo methodInfo in methods)
		{
			if (!(methodInfo.Name != "GetModdata") && methodInfo.IsGenericMethodDefinition)
			{
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length == 2 && parameters[0].ParameterType == typeof(string))
				{
					return methodInfo;
				}
			}
		}
		return null;
	}

	private static int ResolveRealmMask(IEnumerable<string> realmNames)
	{
		if (!IsActive || realmNames == null)
		{
			return 0;
		}
		int num = 0;
		foreach (string realmName in realmNames)
		{
			if (!string.IsNullOrWhiteSpace(realmName) && _realmIndexes.TryGetValue(realmName.Trim(), out var value))
			{
				num |= 1 << value;
			}
		}
		return num;
	}

	public static int GetChunkRealmMask(IMapChunk mapChunk)
	{
		if (!IsActive || mapChunk == null)
		{
			return 0;
		}
		try
		{
			object obj = _getBiomeDataModdata.Invoke(mapChunk, new object[2] { "biomes:biomedata", _defaultBiomeData });
			if (obj == null)
			{
				return 0;
			}
			object value = _biomeDataValueField.GetValue(obj);
			int num = (int)_bitVectorDataProp.GetValue(value);
			return num & 0xFFFF;
		}
		catch
		{
			return 0;
		}
	}

	public static int GetBlockRealmMask(string blockCode)
	{
		if (!IsActive || string.IsNullOrEmpty(blockCode) || _blockPatchRealmMasks.Count == 0)
		{
			return 0;
		}
		foreach (KeyValuePair<string, int> blockPatchRealmMask in _blockPatchRealmMasks)
		{
			if (WildcardUtil.Match(blockPatchRealmMask.Key, blockCode))
			{
				return blockPatchRealmMask.Value;
			}
		}
		return 0;
	}

	public static int GetEntityRealmMask(EntityProperties type)
	{
		if (!IsActive || type?.Attributes == null)
		{
			return 0;
		}
		JsonObject jsonObject = type.Attributes["biorealm"];
		if (jsonObject == null || !jsonObject.Exists)
		{
			return 0;
		}
		return ResolveRealmMask(jsonObject.AsArray<string>());
	}

	public static bool IsRealmAllowed(int chunkRealmMask, int allowedRealmMask)
	{
		if (!IsActive || allowedRealmMask == 0 || chunkRealmMask == 0)
		{
			return true;
		}
		return (chunkRealmMask & allowedRealmMask) != 0;
	}

	public static void Reset()
	{
		IsActive = false;
		_realmIndexes.Clear();
		_blockPatchRealmMasks.Clear();
		_getBiomeDataModdata = null;
		_defaultBiomeData = null;
		_biomeDataValueField = null;
		_bitVectorDataProp = null;
	}
}
