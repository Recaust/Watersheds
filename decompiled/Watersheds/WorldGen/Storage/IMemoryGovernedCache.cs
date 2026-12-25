namespace Watersheds.WorldGen.Storage;

public interface IMemoryGovernedCache
{
	string Name { get; }

	long MeasuredBytes { get; }

	long BudgetBytes { get; }

	int EntryCount { get; }

	string ReportDetail { get; }

	long ShedTo(long targetBytes);
}
