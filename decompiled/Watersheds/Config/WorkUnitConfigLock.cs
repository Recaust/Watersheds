namespace Watersheds.Config;

public static class WorkUnitConfigLock
{
	private static volatile WorkUnitDefiningValues lockedValues;

	public static WorkUnitDefiningValues Locked => lockedValues;

	public static void LockIn(WorkUnitDefiningValues values)
	{
		lockedValues = values;
	}

	public static void Clear()
	{
		lockedValues = null;
	}
}
