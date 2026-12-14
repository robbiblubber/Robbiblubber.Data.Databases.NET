namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an entry of a <see cref="SqlTransactionLog"/>: a change, a savepoint or the end of a
///          transaction.</summary>
/// <remarks>The state of changes and savepoints changes when the transaction goes on; the log raises
///          <see cref="SqlTransactionLog.Changed"/> then.</remarks>
public sealed class SqlTransactionLogEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>State.</summary>
	private volatile SqlTransactionLogEntryState _State = SqlTransactionLogEntryState.OPEN;

	/// <summary>Determines if the savepoint has been released.</summary>
	private volatile bool _Released = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind.</param>
	/// <param name="number">Number of the change, 0 for other entries.</param>
	/// <param name="statement">Statement, NULL for the end of a transaction that has not been ended by a statement.</param>
	/// <param name="time">Time.</param>
	/// <param name="rowsAffected">Number of rows affected by a change, NULL if unknown.</param>
	/// <param name="bindValues">Bind variables a change has been executed with.</param>
	/// <param name="savepoint">Name of a savepoint, NULL for other entries.</param>
	/// <param name="end">How a transaction has ended, NULL for other entries.</param>
	internal SqlTransactionLogEntry(SqlTransactionLogEntryKind kind, int number, SqlStatement? statement, DateTimeOffset time, long? rowsAffected,
									IReadOnlyList<SqlBindVariable>? bindValues, string? savepoint, SqlTransactionEnd? end)
	{
		Kind = kind;
		Number = number;
		Statement = statement;
		Time = time;
		RowsAffected = rowsAffected;
		BindValues = (bindValues ?? []);
		Savepoint = savepoint;
		End = end;
		if(end is not null) { _State = ((end is SqlTransactionEnd.COMMITTED or SqlTransactionEnd.DDL_COMMITTED) ? SqlTransactionLogEntryState.COMMITTED : SqlTransactionLogEntryState.ROLLED_BACK); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the entry.</summary>
	public SqlTransactionLogEntryKind Kind { get; }


	/// <summary>Gets the number of a change, counted from 1 in the log; 0 for savepoints and ends.</summary>
	public int Number { get; }


	/// <summary>Gets the statement, NULL for the end of a transaction that has not been ended by a statement (for example Commit
	///          in the menu).</summary>
	public SqlStatement? Statement { get; }


	/// <summary>Gets the time the statement has been executed or the transaction has ended.</summary>
	public DateTimeOffset Time { get; }


	/// <summary>Gets the number of rows a change has affected, NULL if it is not known (for example for DDL).</summary>
	public long? RowsAffected { get; }


	/// <summary>Gets the bind variables a change has been executed with.</summary>
	public IReadOnlyList<SqlBindVariable> BindValues { get; }


	/// <summary>Gets the name of a savepoint, NULL for other entries.</summary>
	public string? Savepoint { get; }


	/// <summary>Gets how the transaction has ended, NULL for changes and savepoints.</summary>
	public SqlTransactionEnd? End { get; }


	/// <summary>Gets the state of the entry.</summary>
	public SqlTransactionLogEntryState State
	{
		get { return _State; }
		internal set { _State = value; }
	}


	/// <summary>Gets if a savepoint has been released (<c>RELEASE</c>); its changes stay in the transaction.</summary>
	public bool Released
	{
		get { return _Released; }
		internal set { _Released = value; }
	}
}
