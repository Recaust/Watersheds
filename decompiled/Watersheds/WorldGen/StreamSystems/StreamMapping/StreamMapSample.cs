using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;

namespace Watersheds.WorldGen.StreamSystems.StreamMapping;

public record StreamMapSample
{
	public WorldMapCoordinate worldCoordinate;

	public StreamLayerType streamLayer;

	public WorldMapCoordinate? nearestPointOnCurveLine;

	public WorldMapCoordinate? nearestLeftBankPoint;

	public WorldMapCoordinate? nearestRightBankPoint;

	public float blockDistanceFromCentreStreamLine;

	public float regionBasedDisplacement;

	public float slopeBasedDisplacement;

	public float envelopeCarveDisplacement;

	public float totalHeightDisplacement;

	public float streamInfluenceOnTerrain;

	public float bedAlpha;

	public float bankAlpha;

	public float valleyAlpha;

	public float WidthFactor;

	public float streamMouthFade;

	public float bedInfluenceModifier;

	public float bankInfluenceModifier;

	public int nearestCurvePointIndex;

	public float seaLevelFade;

	public float maxSteepnessNearby;

	public WorldMapCoordinate? flowDirection;

	public StreamType streamType;

	public float backfillWaterBoost;
}
