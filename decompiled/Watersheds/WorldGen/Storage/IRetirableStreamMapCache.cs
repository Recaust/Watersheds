using System;

namespace Watersheds.WorldGen.Storage;

public interface IRetirableStreamMapCache
{
	ChunkScale MapScale { get; }

	int RetireWhere(Func<(int X, int Z), bool> shouldRetire, int maxToRetire);
}
