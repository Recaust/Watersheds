using System;

namespace Watersheds.WorldGen.Storage;

public abstract class LockAble<TSelf> where TSelf : LockAble<TSelf>
{
	protected TResult WithLock<TResult>(object _Lock, Func<TResult> action)
	{
		lock (_Lock)
		{
			return action();
		}
	}

	protected TResult WithLock<TResult>(object _Lock, Func<TSelf, TResult> action)
	{
		lock (_Lock)
		{
			return action((TSelf)this);
		}
	}

	protected void WithLock(object _Lock, Action action)
	{
		lock (_Lock)
		{
			action();
		}
	}

	protected void WithLock(object _Lock, Action<TSelf> action)
	{
		lock (_Lock)
		{
			action((TSelf)this);
		}
	}
}
