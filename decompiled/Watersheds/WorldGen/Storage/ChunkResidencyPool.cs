using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.Storage;

internal sealed class ChunkResidencyPool(long budgetBytes)
{
	private readonly List<Func<long>> contributors = new List<Func<long>>();

	private readonly object gate = new object();

	private volatile Func<long>[] snapshot = Array.Empty<Func<long>>();

	public long BudgetBytes { get; } = Math.Max(1L, budgetBytes);

	public long TotalBytes
	{
		get
		{
			long num = 0L;
			Func<long>[] array = snapshot;
			for (int i = 0; i < array.Length; i++)
			{
				try
				{
					num += array[i]();
				}
				catch
				{
				}
			}
			return Math.Max(0L, num);
		}
	}

	public bool IsOverBudget => TotalBytes > BudgetBytes;

	public long OverBudgetBytes => Math.Max(0L, TotalBytes - BudgetBytes);

	public void AddContributor(Func<long> measuredBytes)
	{
		if (measuredBytes == null)
		{
			return;
		}
		lock (gate)
		{
			contributors.Add(measuredBytes);
			snapshot = contributors.ToArray();
		}
	}

	public long TargetFor(long myBytes)
	{
		long overBudgetBytes = OverBudgetBytes;
		if (overBudgetBytes <= 0 || myBytes <= 0)
		{
			return Math.Max(0L, myBytes);
		}
		long totalBytes = TotalBytes;
		if (totalBytes <= 0)
		{
			return myBytes;
		}
		return Math.Max(0L, myBytes - (long)((double)overBudgetBytes * ((double)myBytes / (double)totalBytes)));
	}

	public long ShareOfBudget(long myBytes)
	{
		long totalBytes = TotalBytes;
		if (totalBytes <= 0 || myBytes <= 0)
		{
			return BudgetBytes / 3;
		}
		return (long)((double)BudgetBytes * ((double)myBytes / (double)totalBytes));
	}
}
