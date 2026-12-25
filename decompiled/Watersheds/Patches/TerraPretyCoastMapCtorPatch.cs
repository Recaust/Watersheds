using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;

namespace Watersheds.Patches;

[HarmonyPatch]
public class TerraPretyCoastMapCtorPatch
{
	private static Type _coastMapType;

	private static bool Prepare()
	{
		if (!WatershedsMod.IsTerraPretyRiversGen)
		{
			return false;
		}
		_coastMapType = AccessTools.TypeByName("TerraPrety.Rivers.CoastMap");
		if (_coastMapType != null && AccessTools.Constructor(_coastMapType, new Type[3]
		{
			typeof(long),
			typeof(int),
			typeof(ICoreServerAPI)
		}) != null)
		{
			return AccessTools.Field(typeof(GenMaps), "oceanGen") != null;
		}
		return false;
	}

	private static MethodBase TargetMethod()
	{
		return AccessTools.Constructor(_coastMapType, new Type[3]
		{
			typeof(long),
			typeof(int),
			typeof(ICoreServerAPI)
		});
	}

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		FieldInfo objB = AccessTools.Field(typeof(GenMaps), "oceanGen");
		MethodInfo operand = AccessTools.Method(typeof(TerraPretyCoastMapBridge), "ResolveOceanGen");
		List<CodeInstruction> list = instructions.ToList();
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].opcode == OpCodes.Ldfld && object.Equals(list[i].operand, objB))
			{
				list[i].opcode = OpCodes.Call;
				list[i].operand = operand;
				return list;
			}
		}
		return list;
	}
}
