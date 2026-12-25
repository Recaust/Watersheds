namespace Watersheds.Patches;

public readonly struct RiverTerrainInfluence(float riverLerp, bool isInsideChannel, double bankFactor)
{
	public readonly float RiverLerp = riverLerp;

	public readonly bool IsInsideChannel = isInsideChannel;

	public readonly double BankFactor = bankFactor;

	public static readonly RiverTerrainInfluence None = new RiverTerrainInfluence(1f, isInsideChannel: false, 0.0);
}
