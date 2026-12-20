using System;
using System.Threading;

// Centralized execution boundary separating Normal, Sample, and IsolatedTest modes.
// Enforces sample-mode safety at the service/persistence layer so UI gaps can never
// mutate production settings, monitored drives, scheduled tasks, reports, or user files.
internal enum AppExecutionMode
{
	Normal,
	Sample,
	IsolatedTest
}

internal static class AppExecutionContext
{
	private static readonly object Sync = new object();
	private static AppExecutionMode _mode = AppExecutionMode.Normal;
	private static int _generation;
	private static int _blockedOperationCount;
	private static string _lastBlockedOperation = string.Empty;

	internal static event Action<string> BlockedOperationOccurred;

	internal static AppExecutionMode Mode
	{
		get { lock (Sync) { return _mode; } }
	}

	internal static bool IsSampleMode
	{
		get { lock (Sync) { return _mode == AppExecutionMode.Sample; } }
	}

	internal static bool IsProductionWriteAllowed
	{
		get { lock (Sync) { return _mode != AppExecutionMode.Sample; } }
	}

	internal static int Generation
	{
		get { return Volatile.Read(ref _generation); }
	}

	internal static int BlockedOperationCount
	{
		get { return Volatile.Read(ref _blockedOperationCount); }
	}

	internal static string LastBlockedOperation
	{
		get { lock (Sync) { return _lastBlockedOperation; } }
	}

	internal static int EnterSampleMode()
	{
		lock (Sync)
		{
			_mode = AppExecutionMode.Sample;
			return Interlocked.Increment(ref _generation);
		}
	}

	internal static int ExitSampleMode()
	{
		lock (Sync)
		{
			_mode = AppExecutionMode.Normal;
			return Interlocked.Increment(ref _generation);
		}
	}

	internal static void SetModeForTest(AppExecutionMode mode)
	{
		lock (Sync)
		{
			_mode = mode;
			Interlocked.Increment(ref _generation);
		}
	}

	internal static void ResetCounters()
	{
		lock (Sync)
		{
			_blockedOperationCount = 0;
			_lastBlockedOperation = string.Empty;
		}
	}

	// Returns true when the operation is permitted; returns false and records a block when in Sample Mode.
	internal static bool GuardProductionOperation(string operationName, out string reason)
	{
		if (IsSampleMode)
		{
			Interlocked.Increment(ref _blockedOperationCount);
			lock (Sync)
			{
				_lastBlockedOperation = operationName ?? "operation";
			}
			reason = "Blocked in sample data mode: " + (operationName ?? "this action") + " cannot modify real files, settings, or scheduled tasks.";
			Action<string> handler = BlockedOperationOccurred;
			if (handler != null)
				handler(reason);
			return false;
		}
		reason = null;
		return true;
	}

	internal static void RequireProductionOperation(string operationName)
	{
		string reason;
		if (!GuardProductionOperation(operationName, out reason))
			throw new InvalidOperationException(reason);
	}
}
