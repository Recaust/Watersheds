using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Watersheds.BlockEntities;

namespace Watersheds.WorldGen.Water;

public class StreamWaterCache : ModSystem
{
	public const string MODDATA_KEY = "watersheds:streamwater";

	private static StreamWaterCache serverInstance;

	private static StreamWaterCache clientInstance;

	private readonly Dictionary<(int X, int Y, int Z), (Vec3d Push, float Width)> _serverSideCache = new Dictionary<(int, int, int), (Vec3d, float)>();

	private readonly Dictionary<(int X, int Z), List<(int X, int Y, int Z)>> _serverColumnKeys = new Dictionary<(int, int), List<(int, int, int)>>();

	private readonly Lock _serverLock = new Lock();

	private readonly ConcurrentDictionary<(int X, int Z), Dictionary<(int X, int Y, int Z), (Vec3d Push, float Width)>> _clientSideCache = new ConcurrentDictionary<(int, int), Dictionary<(int, int, int), (Vec3d, float)>>();

	private ICoreClientAPI _clientAPI;

	private ICoreServerAPI _serverAPI;

	public override bool ShouldLoad(EnumAppSide side)
	{
		return true;
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		serverInstance = this;
		_serverAPI = api;
		api.Event.ChunkColumnLoaded += OnChunkLoaded;
		api.Event.ChunkColumnUnloaded += OnChunkUnloaded;
	}

	public override void StartClientSide(ICoreClientAPI api)
	{
		clientInstance = this;
		_clientAPI = api;
		api.Event.LeaveWorld += _clientSideCache.Clear;
	}

	public static bool TryGet(IBlockAccessor blockAccessor, int x, int y, int z, out Vec3d push, out float width)
	{
		StreamWaterCache streamWaterCache = serverInstance;
		if (streamWaterCache != null && streamWaterCache.ServerTryGet(x, y, z, out push, out width))
		{
			return true;
		}
		StreamWaterCache streamWaterCache2 = clientInstance;
		if (streamWaterCache2 != null && streamWaterCache2.ClientTryGet(x, y, z, out push, out width))
		{
			return true;
		}
		if (blockAccessor.GetBlockEntity(new BlockPos(x, y, z)) is BlockEntityStreamWater blockEntityStreamWater)
		{
			push = blockEntityStreamWater.PushVector;
			width = blockEntityStreamWater.WidthFactor;
			return true;
		}
		push = null;
		width = 0f;
		return false;
	}

	private bool ServerTryGet(int x, int y, int z, out Vec3d push, out float streamWidth)
	{
		using (_serverLock.EnterScope())
		{
			if (_serverSideCache.TryGetValue((x, y, z), out (Vec3d, float) value))
			{
				(push, streamWidth) = value;
				return true;
			}
		}
		push = null;
		streamWidth = 0f;
		return false;
	}

	private bool ClientTryGet(int x, int y, int z, out Vec3d push, out float streamWidth)
	{
		push = null;
		streamWidth = 0f;
		if (_clientAPI == null)
		{
			return false;
		}
		int num = x / 32;
		int num2 = z / 32;
		if (!_clientSideCache.TryGetValue((num, num2), out Dictionary<(int, int, int), (Vec3d, float)> value))
		{
			Dictionary<(int, int, int), (Vec3d, float)> dictionary = LoadClientColumn(num, num2);
			if (dictionary == null)
			{
				return false;
			}
			value = _clientSideCache.GetOrAdd((num, num2), dictionary);
		}
		if (value.TryGetValue((x, y, z), out var value2))
		{
			(push, streamWidth) = value2;
			return true;
		}
		return false;
	}

