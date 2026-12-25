using ProtoBuf;
using Watersheds.Config;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.WorldGen.WatershedChunks;

[ProtoContract]
public class MassiveWatershedChunk : WatershedChunk
{
	[ProtoMember(25)]
	public MainStreamPathingData<MassiveChunkMapCoordinate> massiveMainStreamPathingData;

	[ProtoMember(22)]
	public MassiveChunkMapCoordinate Coordinate { get; init; }

	[ProtoMember(23)]
	public ChunkType Type { get; init; }

	[ProtoMember(24)]
	public bool IsOceanDrain { get; init; }

	public MainStreamPathingData<MassiveChunkMapCoordinate> MassiveMainStreamPathingData
	{
		get
		{
			return massiveMainStreamPathingData;
		}
		set
		{
			SetOnceWithLockHelper.SetOnce(this, ref massiveMainStreamPathingData, value);
		}
	}

	[field: ProtoMember(26)]
	public StreamsDrainCoordinatesContainer<MassiveChunkMapCoordinate> MassiveStreamsInfluencingThisChunk { get; } = new StreamsDrainCoordinatesContainer<MassiveChunkMapCoordinate>();

	[ProtoMember(27)]
	public InheritableSampleData InheritableSampleData { get; set; }

	public override (int X, int Z) GetCoordinate()
	{
		return (X: Coordinate.X, Z: Coordinate.Z);
	}

	public override int GetChunkSize()
	{
		return 128;
	}

	public override ChunkScale GetScale()
	{
		return ChunkScale.Massive;
	}

	public override ChunkType GetChunkType()
	{
		return Type;
	}

	protected override void UpdateInStorageCache(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.UpdateMassiveChunkInCache(coordinate, this);
	}

	protected override void PersistToDatabase(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.SetMassiveChunkToDB(coordinate, this);
	}

	public bool IsDrain()
	{
		return Type.IsDrainType();
	}

	public MassiveWatershedChunk(MassiveChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, SlopeSampleData slopeSampleData, bool isOceanDrain)
	{
		Version = 11;
		Coordinate = chunkCoordinate;
		SlopeSampleData = slopeSampleData;
		IsOceanDrain = isOceanDrain;
		int height = slopeSampleData.SlopeSampleFlowStage.Slope.Height;
		bool flag = height < WatershedsMod.SeaLevel - WatershedsConfigAccess.DRAIN_CHUNK_DETECTION_SENSITIVITY;
		Type = ((!flag) ? ChunkType.LAND : ChunkType.DRAIN);
		watershedGeneration.chunkStorage.SetCachedChunkType((X: chunkCoordinate.X, Z: chunkCoordinate.Z), Type, ChunkScale.Massive);
		SetWatershedChunkStorage(watershedGeneration.chunkStorage);
	}

	internal MassiveWatershedChunk()
	{
		Version = 11;
	}
}
