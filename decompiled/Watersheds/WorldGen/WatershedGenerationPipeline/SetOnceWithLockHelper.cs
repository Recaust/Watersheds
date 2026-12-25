using System;
using System.Runtime.CompilerServices;

namespace Watersheds.WorldGen.WatershedGenerationPipeline;

public static class SetOnceWithLockHelper
{
	private static readonly ConditionalWeakTable<object, object> _locks = new ConditionalWeakTable<object, object>();

	public static void SetOnce<T>(object instance, ref T field, T value) where T : class
	{
		object orCreateValue = _locks.GetOrCreateValue(instance);
		lock (orCreateValue)
		{
			if (field != null)
			{
				throw new InvalidOperationException(typeof(T).Name + " can only be set once");
			}
			field = value;
		}
	}

	public static bool TrySetOnce<T>(object instance, ref T field, T value) where T : class
	{
		object orCreateValue = _locks.GetOrCreateValue(instance);
		lock (orCreateValue)
		{
			if (field != null)
			{
				return false;
			}
			field = value;
			return true;
		}
	}
}
