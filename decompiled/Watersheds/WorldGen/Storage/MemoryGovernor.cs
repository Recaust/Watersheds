using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Watersheds.Config;

namespace Watersheds.WorldGen.Storage;

public sealed class MemoryGovernor
{
	private readonly List<IMemoryGovernedCache> clientsInShedOrder = new List<IMemoryGovernedCache>();

	private readonly object registrationGate = new object();

	private volatile IMemoryGovernedCache[] clients = Array.Empty<IMemoryGovernedCache>();

	private long shedRequests;

	private long shedBytesAsked;

	private long shedBytesFreed;

	private long shedHeldAtAsk;

	private long shedAsksBiggerThanEverythingHeld;

	public CalculatedCacheSizes Budget { get; }

	public long MeasuredBytes
	{
		get
		{
			long num = 0L;
			IMemoryGovernedCache[] array = clients;
			for (int i = 0; i < array.Length; i++)
			{
				num += SafeMeasure(array[i]);
			}
			return num;
		}
	}

	public ShedActivity Shedding => new ShedActivity
	{
		Requests = Interlocked.Read(in shedRequests),
		BytesAsked = Interlocked.Read(in shedBytesAsked),
		BytesFreed = Interlocked.Read(in shedBytesFreed),
		HeldAtAskBytes = Interlocked.Read(in shedHeldAtAsk),
		AsksBiggerThanEverythingHeld = Interlocked.Read(in shedAsksBiggerThanEverythingHeld)
	};

	public long OverBudgetBytes => Math.Max(0L, MeasuredBytes - Budget.MemoryBudgetBytes);

	public MemoryGovernor(CalculatedCacheSizes budget)
	{
		Budget = budget;
	}

	public void Register(IMemoryGovernedCache client)
	{
		if (client == null)
		{
			return;
		}
		lock (registrationGate)
		{
			clientsInShedOrder.Add(client);
			clients = clientsInShedOrder.ToArray();
		}
	}

	public long TryShed(long bytesWanted)
	{
		if (bytesWanted <= 0)
		{
			return 0L;
		}
		long num = bytesWanted;
		long num2 = 0L;
		IMemoryGovernedCache[] array = clients;
		long measuredBytes = MeasuredBytes;
		Interlocked.Increment(ref shedRequests);
		Interlocked.Add(ref shedBytesAsked, bytesWanted);
		Interlocked.Add(ref shedHeldAtAsk, measuredBytes);
		if (bytesWanted >= measuredBytes)
		{
			Interlocked.Increment(ref shedAsksBiggerThanEverythingHeld);
		}
		for (int i = 0; i < array.Length; i++)
		{
			if (num <= 0)
			{
				break;
			}
			IMemoryGovernedCache memoryGovernedCache = array[i];
			try
			{
				long measuredBytes2 = memoryGovernedCache.MeasuredBytes;
				if (measuredBytes2 > 0)
				{
					long num3 = memoryGovernedCache.ShedTo(Math.Max(0L, measuredBytes2 - num));
					if (num3 > 0)
					{
						num2 += num3;
						num -= num3;
					}
				}
			}
			catch
			{
			}
		}
		Interlocked.Add(ref shedBytesFreed, num2);
		return num2;
	}

	public string BuildReport()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("Memory budget:");
		stringBuilder.AppendLine("--------------");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(66, 2, stringBuilder2);
		handler.AppendLiteral("  Whole budget:              ");
		handler.AppendFormatted(ToMiB(Budget.MemoryBudgetBytes), 8, "F1");
		handler.AppendLiteral(" MiB of ");
		handler.AppendFormatted(Budget.AvailableMemoryMB, "N0");
		handler.AppendLiteral(" MiB available to the process");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
		handler.AppendLiteral("  Held by watershed caches:  ");
		handler.AppendFormatted(ToMiB(MeasuredBytes), 8, "F1");
		handler.AppendLiteral(" MiB");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  cache                       held MiB    budget MiB   entries   detail");
		stringBuilder.AppendLine("  --------------------------  ----------  ----------   -------   ------");
		IMemoryGovernedCache[] array = clients;
		foreach (IMemoryGovernedCache memoryGovernedCache in array)
		{
			try
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(12, 5, stringBuilder2);
				handler.AppendLiteral("  ");
				handler.AppendFormatted<string>(memoryGovernedCache.Name, -26);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(ToMiB(memoryGovernedCache.MeasuredBytes), 10, "F1");
				handler.AppendLiteral("  ");
				handler.AppendFormatted(ToMiB(memoryGovernedCache.BudgetBytes), 10, "F1");
				handler.AppendLiteral("   ");
				handler.AppendFormatted(memoryGovernedCache.EntryCount, 7, "N0");
				handler.AppendLiteral("   ");
				handler.AppendFormatted(memoryGovernedCache.ReportDetail);
				stringBuilder5.AppendLine(ref handler);
			}
			catch
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
				handler.AppendLiteral("  ");
				handler.AppendFormatted<string>(memoryGovernedCache.Name, -26);
				handler.AppendLiteral("  (unavailable)");
				stringBuilder6.AppendLine(ref handler);
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("  (shed order is top to bottom: whatever is cheapest to build again goes first, massive stream maps last)");
		return stringBuilder.ToString();
	}

	private static long SafeMeasure(IMemoryGovernedCache client)
	{
		try
		{
			return client.MeasuredBytes;
		}
		catch
		{
			return 0L;
		}
	}

	private static double ToMiB(long bytes)
	{
		return (double)bytes / 1048576.0;
	}
}
