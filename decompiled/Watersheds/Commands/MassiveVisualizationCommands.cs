using Vintagestory.API.Common;
using Watersheds.GUI;

namespace Watersheds.Commands;

public class MassiveVisualizationCommands(WatershedsMod watershedsMod)
{
	private readonly WatershedsMod watershedsMod = watershedsMod;

	public TextCommandResult CmdToggleMassiveVisualization(TextCommandCallingArgs args)
	{
		if (!(args.Caller.Player.HasPrivilege("admin") | args.Caller.Player.HasPrivilege("root")))
		{
			return TextCommandResult.Success("This command is for admins only.");
		}
		MassiveChunkVisualizationWindow massiveChunkVisualizationWindow = watershedsMod.massiveChunkVisualizationWindow;
		if (massiveChunkVisualizationWindow == null)
		{
			return TextCommandResult.Success("The massive chunk visualization window is not available (debug builds only).");
		}
		if (massiveChunkVisualizationWindow.IsRunning)
		{
			massiveChunkVisualizationWindow.Close();
			return TextCommandResult.Success("Massive chunk visualization window closed.");
		}
		massiveChunkVisualizationWindow.Open();
		return TextCommandResult.Success("Massive chunk visualization window opened.");
	}
}
