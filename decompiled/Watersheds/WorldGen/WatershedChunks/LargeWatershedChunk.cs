using System;
using ProtoBuf;
using Watersheds.Config;
using Watersheds.Patches;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.WatershedGenerationPipeline;

namespace Watersheds.WorldGen.WatershedChunks;

[ProtoContract]
public class LargeWatershedChunk : WatershedChunk
{
	[ProtoMember(24)]
	public MainStreamPathingData<LargeChunkMapCoordinate> largeMainStreamPathingData;

	[ProtoIgnore]
	private SmallWatershedChunk[] _containedSmallChunks;

	[ProtoMember(22)]
	public LargeChunkMapCoordinate Coordinate { get; init; }

	[ProtoMember(23)]
	public ChunkType Type { get; init; }

	public MainStreamPathingData<LargeChunkMapCoordinate> LargeMainStreamPathingData
	{
		get
		{
			return largeMainStreamPathingData;
		}
		set
		{
			SetOnceWithLockHelper.SetOnce(this, ref largeMainStreamPathingData, value);
		}
	}

	[field: ProtoMember(25)]
	public StreamsDrainCoordinatesContainer<LargeChunkMapCoordinate> LargeStreamsInfluencingThisChunk { get; } = new StreamsDrainCoordinatesContainer<LargeChunkMapCoordinate>();

	[ProtoMember(26)]
	public InheritableSampleData InheritableSampleData { get; set; }

	public override (int X, int Z) GetCoordinate()
	{
		return (X: Coordinate.X, Z: Coordinate.Z);
	}

	public override int GetChunkSize()
	{
		return 64;
	}

	public override ChunkScale GetScale()
	{
		return ChunkScale.Large;
	}

	public override ChunkType GetChunkType()
	{
		return Type;
	}

	protected override void UpdateInStorageCache(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.UpdateLargeChunkInCache(coordinate, this);
	}

	protected override void PersistToDatabase(WatershedChunkStorage storage, (int X, int Z) coordinate)
	{
		storage.SetLargeChunkToDB(coordinate, this);
	}

	public SmallWatershedChunk[] GetContainedSmallChunks(WatershedGeneration watershedGeneration)
	{
		if (_containedSmallChunks == null)
		{
			SmallChunkMapCoordinate[] containedSmallChunks = Coordinate.GetContainedSmallChunks();
			_containedSmallChunks = new SmallWatershedChunk[4];
			for (int i = 0; i < 4; i++)
			{
				SmallWatershedChunk smallWatershedChunk = watershedGeneration.EnsureSmallChunkAtStage(containedSmallChunks[i].X, containedSmallChunks[i].Z, GenerationStage.SmallSlopeSample) ?? throw new Exception($"Failed to load small chunk {containedSmallChunks[i]} for large chunk {Coordinate}. Chunk is null (out of bounds).");
				_containedSmallChunks[i] = smallWatershedChunk;
			}
		}
		return _containedSmallChunks;
	}

	public bool IsDrain()
	{
		return Type.IsDrainType();
	}

	public LargeWatershedChunk(LargeChunkMapCoordinate chunkCoordinate, WatershedGeneration watershedGeneration, SlopeSampleData slopeSampleData)
	{
		Version = 11;
		Coordinate = chunkCoordinate;
		SlopeSampleData = slopeSampleData;
		if (WatershedsMod.IsRiversLoaded && RiversCompatibility.IsKnownRiverLargeChunk(chunkCoordinate.X, chunkCoordinate.Z))
		{
			Type = ChunkType.RIVER_DRAIN;
		}
		else
		{
			int height = slopeSampleData.SlopeSampleFlowStage.Slope.Height;
			bool flag = height < WatershedsMod.SeaLevel - WatershedsConfigAccess.DRAIN_CHUNK_DETECTION_SENSITIVITY;
			Type = ((!flag) ? ChunkType.LAND : ChunkType.DRAIN);
		}
		watershedGeneration.chunkStorage.SetCachedChunkType((X: chunkCoordinate.X, Z: chunkCoordinate.Z), Type, ChunkScale.Large);
		SetWatershedChunkStorage(watershedGeneration.chunkStorage);
	}

	internal LargeWatershedChunk()
	{
		Version = 11;
	}
}
