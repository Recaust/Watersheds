using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Watersheds.Config;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public static class WorkUnitConfigLockIn
{
	private const string IncompatibleSaveHeader = "[Watersheds] The current Watersheds version has breaking changes that make your save incompatible because it was made with an older version of Watersheds.";

	private const string OverrideHeader = "[Watersheds] Some of the core watersheds configs are different from what this save started with. The originals are locked in, so your current ones wont be used.";

	private static ICoreServerAPI serverAPI;

	private static List<string> overriddenDetails;

	private static bool joinHandlerRegistered;

	public static bool ApplyToWorld(ICoreServerAPI api, ConfigValidationResult result)
	{
		if (result.IsSaveIncompatible)
		{
			ReportIncompatibleSave(api, result.IncompatibleSaveDetail);
			return false;
		}
		WorkUnitConfigLock.LockIn(result.StoredConfig.ToDefiningValues());
		WorkUnitDefinitions.Rebuild();
		WatershedsConfigAccess.Instance.RecalculateCacheSizes();
		if (result.HasOverriddenValues)
		{
			ReportOverriddenValues(api, result.OverriddenDetails);
		}
		return true;
	}

	private static void ReportIncompatibleSave(ICoreServerAPI api, string detail)
	{
		api.Logger.Error("[Watersheds] The current Watersheds version has breaking changes that make your save incompatible because it was made with an older version of Watersheds.");
		api.Logger.Error("[Watersheds] " + detail);
		api.Logger.Error("[Watersheds] Shutting down the server rather than loading the save, so the world generation and the watershed generation already in it don't get corrupted.");
	}

	public static void Reset()
	{
		if (joinHandlerRegistered && serverAPI?.Event != null)
		{
			serverAPI.Event.PlayerJoin -= NotifyJoiningPlayer;
		}
		joinHandlerRegistered = false;
		serverAPI = null;
		overriddenDetails = null;
	}

	private static void ReportOverriddenValues(ICoreServerAPI api, List<string> details)
	{
		api.Logger.Warning("[Watersheds] Some of the core watersheds configs are different from what this save started with. The originals are locked in, so your current ones wont be used.");
		foreach (string detail in details)
		{
			api.Logger.Warning("[Watersheds]   " + detail);
		}
		serverAPI = api;
		overriddenDetails = details;
		if (!joinHandlerRegistered)
		{
			api.Event.PlayerJoin += NotifyJoiningPlayer;
			joinHandlerRegistered = true;
		}
	}

	private static void NotifyJoiningPlayer(IServerPlayer player)
	{
		if (overriddenDetails == null)
		{
			return;
		}
		player.SendMessage(GlobalConstants.GeneralChatGroup, "[Watersheds] Some of the core watersheds configs are different from what this save started with. The originals are locked in, so your current ones wont be used.", EnumChatType.Notification);
		foreach (string overriddenDetail in overriddenDetails)
		{
			player.SendMessage(GlobalConstants.GeneralChatGroup, "  " + overriddenDetail, EnumChatType.Notification);
		}
	}
}
