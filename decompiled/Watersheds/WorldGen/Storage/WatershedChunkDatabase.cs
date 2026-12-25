using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;
using ProtoBuf;
using Vintagestory.API.Common;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

namespace Watersheds.WorldGen.Storage;

public class WatershedChunkDatabase : IDisposable
{
	private readonly string dbPath;

	private readonly string connectionString;

	private readonly ICoreAPI api;

	private readonly ThreadLocal<SqliteConnection> threadLocalConnection;

	private const string WORK_UNIT_CONFIG_KEY = "WorkUnitConfig";

	public WatershedChunkDatabase(ICoreAPI api, string databaseName = "WatershedsDatabase.sqlite")
	{
		this.api = api;
		string orCreateDataPath = api.GetOrCreateDataPath(Path.Combine("ModData", api.World.SavegameIdentifier, "Watersheds"));
		dbPath = Path.Combine(orCreateDataPath, databaseName);
		connectionString = "Data Source=" + dbPath + ";Cache=Shared;Pooling=true;";
		threadLocalConnection = new ThreadLocal<SqliteConnection>(CreateAndOpenConnection, trackAllValues: true);
		SetupTable();
	}

	private SqliteConnection CreateAndOpenConnection()
	{
		SqliteConnection sqliteConnection = new SqliteConnection(connectionString);
		sqliteConnection.Open();
		using SqliteCommand sqliteCommand = new SqliteCommand(SqliteAccessPolicy.PerConnectionPragmas, sqliteConnection);
		sqliteCommand.ExecuteNonQuery();
		return sqliteConnection;
	}

	private SqliteConnection GetConnection()
	{
		return threadLocalConnection.Value;
	}

	private void SetupTable()
	{
		try
		{
			SqliteConnection connection = GetConnection();
			using (SqliteCommand sqliteCommand = new SqliteCommand("PRAGMA journal_mode=WAL;", connection))
			{
				sqliteCommand.ExecuteNonQuery();
			}
			using (SqliteCommand sqliteCommand2 = new SqliteCommand("PRAGMA synchronous=NORMAL;", connection))
			{
				sqliteCommand2.ExecuteNonQuery();
			}
			using (SqliteCommand sqliteCommand3 = new SqliteCommand("CREATE TABLE IF NOT EXISTS ChunkData (\r\n                    ChunkScale TEXT NOT NULL DEFAULT 'small',\r\n                    X INTEGER,\r\n                    Z INTEGER,\r\n                    ChunkData BLOB,\r\n                    PRIMARY KEY (ChunkScale, X, Z)\r\n                )", connection))
			{
				sqliteCommand3.ExecuteNonQuery();
			}
			using SqliteCommand sqliteCommand4 = new SqliteCommand("CREATE TABLE IF NOT EXISTS WorldConfig (\r\n                    Key TEXT PRIMARY KEY,\r\n                    Value BLOB\r\n                )", connection);
			sqliteCommand4.ExecuteNonQuery();
		}
		catch (Exception ex)
		{
			api.Logger.Error("WatershedsMod: Failed to create thread-specific database connection: " + ex.Message);
			throw;
		}
	}

	private T ExecuteWithRetry<T>(System.Func<SqliteConnection, T> operation)
	{
		SqliteConnection connection = GetConnection();
		for (int i = 0; i < 3; i++)
		{
			try
			{
				return operation(connection);
			}
			catch (SqliteException ex) when (SqliteAccessPolicy.IsTransientLockError(ex))
			{
				if (i == 2)
				{
					throw;
				}
				Thread.Sleep(25);
			}
			catch (Exception ex2)
			{
				api.Logger.Error("Database operation failed: " + ex2.Message);
				throw;
			}
		}
		throw new InvalidOperationException("Database operation failed after multiple attempts");
	}

	public void Dispose()
	{
		if (threadLocalConnection == null)
		{
			return;
		}
		foreach (SqliteConnection value in threadLocalConnection.Values)
		{
			try
			{
				value?.Dispose();
			}
			catch
			{
			}
		}
		threadLocalConnection.Dispose();
	}

