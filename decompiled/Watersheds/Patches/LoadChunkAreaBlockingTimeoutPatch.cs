using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Watersheds.Patches;

[HarmonyPatch]
public static class LoadChunkAreaBlockingTimeoutPatch
{
	private const int OriginalTimeoutMs = 12000;

	private const int NewTimeoutMs = 120000;

	public static MethodBase TargetMethod()
	{
		return AccessTools.Method("Vintagestory.Server.ServerSystemSupplyChunks:loadChunkAreaBlocking");
	}

	public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		foreach (CodeInstruction instruction in instructions)
		{
			if (instruction.opcode == OpCodes.Ldc_I4 && instruction.operand is int num && num == 12000)
			{
				yield return new CodeInstruction(OpCodes.Ldc_I4, 120000)
				{
					labels = instruction.labels,
					blocks = instruction.blocks
				};
			}
			else
			{
				yield return instruction;
			}
		}
	}
}
