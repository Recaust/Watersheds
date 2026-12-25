using System;
using System.Threading.Tasks;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.FinalPreparationStages;

internal static class StreamMapPregenPersistence
{
	public static void WriteToDiskInBackground((int X, int Z) coord, string scaleName, Func<byte[]> serialize, Action<byte[]> store)
	{
		Task.Run(() =>
		{
			try
			{
				store(serialize());
			}
			catch (Exception ex)
			{
				try
				{
					WatershedsMod.Instance?.api?.Logger?.Warning("[Watersheds] (pregen) Failed to write the {0} stream map at ({1}, {2}) to the stream map db. It'll be regenerated instead of read from the DB if it's needed when not in memory. {3}", scaleName, coord.X, coord.Z, ex.Message);
				}
				catch
				{
				}
			}
		});
	}
}
