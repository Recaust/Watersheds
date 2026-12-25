using System;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;
using Vintagestory.API.Common;

namespace Watersheds.WorldGen.Storage;

public class StreamMapDatabase : IDisposable
{
	private readonly string dbPath;

	private readonly string connectionString;

	private readonly ICoreAPI api;

	private readonly ThreadLocal<SqliteConnection> threadLocalConnection;

	public StreamMapDatabase(ICoreAPI api, string databaseName = "StreamMaps.sqlite")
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
			using SqliteCommand sqliteCommand3 = new SqliteCommand("CREATE TABLE IF NOT EXISTS StreamMapData (\r\n                    Scale TEXT NOT NULL DEFAULT 'small',\r\n                    DrainX INTEGER,\r\n                    DrainZ INTEGER,\r\n                    Data BLOB,\r\n                    PRIMARY KEY (Scale, DrainX, DrainZ)\r\n                )", connection);
			sqliteCommand3.ExecuteNonQuery();
		}
		catch (Exception ex)
		{
			api.Logger.Error("WatershedsMod: Failed to create stream map database connection: " + ex.Message);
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
				api.Logger.Error("StreamMap database operation failed: " + ex2.Message);
				throw;
			}
		}
		throw new InvalidOperationException("StreamMap database operation failed after multiple attempts");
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

	public void StoreSmall((int X, int Z) drainCoordinate, byte[] data)
	{
		Store(drainCoordinate, data, "small");
	}

	public byte[] RetrieveSmall((int X, int Z) drainCoordinate)
	{
		return Retrieve(drainCoordinate, "small");
	}

	public void StoreLarge((int X, int Z) drainCoordinate, byte[] data)
	{
		Store(drainCoordinate, data, "large");
	}

	public byte[] RetrieveLarge((int X, int Z) drainCoordinate)
	{
		return Retrieve(drainCoordinate, "large");
	}

	public void StoreMassive((int X, int Z) drainCoordinate, byte[] data)
	{
		Store(drainCoordinate, data, "massive");
	}

	public byte[] RetrieveMassive((int X, int Z) drainCoordinate)
	{
		return Retrieve(drainCoordinate, "massive");
	}

	private void Store((int X, int Z) drainCoordinate, byte[] data, string scale)
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO StreamMapData (Scale, DrainX, DrainZ, Data)\r\n                  VALUES (@Scale, @X, @Z, @Data)", connection);
			sqliteCommand.Parameters.AddWithValue("@Scale", scale);
			sqliteCommand.Parameters.AddWithValue("@X", drainCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", drainCoordinate.Z);
			sqliteCommand.Parameters.AddWithValue("@Data", data);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public void ClearAll()
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("DELETE FROM StreamMapData", connection);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	private byte[] Retrieve((int X, int Z) drainCoordinate, string scale)
	{
		return ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("SELECT Data FROM StreamMapData\r\n                  WHERE Scale = @Scale AND DrainX = @X AND DrainZ = @Z", connection);
			sqliteCommand.Parameters.AddWithValue("@Scale", scale);
			sqliteCommand.Parameters.AddWithValue("@X", drainCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", drainCoordinate.Z);
			using SqliteDataReader sqliteDataReader = sqliteCommand.ExecuteReader();
			if (sqliteDataReader.Read())
			{
				return (!sqliteDataReader.IsDBNull(0)) ? ((byte[])sqliteDataReader[0]) : null;
			}
			return (byte[])null;
		});
	}
}
