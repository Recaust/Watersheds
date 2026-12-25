using System;

namespace Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;

public sealed class ScaleWorkUnitLayout
{
	public ChunkScale Scale { get; }

	public StageBlock[] Blocks { get; }

	public int First { get; }

	public int Last { get; }

	public bool IsEmpty => Last < First;

	public ScaleWorkUnitLayout(ChunkScale scale, StageBlock[] blocks, int first, int last)
	{
		Scale = scale;
		Blocks = blocks;
		First = first;
		Last = last;
	}

	public static ScaleWorkUnitLayout Empty(ChunkScale scale, int cursor)
	{
		return new ScaleWorkUnitLayout(scale, Array.Empty<StageBlock>(), cursor, cursor - 1);
	}

	public bool Contains(int workUnit)
	{
		if (!IsEmpty && workUnit >= First)
		{
			return workUnit <= Last;
		}
		return false;
	}

	public StageBlock? BlockFor(int workUnit)
	{
		for (int i = 0; i < Blocks.Length; i++)
		{
			if (Blocks[i].Contains(workUnit))
			{
				return Blocks[i];
			}
		}
		return null;
	}

	public StageBlock? BlockFor(StageKind kind)
	{
		for (int i = 0; i < Blocks.Length; i++)
		{
			if (Blocks[i].Kind == kind)
			{
				return Blocks[i];
			}
		}
		return null;
	}

	public int LastUnitOfBlockBefore(StageBlock block)
	{
		for (int i = 0; i < Blocks.Length; i++)
		{
			if (Blocks[i].Kind == block.Kind)
			{
				if (i != 0)
				{
					return Blocks[i - 1].Last;
				}
				return First - 1;
			}
		}
		throw new ArgumentException($"Block {block.Kind} is not part of scale {Scale}", "block");
	}
}
