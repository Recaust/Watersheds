using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyConstructorGuard
{
	private static Type _mapLayerType;

	private static FieldInfo _noiseLandformsField;

	private static readonly object _constructorLock = new object();

	[ThreadStatic]
	private static Stack<object> _savedConstructorStack;

	public static void Reset()
	{
		_noiseLandformsField?.SetValue(null, null);
	}

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyLoaded)
		{
			return false;
		}
		_mapLayerType = AccessTools.TypeByName("TerraPrety.LandformHeights.MapLayerLandformsSmooth");
		if (_mapLayerType == null)
		{
			return false;
		}
		_noiseLandformsField = AccessTools.Field(_mapLayerType, "noiseLandforms");
		return _noiseLandformsField != null;
	}

	private static MethodBase TargetMethod()
	{
		List<ConstructorInfo> declaredConstructors = AccessTools.GetDeclaredConstructors(_mapLayerType);
		foreach (ConstructorInfo item in declaredConstructors)
		{
			ParameterInfo[] parameters = item.GetParameters();
			if (parameters.Length == 5 && parameters[0].ParameterType == typeof(long) && parameters[1].ParameterType == typeof(NoiseClimate))
			{
				return item;
			}
		}
		return null;
	}

	private static void Prefix()
	{
		Monitor.Enter(_constructorLock);
		if (_savedConstructorStack == null)
		{
			_savedConstructorStack = new Stack<object>();
		}
		object value = _noiseLandformsField.GetValue(null);
		_savedConstructorStack.Push(value);
	}

	private static void Postfix()
	{
		try
		{
			object value = _noiseLandformsField.GetValue(null);
			object obj = _savedConstructorStack.Pop();
			if (value != null && value != obj)
			{
				TerraPretyThreadSafeState.ThreadLocalNoiseLandforms = value;
				if (TerraPretyThreadSafeState.SharedNoiseLandforms == null)
				{
					TerraPretyThreadSafeState.SharedNoiseLandforms = value;
				}
			}
			if (obj != null)
			{
				_noiseLandformsField.SetValue(null, obj);
			}
		}
		finally
		{
			Monitor.Exit(_constructorLock);
		}
	}
}
