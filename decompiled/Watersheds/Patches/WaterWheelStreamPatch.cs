using System;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;
using Watersheds.Config;
using Watersheds.WorldGen.Water;

namespace Watersheds.Patches;

[HarmonyPatch(typeof(BEBehaviorMPWaterWheel), "CheckWater")]
public static class WaterWheelStreamPatch
{
	private const float RapidsPushMagnitude = 0.004f;

	private const float FlowRatePerTorque = 750f;

	public static void Postfix(BEBehaviorMPWaterWheel __instance, BlockFacing ___facing, int ___diameter, bool ___blocked, BEBehaviorRightClickConstructable ___bebconstructable, ref float ___flowRate, ref float ___dir, ref int ___suitablePowerSourceBlockCount)
	{
		if (WatershedsConfigAccess.InstanceOrNull == null || !WatershedsConfigAccess.STREAMS_MOVE_WATER_WHEELS || ((___flowRate > 0f) | ___blocked) || (___bebconstructable != null && !___bebconstructable.IsComplete))
		{
			return;
		}
		int num = SumRimStreamTorque(__instance, ___facing, ___diameter, out var torque);
		if (num == 0)
		{
			return;
		}
		float num2 = Math.Abs(torque * 750f);
		if (!(num2 <= 0f))
		{
			___flowRate = num2;
			___suitablePowerSourceBlockCount = num;
			float num3 = (float)Math.Sign(torque) * -1f;
			if (num3 != ___dir)
			{
				___dir = num3;
				BlockFacing facing = ((num3 < 0f) ? ___facing.Opposite : ___facing);
				__instance.SetPropagationDirection(new MechPowerPath(facing, 1f, __instance.Position));
			}
		}
	}

	private static int SumRimStreamTorque(BEBehaviorMPWaterWheel wheel, BlockFacing facing, int diameter, out float torque)
	{
		torque = 0f;
		int num = diameter / 2;
		if (num < 1)
		{
			return 0;
		}
		BlockFacing cW = facing.GetCW();
		int x = cW.Normali.X;
		int z = cW.Normali.Z;
		FastVec3f vec = new FastVec3f(facing.Normalf);
		IBlockAccessor blockAccessor = wheel.Api.World.BlockAccessor;
		BlockPos position = wheel.Position;
		int num2 = 0;
		int num3 = 4 + num * 4;
		for (int i = 0; i < num3; i++)
		{
			int num4 = (int)(GameMath.Sin((float)Math.PI * 2f * (float)i / (float)num3) * ((float)num + 0.5f));
			int num5 = (int)(GameMath.Cos((float)Math.PI * 2f * (float)i / (float)num3) * ((float)num + 0.5f));
			int num6 = num4 * z;
			num4 *= x;
			if (StreamWaterCache.TryGet(blockAccessor, position.X + num4, position.Y + num5, position.Z + num6, out var push, out var _) && !(push == null))
			{
				torque += new FastVec3f(num4, num5, num6).Normalize().Cross(vec).Dot(ToPushVector(push));
				num2++;
			}
		}
		torque *= num;
		return num2;
	}

	private static FastVec3f ToPushVector(Vec3d push)
	{
		FastVec3f fastVec3f = new FastVec3f((float)push.X, (float)push.Y, (float)push.Z);
		if (!WatershedsConfigAccess.STREAM_WATER_POWERS_WHEELS_LIKE_RAPIDS)
		{
			return fastVec3f;
		}
		float num = fastVec3f.Length();
		if (!(num > 0f))
		{
			return fastVec3f;
		}
		return fastVec3f * (0.004f / num);
	}
}
