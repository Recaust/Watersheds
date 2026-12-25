namespace Watersheds.WorldGen.Storage;

public interface IWavefrontBand
{
	bool HasLiveAnchors { get; }

	long MillisecondsSinceLastRequest { get; }

	bool IsWithinRetentionBand(int chunkX, int chunkZ, ChunkScale scale, int extraRadiusInMassiveChunks = 0);
}
