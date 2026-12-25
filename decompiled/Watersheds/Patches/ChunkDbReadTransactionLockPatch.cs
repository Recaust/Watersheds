using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Vintagestory.API.Common;

namespace Watersheds.Patches;

[HarmonyPatch]
public static class ChunkDbReadTransactionLockPatch
{
	public static IEnumerable<MethodBase> TargetMethods()
	{
		Type connectionType = AccessTools.TypeByName("Vintagestory.Common.Database.SQLiteDbConnectionv2");
		if (!(connectionType == null))
		{
			MethodBase methodBase = AccessTools.Method(connectionType, "GetChunk", new Type[2]
			{
				typeof(ulong),
				typeof(DbCommand)
			});
			if (methodBase != null)
			{
				yield return methodBase;
			}
			MethodBase methodBase2 = AccessTools.Method(connectionType, "ChunkExists", new Type[2]
			{
				typeof(ulong),
				typeof(DbCommand)
			});
			if (methodBase2 != null)
			{
				yield return methodBase2;
			}
		}
	}

	public static void Prefix(SQLiteDBConnection __instance, out bool __state)
	{
		__state = false;
		object obj = __instance?.transactionLock;
		if (obj != null)
		{
			Monitor.Enter(obj);
			__state = true;
		}
	}

	public static void Finalizer(SQLiteDBConnection __instance, bool __state)
	{
		if (__state)
		{
			object obj = __instance?.transactionLock;
			if (obj != null)
			{
				Monitor.Exit(obj);
			}
		}
	}
}
