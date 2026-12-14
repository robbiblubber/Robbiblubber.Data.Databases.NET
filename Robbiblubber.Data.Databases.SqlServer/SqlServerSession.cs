namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;



/// <summary>This class holds a session of a SQL Server, as <see cref="SqlServerActivity"/> has read it from
///          <c>sys.dm_exec_sessions</c>, with its current request (<c>sys.dm_exec_requests</c>) and its connection
///          (<c>sys.dm_exec_connections</c>).</summary>
public sealed class SqlServerSession
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">Session ID.</param>
	private SqlServerSession(int id)
	{
		Id = id;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a session from a row of the query of <see cref="SqlServerActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the session.</returns>
	internal static SqlServerSession _FromRow(object?[] row)
	{
		long? blocking = SqlServerCatalog._Long(row[17]);
		return new((int) (SqlServerCatalog._Long(row[0]) ?? 0))
		{
			Login = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[1])),
			Host = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[2])),
			Program = (SqlServerCatalog._String(row[3])?.Trim() ?? string.Empty),
			SessionStatus = (SqlServerCatalog._String(row[4]) ?? string.Empty),
			IsUserProcess = SqlServerCatalog._Bool(row[5]),
			LoginTime = (row[6] as DateTime?),
			Database = SqlServerCatalog._String(row[7]),
			OpenTransactions = (int) (SqlServerCatalog._Long(row[8]) ?? 0),
			ClientAddress = SqlServerCatalog._String(row[9]),
			ClientPort = (int?) SqlServerCatalog._Long(row[10]),
			RequestStatus = SqlServerCatalog._String(row[11]),
			Command = SqlServerCatalog._String(row[12]),
			StateDuration = _Duration(row[13]),
			WaitType = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[14])),
			WaitDuration = _Duration(row[15]),
			WaitResource = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[16])),
			BlockingSession = ((blocking is long b and > 0) ? (int) b : null),
			CpuTime = _Duration(row[18]),
			PercentComplete = ((row[19] is null) ? null : Convert.ToDouble(row[19], CultureInfo.InvariantCulture)),
			TransactionStart = (row[20] as DateTime?),
			TransactionDuration = _Duration(row[21]),
			Query = (SqlServerCatalog._String(row[22]) ?? string.Empty),
			HostProcess = (int?) SqlServerCatalog._Long(row[23])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a duration from milliseconds.</summary>
	/// <param name="value">Value: milliseconds.</param>
	/// <returns>Returns the duration, never negative; NULL for NULL.</returns>
	private static TimeSpan? _Duration(object? value)
	{
		if(SqlServerCatalog._Long(value) is not long ms) { return null; }
		return TimeSpan.FromMilliseconds(Math.Max(0, ms));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the session ID, which <c>KILL</c> takes.</summary>
	public int Id
	{
		get;
	}


	/// <summary>Gets the login, NULL for system processes without one.</summary>
	public string? Login
	{
		get; private init;
	}


	/// <summary>Gets the machine of the client.</summary>
	public string? Host
	{
		get; private init;
	}


	/// <summary>Gets the process ID of the client on its machine, NULL if not known.</summary>
	public int? HostProcess
	{
		get; private init;
	}


	/// <summary>Gets the program of the client (the application name of the connection), for example <c>rqoon</c>.</summary>
	public string Program
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the status of the session: <c>running</c>, <c>sleeping</c>, <c>dormant</c> or <c>preconnect</c>.</summary>
	public string SessionStatus
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the status of the current request, for example <c>running</c>, <c>runnable</c> or <c>suspended</c>; NULL if
	///          the session has no request.</summary>
	public string? RequestStatus
	{
		get; private init;
	}


	/// <summary>Gets the status as it is shown: the status of the request, otherwise the status of the session.</summary>
	public string Status
	{
		get { return (RequestStatus ?? SessionStatus); }
	}


	/// <summary>Gets if the session is a user session, not a system process.</summary>
	public bool IsUserProcess
	{
		get; private init;
	}


	/// <summary>Gets if the session executes a request.</summary>
	public bool IsActive
	{
		get { return (RequestStatus is not null); }
	}


	/// <summary>Gets the time of the login.</summary>
	public DateTime? LoginTime
	{
		get; private init;
	}


	/// <summary>Gets the current database of the session or its request.</summary>
	public string? Database
	{
		get; private init;
	}


	/// <summary>Gets the number of open transactions of the session.</summary>
	public int OpenTransactions
	{
		get; private init;
	}


	/// <summary>Gets the network address of the client, NULL for sessions without connection.</summary>
	public string? ClientAddress
	{
		get; private init;
	}


	/// <summary>Gets the port of the client, NULL if not known.</summary>
	public int? ClientPort
	{
		get; private init;
	}


	/// <summary>Gets the client as it is shown: the machine, otherwise the address, with the port; empty if not known.</summary>
	public string Client
	{
		get
		{
			string machine = (Host ?? ClientAddress ?? string.Empty);
			return (((machine.Length > 0) && (Host is null) && (ClientPort is int port and > 0)) ? (machine + ":" + port.ToString(CultureInfo.InvariantCulture)) : machine);
		}
	}


	/// <summary>Gets the command of the current request, for example <c>SELECT</c> or <c>AWAITING COMMAND</c>.</summary>
	public string? Command
	{
		get; private init;
	}


	/// <summary>Gets the time since the status changed: for active sessions, how long the current request runs; for others, how
	///          long they are idle.</summary>
	public TimeSpan? StateDuration
	{
		get; private init;
	}


	/// <summary>Gets the type of the wait of the current request, for example <c>LCK_M_X</c>; NULL if it does not wait.</summary>
	public string? WaitType
	{
		get; private init;
	}


	/// <summary>Gets how long the current request waits.</summary>
	public TimeSpan? WaitDuration
	{
		get; private init;
	}


	/// <summary>Gets the resource the request waits for, for example <c>KEY: 5:72057594043236352 (8194443284a0)</c>.</summary>
	public string? WaitResource
	{
		get; private init;
	}


	/// <summary>Gets if the request waits.</summary>
	public bool IsWaiting
	{
		get { return (WaitType is not null); }
	}


	/// <summary>Gets the wait as it is shown, for example <c>LCK_M_X (KEY: 5:72057594043236352 (8194443284a0))</c>; empty if the
	///          request does not wait.</summary>
	public string Wait
	{
		get { return ((WaitType is null) ? string.Empty : ((WaitResource is null) ? WaitType : (WaitType + " (" + WaitResource + ")"))); }
	}


	/// <summary>Gets the session that blocks this one directly, NULL if it is not blocked.</summary>
	public int? BlockingSession
	{
		get; private init;
	}


	/// <summary>Gets the CPU time of the current request.</summary>
	public TimeSpan? CpuTime
	{
		get; private init;
	}


	/// <summary>Gets how far the current request is, for example for <c>BACKUP</c>, <c>DBCC</c> or <c>ROLLBACK</c>; NULL for
	///          other requests.</summary>
	public double? PercentComplete
	{
		get; private init;
	}


	/// <summary>Gets the start of the oldest open transaction, NULL if there is none.</summary>
	public DateTime? TransactionStart
	{
		get; private init;
	}


	/// <summary>Gets how long the oldest open transaction runs, NULL if there is none.</summary>
	public TimeSpan? TransactionDuration
	{
		get; private init;
	}


	/// <summary>Gets the current statement, or the last batch of an idle session; empty if it is not known.</summary>
	public string Query
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the number of locks of the session in the snapshot.</summary>
	public int LockCount
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Id.ToString(CultureInfo.InvariantCulture) + " " + (Login ?? Program) + " (" + Status + ")";
	}
}