	public void StoreChunkData((int X, int Z) chunkCoordinate, byte[] data)
	{
		StoreScaledChunkData(ChunkScale.Small.DbName(), chunkCoordinate, data);
	}

	public byte[] RetrieveChunkData((int X, int Z) chunkCoordinate)
	{
		return RetrieveScaledChunkData(ChunkScale.Small.DbName(), chunkCoordinate);
	}

	public void StoreLargeChunkData((int X, int Z) chunkCoordinate, byte[] data)
	{
		StoreScaledChunkData(ChunkScale.Large.DbName(), chunkCoordinate, data);
	}

	public byte[] RetrieveLargeChunkData((int X, int Z) chunkCoordinate)
	{
		return RetrieveScaledChunkData(ChunkScale.Large.DbName(), chunkCoordinate);
	}

	public void StoreMassiveChunkData((int X, int Z) chunkCoordinate, byte[] data)
	{
		StoreScaledChunkData(ChunkScale.Massive.DbName(), chunkCoordinate, data);
	}

	public byte[] RetrieveMassiveChunkData((int X, int Z) chunkCoordinate)
	{
		return RetrieveScaledChunkData(ChunkScale.Massive.DbName(), chunkCoordinate);
	}

	public void StoreChunkDataBatch(ChunkScale scale, IReadOnlyList<((int X, int Z) Coordinate, byte[] Data)> rows)
	{
		if (rows == null || rows.Count == 0)
		{
			return;
		}
		string scaleKey = scale.DbName();
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteTransaction sqliteTransaction = connection.BeginTransaction();
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO ChunkData (ChunkScale, X, Z, ChunkData)\r\n                  VALUES (@ChunkScale, @X, @Z, @Data)", connection, sqliteTransaction);
			SqliteParameter sqliteParameter = sqliteCommand.Parameters.Add("@ChunkScale", SqliteType.Text);
			SqliteParameter sqliteParameter2 = sqliteCommand.Parameters.Add("@X", SqliteType.Integer);
			SqliteParameter sqliteParameter3 = sqliteCommand.Parameters.Add("@Z", SqliteType.Integer);
			SqliteParameter sqliteParameter4 = sqliteCommand.Parameters.Add("@Data", SqliteType.Blob);
			sqliteParameter.Value = scaleKey;
			sqliteCommand.Prepare();
			for (int i = 0; i < rows.Count; i++)
			{
				((int X, int Z) Coordinate, byte[] Data) tuple = rows[i];
				(int, int) item = tuple.Coordinate;
				byte[] item2 = tuple.Data;
				sqliteParameter2.Value = item.Item1;
				sqliteParameter3.Value = item.Item2;
				sqliteParameter4.Value = ((object)item2) ?? ((object)DBNull.Value);
				sqliteCommand.ExecuteNonQuery();
			}
			sqliteTransaction.Commit();
			return true;
		});
	}

	private void StoreScaledChunkData(string scaleKey, (int X, int Z) chunkCoordinate, byte[] data)
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO ChunkData (ChunkScale, X, Z, ChunkData)\r\n                  VALUES (@ChunkScale, @X, @Z, @Data)", connection);
			sqliteCommand.Parameters.AddWithValue("@ChunkScale", scaleKey);
			sqliteCommand.Parameters.AddWithValue("@X", chunkCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", chunkCoordinate.Z);
			sqliteCommand.Parameters.AddWithValue("@Data", data);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	private byte[] RetrieveScaledChunkData(string scaleKey, (int X, int Z) chunkCoordinate)
	{
		return ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("SELECT ChunkData FROM ChunkData\r\n                  WHERE ChunkScale = @ChunkScale AND X = @X AND Z = @Z", connection);
			sqliteCommand.Parameters.AddWithValue("@ChunkScale", scaleKey);
			sqliteCommand.Parameters.AddWithValue("@X", chunkCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", chunkCoordinate.Z);
			using SqliteDataReader sqliteDataReader = sqliteCommand.ExecuteReader();
			if (sqliteDataReader.Read())
			{
				return (!sqliteDataReader.IsDBNull(0)) ? ((byte[])sqliteDataReader[0]) : null;
			}
			return (byte[])null;
		});
	}

	public void DeleteChunkData((int X, int Z) chunkCoordinate)
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("DELETE FROM ChunkData\r\n              WHERE X = @X AND Z = @Z", connection);
			sqliteCommand.Parameters.AddWithValue("@X", chunkCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", chunkCoordinate.Z);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public void StoreAverageChunkSizeBytes(ChunkScale scale, int averageBytes)
	{
		if (averageBytes <= 0)
		{
			return;
		}
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO WorldConfig (Key, Value)\r\n                  VALUES (@Key, @Value)", connection);
			sqliteCommand.Parameters.AddWithValue("@Key", AverageChunkSizeKey(scale));
			sqliteCommand.Parameters.AddWithValue("@Value", BitConverter.GetBytes(averageBytes));
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public int RetrieveAverageChunkSizeBytes(ChunkScale scale)
	{
		try
		{
			return ExecuteWithRetry((SqliteConnection connection) =>
			{
				using SqliteCommand sqliteCommand = new SqliteCommand("SELECT Value FROM WorldConfig WHERE Key = @Key", connection);
				sqliteCommand.Parameters.AddWithValue("@Key", AverageChunkSizeKey(scale));
				using SqliteDataReader sqliteDataReader = sqliteCommand.ExecuteReader();
				if (sqliteDataReader.Read() && !sqliteDataReader.IsDBNull(0) && sqliteDataReader[0] is byte[] array && array.Length >= 4)
				{
					return Math.Max(0, BitConverter.ToInt32(array, 0));
				}
				return 0;
			});
		}
		catch
		{
			return 0;
		}
	}

	private static string AverageChunkSizeKey(ChunkScale scale)
	{
		return "AverageChunkSizeBytes." + scale.DbName();
	}

	public void StoreWorkUnitConfig(WorkUnitWorldConfig config)
	{
		using MemoryStream memoryStream = new MemoryStream();
		Serializer.Serialize((Stream)memoryStream, config);
		byte[] data = memoryStream.ToArray();
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO WorldConfig (Key, Value)\r\n                  VALUES (@Key, @Value)", connection);
			sqliteCommand.Parameters.AddWithValue("@Key", "WorkUnitConfig");
			sqliteCommand.Parameters.AddWithValue("@Value", data);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public WorkUnitWorldConfig RetrieveWorkUnitConfig()
	{
		return ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("SELECT Value FROM WorldConfig WHERE Key = @Key", connection);
			sqliteCommand.Parameters.AddWithValue("@Key", "WorkUnitConfig");
			using SqliteDataReader sqliteDataReader = sqliteCommand.ExecuteReader();
			if (sqliteDataReader.Read() && !sqliteDataReader.IsDBNull(0))
			{
				byte[] buffer = (byte[])sqliteDataReader[0];
				using MemoryStream source = new MemoryStream(buffer);
				return Serializer.Deserialize<WorkUnitWorldConfig>(source);
			}
			return (WorkUnitWorldConfig)null;
		});
	}

	public ConfigValidationResult ValidateOrStoreWorkUnitConfig()
	{
		WorkUnitWorldConfig workUnitWorldConfig = RetrieveWorkUnitConfig();
		if (workUnitWorldConfig == null)
		{
			WorkUnitWorldConfig workUnitWorldConfig2 = WorkUnitWorldConfig.CreateFromCurrentConfig();
			StoreWorkUnitConfig(workUnitWorldConfig2);
			return new ConfigValidationResult
			{
				StoredConfig = workUnitWorldConfig2
			};
		}
		if (workUnitWorldConfig.IsFromIncompatibleOlderVersion(out var detail))
		{
			return new ConfigValidationResult
			{
				StoredConfig = workUnitWorldConfig,
				IncompatibleSaveDetail = detail
			};
		}
		ConfigValidationResult result = workUnitWorldConfig.CheckAgainstCurrentConfig();
		if (workUnitWorldConfig.BackfillFieldsFromOlderBuild())
		{
			StoreWorkUnitConfig(workUnitWorldConfig);
		}
		return result;
	}
}
