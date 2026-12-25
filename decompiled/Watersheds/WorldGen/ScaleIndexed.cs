using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen;

public sealed class ScaleIndexed<T>
{
	private readonly T[] values;

	public T this[ChunkScale scale] => values[(int)scale];

	public IReadOnlyList<T> All => values;

	public ScaleIndexed(Func<ChunkScale, T> factory)
	{
		ArgumentNullException.ThrowIfNull(factory, "factory");
		values = new T[3];
		for (int i = 0; i < 3; i++)
		{
			values[i] = factory((ChunkScale)i);
		}
	}
}
