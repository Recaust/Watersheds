using System;
using Microsoft.Data.Sqlite;

namespace Watersheds.WorldGen.Storage;

internal static class SqliteAccessPolicy
{
	public const int BusyTimeoutMs = 5000;

	public const int MaxLockRetries = 3;

	public const int LockRetrySleepMs = 25;

	public static readonly string PerConnectionPragmas = $"PRAGMA synchronous=NORMAL; PRAGMA busy_timeout={5000};";

	private const int SqliteBusy = 5;

	private const int SqliteLocked = 6;

	public static bool IsTransientLockError(SqliteException ex)
	{
		int sqliteErrorCode = ex.SqliteErrorCode;
		if ((uint)(sqliteErrorCode - 5) > 1u)
		{
			return ex.Message.Contains("database is locked", StringComparison.Ordinal);
		}
		return true;
	}
}
