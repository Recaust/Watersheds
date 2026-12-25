using System;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;
using Vintagestory.API.Common;

namespace Watersheds.WorldGen.Storage;

public class StreamInfluenceDatabase
{
	private readonly string dbPath;

	private readonly ICoreAPI api;

	public StreamInfluenceDatabase(ICoreAPI api, string databaseName = "StreamInfluenceDatabase.sqlite")
	{
		this.api = api;
		string orCreateDataPath = api.GetOrCreateDataPath(Path.Combine("ModData", api.World.SavegameIdentifier, "Watersheds"));
		dbPath = Path.Combine(orCreateDataPath, databaseName);
		SetupTable();
	}

	private SqliteConnection GetConnection()
	{
		SqliteConnection sqliteConnection = new SqliteConnection("Data Source=" + dbPath + ";Cache=Shared;Pooling=true;");
		sqliteConnection.Open();
		using SqliteCommand sqliteCommand = new SqliteCommand(SqliteAccessPolicy.PerConnectionPragmas, sqliteConnection);
		sqliteCommand.ExecuteNonQuery();
		return sqliteConnection;
	}

	private void SetupTable()
	{
		try
		{
			SqliteConnection sqliteConnection = new SqliteConnection("Data Source=" + dbPath + ";Cache=Shared;");
			sqliteConnection.Open();
			using (SqliteCommand sqliteCommand = new SqliteCommand("PRAGMA journal_mode=WAL;", sqliteConnection))
			{
				sqliteCommand.ExecuteNonQuery();
			}
			using (SqliteCommand sqliteCommand2 = new SqliteCommand("PRAGMA synchronous=NORMAL;", sqliteConnection))
			{
				sqliteCommand2.ExecuteNonQuery();
			}
			using SqliteCommand sqliteCommand3 = new SqliteCommand("CREATE TABLE IF NOT EXISTS StreamInfluence (\r\n                    ChunkX INTEGER,\r\n                    ChunkZ INTEGER,\r\n                    StreamData BLOB,\r\n                    PRIMARY KEY (ChunkX, ChunkZ)\r\n                )", sqliteConnection);
			sqliteCommand3.ExecuteNonQuery();
		}
		catch (Exception ex)
		{
			api.Logger.Error("WatershedsMod: Failed to create stream influence database connection: " + ex.Message);
			throw;
		}
	}

	private T ExecuteWithRetry<T>(System.Func<SqliteConnection, T> operation)
	{
		for (int i = 0; i < 3; i++)
		{
			using SqliteConnection arg = GetConnection();
			try
			{
				return operation(arg);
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
				api.Logger.Error("Stream influence database operation failed: " + ex2.Message);
				throw;
			}
		}
		throw new InvalidOperationException("Stream influence database operation failed after multiple attempts");
	}

	public void StoreStreamInfluence((int X, int Z) chunkCoordinate, byte[] data)
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("INSERT OR REPLACE INTO StreamInfluence (ChunkX, ChunkZ, StreamData)\r\n                  VALUES (@X, @Z, @Data)", connection);
			sqliteCommand.Parameters.AddWithValue("@X", chunkCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", chunkCoordinate.Z);
			sqliteCommand.Parameters.AddWithValue("@Data", data);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public byte[] RetrieveStreamInfluence((int X, int Z) chunkCoordinate)
	{
		return ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("SELECT StreamData FROM StreamInfluence\r\n                  WHERE ChunkX = @X AND ChunkZ = @Z", connection);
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

	public void DeleteStreamInfluence((int X, int Z) chunkCoordinate)
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("DELETE FROM StreamInfluence\r\n              WHERE ChunkX = @X AND ChunkZ = @Z", connection);
			sqliteCommand.Parameters.AddWithValue("@X", chunkCoordinate.X);
			sqliteCommand.Parameters.AddWithValue("@Z", chunkCoordinate.Z);
			sqliteCommand.ExecuteNonQuery();
			return true;
		});
	}

	public void ClearAllStreamInfluence()
	{
		ExecuteWithRetry((SqliteConnection connection) =>
		{
			using SqliteCommand sqliteCommand = new SqliteCommand("DELETE FROM StreamInfluence", connection);
			int value = sqliteCommand.ExecuteNonQuery();
			api.Logger.Notification($"WatershedsMod: Cleared {value} stream influence entries from database");
			return true;
		});
	}
}
