namespace Robbiblubber.Data.Databases;



/// <summary>This class implements the transaction log of an interpreter: the statements that have changed the database in
///          transactions, the savepoints, and how the transactions have ended.</summary>
/// <remarks><para>The interpreter (<see cref="ISqlInterpreter.TransactionLog"/>) records successful statements that are executed
///          while a transaction is open and are neither queries nor client commands; statements that only return rows (for
///          example <c>PRAGMA</c> or <c>EXPLAIN</c>) are left out. <c>SAVEPOINT</c>, <c>ROLLBACK TO</c> and <c>RELEASE</c> are
///          recorded as savepoints; committing and rolling back add an end entry, if the transaction has entries.</para>
///          <para>Only what the interpreter has executed is recorded, not what triggers or other sessions do.</para>
///          <para>The log can be used on any thread; <see cref="Changed"/> is raised on the thread that has changed it.</para></remarks>
public sealed class SqlTransactionLog
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Entries.</summary>
	private readonly List<SqlTransactionLogEntry> _Entries = [];

	/// <summary>Lock.</summary>
	private readonly object _Lock = new();

	/// <summary>Number of the last change.</summary>
	private int _Number = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when entries have been added or removed or their state has changed.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the entries, the oldest first.</summary>
	/// <remarks>The list is a copy.</remarks>
	public IReadOnlyList<SqlTransactionLogEntry> Entries
	{
		get { lock(_Lock) { return _Entries.ToArray(); } }
	}


	/// <summary>Gets the number of changes of the open transaction that have not been undone.</summary>
	public int OpenCount
	{
		get { lock(_Lock) { return _Entries.Count(m => (m.Kind == SqlTransactionLogEntryKind.CHANGE) && (m.State == SqlTransactionLogEntryState.OPEN)); } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the entries of transactions that have ended; the entries of the open transaction stay.</summary>
	public void Clear()
	{
		lock(_Lock)
		{
			int last = _LastEnd();
			if(last < 0) return;
			_Entries.RemoveRange(0, (last + 1));
		}
		_OnChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a change.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="time">Time the statement has been executed.</param>
	/// <param name="rowsAffected">Number of rows affected, NULL if unknown.</param>
	/// <param name="bindValues">Bind variables the statement has been executed with.</param>
	internal void _AddChange(SqlStatement statement, DateTimeOffset time, long? rowsAffected, IReadOnlyList<SqlBindVariable>? bindValues)
	{
		lock(_Lock) { _Entries.Add(new(SqlTransactionLogEntryKind.CHANGE, ++_Number, statement, time, rowsAffected, bindValues, null, null)); }
		_OnChanged();
	}


	/// <summary>Adds a savepoint.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="time">Time.</param>
	/// <param name="name">Name of the savepoint.</param>
	internal void _AddSavepoint(SqlStatement statement, DateTimeOffset time, string name)
	{
		lock(_Lock) { _Entries.Add(new(SqlTransactionLogEntryKind.SAVEPOINT, 0, statement, time, null, null, name, null)); }
		_OnChanged();
	}


	/// <summary>Undoes the changes after a savepoint (<c>ROLLBACK TO</c>); the savepoint stays, savepoints after it are undone as
	///          well.</summary>
	/// <param name="name">Name of the savepoint.</param>
	/// <returns>Returns TRUE if the savepoint has been found, otherwise FALSE.</returns>
	internal bool _RollbackTo(string name)
	{
		lock(_Lock)
		{
			int i = _FindSavepoint(name);
			if(i < 0) { return false; }

			for(int k = (i + 1); k < _Entries.Count; k++)
			{
				if(_Entries[k].State == SqlTransactionLogEntryState.OPEN) { _Entries[k].State = SqlTransactionLogEntryState.UNDONE; }
			}
		}
		_OnChanged();
		return true;
	}


	/// <summary>Releases a savepoint and the savepoints after it (<c>RELEASE</c>); the changes stay in the transaction.</summary>
	/// <param name="name">Name of the savepoint.</param>
	/// <returns>Returns TRUE if the savepoint has been found, otherwise FALSE.</returns>
	internal bool _Release(string name)
	{
		lock(_Lock)
		{
			int i = _FindSavepoint(name);
			if(i < 0) { return false; }

			for(int k = i; k < _Entries.Count; k++)
			{
				if((_Entries[k].Kind == SqlTransactionLogEntryKind.SAVEPOINT) && (_Entries[k].State == SqlTransactionLogEntryState.OPEN)) { _Entries[k].Released = true; }
			}
		}
		_OnChanged();
		return true;
	}


	/// <summary>Ends the open transaction: its changes and savepoints get the state of the end, and an end entry is added.</summary>
	/// <param name="end">How the transaction has ended.</param>
	/// <param name="time">Time.</param>
	/// <param name="statement">Statement that has ended the transaction, NULL if none.</param>
	/// <remarks>Nothing is added if the open transaction has no entries.</remarks>
	internal void _End(SqlTransactionEnd end, DateTimeOffset time, SqlStatement? statement = null)
	{
		lock(_Lock)
		{
			int first = (_LastEnd() + 1);
			if(first >= _Entries.Count) return;

			SqlTransactionLogEntry e = new(SqlTransactionLogEntryKind.END, 0, statement, time, null, null, null, end);
			for(int k = first; k < _Entries.Count; k++)
			{
				if(_Entries[k].State == SqlTransactionLogEntryState.OPEN) { _Entries[k].State = e.State; }
			}
			_Entries.Add(e);
		}
		_OnChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of the last end entry.</summary>
	/// <returns>Returns the index, -1 if there is none.</returns>
	private int _LastEnd()
	{
		return _Entries.FindLastIndex(m => m.Kind == SqlTransactionLogEntryKind.END);
	}


	/// <summary>Finds the last savepoint of the open transaction with a name that has neither been released nor undone.</summary>
	/// <param name="name">Name, compared ignoring case.</param>
	/// <returns>Returns the index, -1 if there is none.</returns>
	private int _FindSavepoint(string name)
	{
		int first = (_LastEnd() + 1);
		for(int i = (_Entries.Count - 1); i >= first; i--)
		{
			SqlTransactionLogEntry e = _Entries[i];
			if((e.Kind == SqlTransactionLogEntryKind.SAVEPOINT) && (e.State == SqlTransactionLogEntryState.OPEN) && (!e.Released) &&
			   string.Equals(e.Savepoint, name, StringComparison.OrdinalIgnoreCase)) { return i; }
		}
		return -1;
	}


	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	private void _OnChanged()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}
}
