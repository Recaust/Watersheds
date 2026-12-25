using System;
using System.Collections.Generic;

namespace Watersheds.WorldGen.Storage;

internal sealed class MetadataCacheGroup(long budgetBytes) : IMemoryGovernedCache
{
	private sealed class Member
	{
		public string Label;

		public int PerEntryBytes;

		public Func<int> Count;

		public Func<int> Capacity;

		public Action<int> ShrinkTo;
	}

	private const double MinimumKeepFraction = 0.25;

	private readonly List<Member> members = new List<Member>();

	public string Name => "chunk metadata";

	public long BudgetBytes { get; } = Math.Max(1L, budgetBytes);

	public long MeasuredBytes
	{
		get
		{
			long num = 0L;
			for (int i = 0; i < members.Count; i++)
			{
				num += (long)SafeCount(members[i]) * (long)members[i].PerEntryBytes;
			}
			return num;
		}
	}

	public int EntryCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < members.Count; i++)
			{
				num += SafeCount(members[i]);
			}
			return num;
		}
	}

	public string ReportDetail => $"{members.Count} caches";

	public void Add<TKey, TValue>(string label, BoundedLruDictionary<TKey, TValue> cache, int perEntryBytes) where TKey : IEquatable<TKey>
	{
		if (cache != null)
		{
			members.Add(new Member
			{
				Label = label,
				PerEntryBytes = Math.Max(1, perEntryBytes),
				Count = () => cache.Count,
				Capacity = () => cache.Capacity,
				ShrinkTo = (int target) =>
				{
					cache.Shrink(target);
				}
			});
		}
	}

	public IEnumerable<(string Label, int Count, int Capacity, long Bytes)> Describe()
	{
		for (int i = 0; i < members.Count; i++)
		{
			Member member = members[i];
			int num = SafeCount(member);
			yield return (Label: member.Label, Count: num, Capacity: SafeCapacity(member), Bytes: (long)num * (long)member.PerEntryBytes);
		}
	}

	public long ShedTo(long targetBytes)
	{
		long measuredBytes = MeasuredBytes;
		if (measuredBytes <= targetBytes || measuredBytes <= 0)
		{
			return 0L;
		}
		double num = Math.Clamp((double)Math.Max(0L, targetBytes) / (double)measuredBytes, 0.25, 1.0);
		for (int i = 0; i < members.Count; i++)
		{
			Member member = members[i];
			try
			{
				member.ShrinkTo((int)((double)SafeCount(member) * num));
			}
			catch
			{
			}
		}
		return Math.Max(0L, measuredBytes - MeasuredBytes);
	}

	private static int SafeCount(Member member)
	{
		try
		{
			return member.Count();
		}
		catch
		{
			return 0;
		}
	}

	private static int SafeCapacity(Member member)
	{
		try
		{
			return member.Capacity();
		}
		catch
		{
			return 0;
		}
	}
}
