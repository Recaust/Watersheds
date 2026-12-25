namespace Watersheds.Patches;

public readonly struct TpCoastCorners(int upLeft, int upRight, int botLeft, int botRight)
{
	public readonly bool Available = true;

	public readonly int UpLeft = upLeft;

	public readonly int UpRight = upRight;

	public readonly int BotLeft = botLeft;

	public readonly int BotRight = botRight;
}
