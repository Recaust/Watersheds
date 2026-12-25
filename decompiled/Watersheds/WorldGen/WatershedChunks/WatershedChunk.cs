using System.Threading;
using ProtoBuf;
using Watersheds.Profiling;
using Watersheds.WorldGen.Coordinates;
using Watersheds.WorldGen.Storage;
using Watersheds.WorldGen.Storage.ProtoBufContainers;
using Watersheds.WorldGen.WatershedGenerationPipeline;
using Watersheds.WorldGen.WatershedGenerationPipeline.WaterFlowStages;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.WatershedChunks;

[ProtoContract]
[ProtoInclude(100, typeof(SmallWatershedChunk))]
[ProtoInclude(101, typeof(LargeWatershedChunk))]
[ProtoInclude(102, typeof(MassiveWatershedChunk))]
public abstract class WatershedChunk : LockAble<WatershedChunk>
{
	[ProtoMember(9)]
	public FinalPreparationData _finalPreparationData;

	private WatershedChunkStorage _watershedChunkStorage;

	private StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> _streamsInfluencingThisChunk;

	[ProtoMember(13, IsRequired = true)]
	private int _completedWorkUnitInt = -1;

	private int _inProgressWorkUnit = -1;

	[ProtoMember(1)]
	public int Version { get; set; }

	public GenerationStage LastCompletedStageGroup => WorkUnitDefinitions.GetStageForWorkUnit(CompletedWorkUnit);

	[ProtoMember(5)]
	public SlopeSampleData SlopeSampleData { get; internal set; }

	[ProtoMember(6)]
	public DrainPressureData DrainPressureData { get; internal set; }

	[ProtoMember(7)]
	public WaterFlowData WaterFlowData { get; internal set; }

	public FinalPreparationData FinalPreparationData
	{
		get
		{
			return _finalPreparationData;
		}
		set
		{
			SetOnceWithLockHelper.SetOnce(this, ref _finalPreparationData, value);
		}
	}

	public StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate> StreamsInfluencingThisChunk
	{
		get
		{
			if (_streamsInfluencingThisChunk == null)
			{
				if (_watershedChunkStorage != null)
				{
					_streamsInfluencingThisChunk = _watershedChunkStorage.GetSmallStreamInfluence(GetCoordinate());
				}
				else
				{
					_streamsInfluencingThisChunk = new StreamsDrainCoordinatesContainer<SmallChunkMapCoordinate>();
				}
			}
			return _streamsInfluencingThisChunk;
		}
	}

	public WatershedChunkProfile Profile { get; init; } = new WatershedChunkProfile();

	public int CompletedWorkUnit => Interlocked.CompareExchange(ref _completedWorkUnitInt, 0, 0);

	public int InProgressWorkUnit => Volatile.Read(in _inProgressWorkUnit);

	public WaterFlowCommon.FlowStage TerrainSampleStage => SlopeSampleData?.SlopeSampleFlowStage;

	public bool TryClaimWorkUnit(int workUnit)
	{
		return Interlocked.CompareExchange(ref _inProgressWorkUnit, workUnit, -1) == -1;
	}

	public void ReleaseWorkUnit(int workUnit)
	{
		Interlocked.CompareExchange(ref _inProgressWorkUnit, -1, workUnit);
	}

	public void PublishCompletion(int workUnit, WatershedChunkStorage storage)
	{
		int workUnit2 = Interlocked.Exchange(ref _completedWorkUnitInt, workUnit);
		(int, int) coordinate = GetCoordinate();
		if (storage != null)
		{
			UpdateInStorageCache(storage, coordinate);
		}
		GenerationStage stageForWorkUnit = WorkUnitDefinitions.GetStageForWorkUnit(workUnit);
		GenerationStage stageForWorkUnit2 = WorkUnitDefinitions.GetStageForWorkUnit(workUnit2);
		if (stageForWorkUnit != stageForWorkUnit2 && storage != null)
		{
			PersistToDatabase(storage, coordinate);
		}
	}

	protected abstract void UpdateInStorageCache(WatershedChunkStorage storage, (int X, int Z) coordinate);

	protected abstract void PersistToDatabase(WatershedChunkStorage storage, (int X, int Z) coordinate);

	public void SkipToWorkUnit(int workUnit, WatershedChunkStorage storage)
	{
		int completedWorkUnit = CompletedWorkUnit;
		if (workUnit > completedWorkUnit)
		{
			PublishCompletion(workUnit, storage);
		}
	}

	public void PublishNewChunk(int workUnit, WatershedChunkStorage storage)
	{
		Interlocked.Exchange(ref _completedWorkUnitInt, workUnit);
		UpdateInStorageCache(storage, GetCoordinate());
	}

	public abstract (int X, int Z) GetCoordinate();

	public abstract int GetChunkSize();

	public abstract ChunkScale GetScale();

	public abstract ChunkType GetChunkType();

	public void SetWatershedChunkStorage(WatershedChunkStorage storage)
	{
		_watershedChunkStorage = storage;
	}

	public bool HasWatershedChunkStorageReference()
	{
		return _watershedChunkStorage != null;
	}
}
