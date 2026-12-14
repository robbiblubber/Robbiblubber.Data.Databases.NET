namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;



/// <summary>This class represents a process (connection) of a server of the MySQL family in a snapshot of the process list
///          (<see cref="MySqlBaseProcessList"/>).</summary>
public sealed class MySqlBaseProcess
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Commands of the processes of the server itself.</summary>
	private static readonly HashSet<string> _SystemCommands = new(["Daemon", "Binlog Dump", "Binlog Dump GTID", "Slave_IO", "Slave_SQL", "Slave_worker"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Users of the processes of the server itself.</summary>
	private static readonly HashSet<string> _SystemUsers = new(["system user", "event_scheduler"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private MySqlBaseProcess()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a process from a row of the process list.</summary>
	/// <param name="row">Row: ID, user, host, database, command, time in seconds, state, query, time in milliseconds and progress
	///                   (NULL on MySQL).</param>
	/// <returns>Returns the process.</returns>
	internal static MySqlBaseProcess _FromRow(object?[] row)
	{
		double? ms = ((row[8] is null) ? null : Convert.ToDouble(row[8], CultureInfo.InvariantCulture));
		double? progress = ((row[9] is null) ? null : Convert.ToDouble(row[9], CultureInfo.InvariantCulture));
		return new MySqlBaseProcess()
		{
			Id = (MySqlBaseCatalog._Long(row[0]) ?? 0),
			User = (MySqlBaseCatalog._String(row[1]) ?? string.Empty),
			Host = (MySqlBaseCatalog._String(row[2]) ?? string.Empty),
			Database = MySqlBaseCatalog._String(row[3]),
			Command = (MySqlBaseCatalog._String(row[4]) ?? string.Empty),
			Time = ((ms is double t) ? TimeSpan.FromMilliseconds(t) : TimeSpan.FromSeconds(MySqlBaseCatalog._Long(row[5]) ?? 0)),
			State = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[6])),
			Query = (MySqlBaseCatalog._String(row[7]) ?? string.Empty),
			Progress = (((progress is double p) && (p > 0)) ? p : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the transaction of the process.</summary>
	/// <param name="row">Row of <c>information_schema.INNODB_TRX</c>: thread, state, start, duration in seconds, locked rows and
	///                   modified rows.</param>
	internal void _SetTransaction(object?[] row)
	{
		TransactionState = MySqlBaseCatalog._String(row[1]);
		TransactionStart = ((row[2] is DateTime start) ? start : null);
		TransactionDuration = ((MySqlBaseCatalog._Long(row[3]) is long seconds) ? TimeSpan.FromSeconds(Math.Max(0, seconds)) : null);
		RowsLocked = MySqlBaseCatalog._Long(row[4]);
		RowsModified = MySqlBaseCatalog._Long(row[5]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the ID of the process (connection), which <c>KILL</c> takes.</summary>
	public long Id
	{
		get; private init;
	}


	/// <summary>Gets the user.</summary>
	public string User
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the host of the client with its port, for example <c>10.0.0.5:51234</c>.</summary>
	public string Host
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the selected database, NULL for none.</summary>
	public string? Database
	{
		get; private init;
	}


	/// <summary>Gets the command, for example <c>Query</c> or <c>Sleep</c>.</summary>
	public string Command
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the time the process has been in its current state.</summary>
	/// <remarks>MariaDB reports it in milliseconds, MySQL in seconds.</remarks>
	public TimeSpan Time
	{
		get; private init;
	}


	/// <summary>Gets the state, for example <c>Waiting for table metadata lock</c>; NULL for none.</summary>
	public string? State
	{
		get; private init;
	}


	/// <summary>Gets the running statement, empty for none.</summary>
	public string Query
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the progress of the statement in percent (MariaDB, for example of <c>ALTER TABLE</c>), NULL if it is not
	///          reported.</summary>
	public double? Progress
	{
		get; private init;
	}


	/// <summary>Gets the state of the open InnoDB transaction, for example <c>RUNNING</c> or <c>LOCK WAIT</c>; NULL if the process
	///          has none or it is not known.</summary>
	public string? TransactionState
	{
		get; private set;
	}


	/// <summary>Gets the start of the open InnoDB transaction, NULL if there is none.</summary>
	public DateTime? TransactionStart
	{
		get; private set;
	}


	/// <summary>Gets how long the open InnoDB transaction has been running, NULL if there is none.</summary>
	public TimeSpan? TransactionDuration
	{
		get; private set;
	}


	/// <summary>Gets the number of rows locked by the open transaction, NULL if there is none.</summary>
	public long? RowsLocked
	{
		get; private set;
	}


	/// <summary>Gets the number of rows modified by the open transaction, NULL if there is none.</summary>
	public long? RowsModified
	{
		get; private set;
	}


	/// <summary>Gets the IDs of the processes that hold the locks this process waits for.</summary>
	public IReadOnlyList<long> BlockedBy
	{
		get; internal set;
	} = [];


	/// <summary>Gets if the process is idle (command <c>Sleep</c>).</summary>
	public bool IsIdle
	{
		get { return Command.Equals("Sleep", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets if the process belongs to the server itself, for example the event scheduler or a replication thread.</summary>
	public bool IsSystem
	{
		get { return (_SystemCommands.Contains(Command) || _SystemUsers.Contains(User)); }
	}
}