	private Dictionary<(int X, int Y, int Z), (Vec3d Push, float StreamWidth)> LoadClientColumn(int chunkX, int chunkZ)
	{
		IWorldChunk chunk = _clientAPI.World.BlockAccessor.GetChunk(chunkX, 0, chunkZ);
		if (chunk == null)
		{
			return null;
		}
		byte[] moddata = chunk.GetModdata("watersheds:streamwater");
		if (moddata == null)
		{
			return new Dictionary<(int, int, int), (Vec3d, float)>();
		}
		StreamWaterChunkData streamWaterChunkData;
		try
		{
			streamWaterChunkData = SerializerUtil.Deserialize<StreamWaterChunkData>(moddata);
		}
		catch
		{
			return new Dictionary<(int, int, int), (Vec3d, float)>();
		}
		if (streamWaterChunkData?.StreamWaterList == null || streamWaterChunkData.StreamWaterList.Count == 0)
		{
			return new Dictionary<(int, int, int), (Vec3d, float)>();
		}
		int num = chunkX * 32;
		int num2 = chunkZ * 32;
		Dictionary<(int, int, int), (Vec3d, float)> dictionary = new Dictionary<(int, int, int), (Vec3d, float)>(streamWaterChunkData.StreamWaterList.Count);
		foreach (StreamWaterEntry streamWater in streamWaterChunkData.StreamWaterList)
		{
			dictionary[(num + streamWater.LocalX, streamWater.WorldY, num2 + streamWater.LocalZ)] = (new Vec3d(streamWater.PushX, streamWater.PushY, streamWater.PushZ), streamWater.StreamWidth);
		}
		return dictionary;
	}

	private void OnChunkLoaded(Vec2i chunkCoordinate, IWorldChunk[] chunks)
	{
		if (chunks == null || chunks.Length == 0 || !(chunks[0] is IServerChunk serverChunk))
		{
			return;
		}
		byte[] moddata = serverChunk.GetModdata("watersheds:streamwater");
		if (moddata == null)
		{
			return;
		}
		StreamWaterChunkData streamWaterChunkData;
		try
		{
			streamWaterChunkData = SerializerUtil.Deserialize<StreamWaterChunkData>(moddata);
		}
		catch
		{
			return;
		}
		if (streamWaterChunkData?.StreamWaterList == null || streamWaterChunkData.StreamWaterList.Count == 0)
		{
			return;
		}
		int num = chunkCoordinate.X * 32;
		int num2 = chunkCoordinate.Y * 32;
		(int, int) tuple = (chunkCoordinate.X, chunkCoordinate.Y);
		List<(int, int, int)> list = new List<(int, int, int)>(streamWaterChunkData.StreamWaterList.Count);
		using (_serverLock.EnterScope())
		{
			RemoveChunkColumnFromCache(tuple);
			foreach (StreamWaterEntry streamWater in streamWaterChunkData.StreamWaterList)
			{
				(int, int, int) tuple2 = (num + streamWater.LocalX, streamWater.WorldY, num2 + streamWater.LocalZ);
				_serverSideCache[tuple2] = (new Vec3d(streamWater.PushX, streamWater.PushY, streamWater.PushZ), streamWater.StreamWidth);
				list.Add(tuple2);
			}
			_serverColumnKeys[tuple] = list;
		}
	}

	private void OnChunkUnloaded(Vec3i chunkCoordinate)
	{
		(int, int) chunkCoordinate2 = (chunkCoordinate.X, chunkCoordinate.Z);
		using (_serverLock.EnterScope())
		{
			RemoveChunkColumnFromCache(chunkCoordinate2);
		}
	}

	private void RemoveChunkColumnFromCache((int X, int Z) chunkCoordinate)
	{
		if (!_serverColumnKeys.TryGetValue(chunkCoordinate, out List<(int, int, int)> value))
		{
			return;
		}
		foreach (var item in value)
		{
			_serverSideCache.Remove(item);
		}
		_serverColumnKeys.Remove(chunkCoordinate);
	}

	public override void Dispose()
	{
		if (_serverAPI?.Event != null)
		{
			_serverAPI.Event.ChunkColumnLoaded -= OnChunkLoaded;
			_serverAPI.Event.ChunkColumnUnloaded -= OnChunkUnloaded;
		}
		_serverAPI = null;
		if (_clientAPI?.Event != null)
		{
			_clientAPI.Event.LeaveWorld -= _clientSideCache.Clear;
		}
		_clientAPI = null;
		using (_serverLock.EnterScope())
		{
			_serverSideCache.Clear();
			_serverColumnKeys.Clear();
		}
		_clientSideCache.Clear();
		if (serverInstance == this)
		{
			serverInstance = null;
		}
		if (clientInstance == this)
		{
			clientInstance = null;
		}
		base.Dispose();
	}
}
