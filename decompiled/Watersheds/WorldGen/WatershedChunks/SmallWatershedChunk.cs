using ProtoBuf;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.WatershedGenerationPipeline;
using Watersheds.WorldGen.WatershedGenerationPipeline.SlopeSampleStages;

namespace Watersheds.WorldGen.WatershedChunks;

[ProtoContract]
public class SmallWatershedChunk : WatershedChunk
{
	[ProtoMember(22)]
	public MainStreamPathingData<SmallChunkMapCoordinate> mainStreamPathingData;

	[ProtoMember(20)]
	public SmallChunkMapCoordinate Coordinate { get; init; }

	[ProtoMember(21)]
	public ChunkType Type { get; init; }

	public MainStreamPathingData<SmallChunkMapCoordinate> MainStreamPathingData
	{
		get
		{
			return mainStreamPathingData;
		}
		set
		{
			SetOnceWithLockHelper.SetOnce(this, ref mainStreamPathingData, value);
		}
	}

	public override (int X, int Z) GetCoordinate()
	{
		return (X: Coordinate.X, Z: Coordinate.Z);
	}

	public override int GetChunkSize()
	{
		return 32;
	}

	public override ChunkScale GetScale()
	{
		return ChunkScale.Small;
	}

	public override ChunkType GetChunkType()
	{
		return Type;
	}

	protected override void UpdateInStorageCache(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.UpdateSmallChunkInCache(coordinate, this);
	}

	protected override void PersistToDatabase(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.SetSmallChunkToDB(coordinate, this);
	}

	public SmallWatershedChunk(SmallChunkMapCoordinate chunkCoordinate, Slope chunkSlope, WatershedGeneration watershedGeneration, SlopeSampleData slopeSampleData)
	{
		Version = 11;
		Coordinate = chunkCoordinate;
		if (WatershedsMod.IsRiversLoaded && RiversCompatibility.IsKnownRiverChunk(chunkCoordinate.X, chunkCoordinate.Z))
		{
			Type = ChunkType.RIVER_DRAIN;
		}
		else if (chunkSlope.Height < WatershedsMod.SeaLevel - WatershedsConfigAccess.DRAIN_CHUNK_DETECTION_SENSITIVITY)
		{
			Type = ChunkType.DRAIN;
		}
		else
		{
			Type = ChunkType.LAND;
		}
		watershedGeneration.chunkStorage.SetCachedChunkType((X: chunkCoordinate.X, Z: chunkCoordinate.Z), Type, ChunkScale.Small);
		SlopeSampleData = slopeSampleData;
		SetWatershedChunkStorage(watershedGeneration.chunkStorage);
	}

	internal SmallWatershedChunk()
	{
		Version = 11;
	}
}
