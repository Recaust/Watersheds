using System;
using Watersheds.Profiling;

namespace Watersheds.WorldGen.Storage;

internal interface IRetirableChunkCache
{
	ChunkScale Scale { get; }

	int RetireWhere(Func<(int X, int Z), bool> shouldRetire, int maxToRetire, ChunkDropReason reason);
}
