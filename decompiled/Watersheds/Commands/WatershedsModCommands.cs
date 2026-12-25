using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Watersheds.Commands;

public class WatershedsModCommands(ICoreAPI api, WatershedsMod mod)
{
	public void RegisterCommands()
	{
		if (api is ICoreServerAPI)
		{
			ConfigOverrideCommands configOverrideCommands = new ConfigOverrideCommands();
			UtilityCommands utilityCommands = new UtilityCommands(mod);
			CommandArgumentParsers parsers = api.ChatCommands.Parsers;
			IChatCommand chatCommand = api.ChatCommands.Create("watersheds").WithDescription("Watersheds mod commands.").RequiresPrivilege(Privilege.root)
				.BeginSubCommand("testconfigchange")
				.WithDescription("Change a config value until next restart so you can test it. Usage: testconfigchange [Category] [PropertyPath] [Value]")
				.RequiresPrivilege(Privilege.root)
				.WithArgs(parsers.OptionalAll("args"))
				.HandleWith(configOverrideCommands.CmdTestConfigChange)
				.EndSubCommand()
				.BeginSubCommand("clearstreammaps")
				.WithDescription("Clear stream map caches to force regeneration of the stream maps.")
				.RequiresPrivilege(Privilege.root)
				.HandleWith(utilityCommands.CmdClearStreamMaps)
				.EndSubCommand();
		}
	}
}
