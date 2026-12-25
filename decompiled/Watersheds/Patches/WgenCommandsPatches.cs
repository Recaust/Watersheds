using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using Watersheds.WorldGen;
using Watersheds.WorldGen.GenMapsReplacement;

namespace Watersheds.Patches;

public class WgenCommandsPatches
{
	[HarmonyPatch(typeof(WgenCommands), "RegenChunks")]
	public class RegenChunksPatch
	{
		private static int _running;

		private static bool _eventRegistered;

		public static bool Prefix(WgenCommands __instance, ref TextCommandResult __result, Caller caller, List<Vec2i> coords, HashSet<Vec2i> regCoords, string landform = null, bool aroundPlayer = false, bool deleteRegion = false)
		{
			ICoreServerAPI coreServerAPI = WatershedsMod.Instance?.serverAPI;
			if (coreServerAPI == null)
			{
				return true;
			}
			if (!_eventRegistered)
			{
				coreServerAPI.Event.RegisterEventBusListener(delegate
				{
					Interlocked.Exchange(ref _running, 0);
				}, 0.5, "wgenregendone");
				_eventRegistered = true;
			}
			if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
			{
				__result = TextCommandResult.Success("A wgen regen is already running. Try again after it's finished.");
				return false;
			}
			if (caller.Player is IServerPlayer serverPlayer)
			{
				serverPlayer.SendMessage(GlobalConstants.CurrentChatGroup, "Waiting for chunk thread to pause...", EnumChatType.Notification);
			}
			bool flag = false;
			try
			{
				flag = coreServerAPI.Server.PauseThread("chunkdbthread");
				if (!flag)
				{
					Interlocked.Exchange(ref _running, 0);
					__result = TextCommandResult.Success("Unable to regenerate chunks. Was not able to pause the chunk gen thread");
					return false;
				}
				coreServerAPI.Assets.Reload(new AssetLocation("worldgen/"));
				coreServerAPI.ModLoader.GetModSystem<ModJsonPatchLoader>()?.ApplyPatches("worldgen/");
				WatershedsNoiseLandforms.LoadLandforms(coreServerAPI);
				coreServerAPI.ModLoader.GetModSystem<GenRockStrataNew>()?.initWorldGen();
				coreServerAPI.Event.TriggerInitWorldGen();
				Mapping.ThreadSafeRegionCache.ClearMasterCache();
				_ = TerraGenConfig.DoDecorationPass;
				__result = (TextCommandResult)Traverse.Create(__instance).Method("Regen", new Type[7]
				{
					typeof(Caller),
					typeof(bool),
					typeof(string),
					typeof(List<Vec2i>),
					typeof(HashSet<Vec2i>),
					typeof(bool),
					typeof(bool)
				}).GetValue(caller, false, landform, coords, regCoords, aroundPlayer, deleteRegion);
			}
			catch
			{
				Interlocked.Exchange(ref _running, 0);
				throw;
			}
			finally
			{
				if (flag)
				{
					coreServerAPI.Server.ResumeThread("chunkdbthread");
				}
			}
			return false;
		}
	}
}
