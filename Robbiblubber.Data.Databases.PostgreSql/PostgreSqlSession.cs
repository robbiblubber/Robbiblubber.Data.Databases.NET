namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds a session of a PostgreSQL server, as <see cref="PostgreSqlActivity"/> has read it from
///          <c>pg_stat_activity</c>.</summary>
public sealed class PostgreSqlSession
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="pid">Process ID.</param>
	private PostgreSqlSession(int pid)
	{
		Pid = pid;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a session from a row of the query of <see cref="PostgreSqlActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the session.</returns>
	internal static PostgreSqlSession _FromRow(object?[] row)
	{
		return new((int) PostgreSqlCatalog._Long(row[0]))
		{
			Database = PostgreSqlCatalog._String(row[1]),
			User = PostgreSqlCatalog._String(row[2]),
			ApplicationName = PostgreSqlCatalog._String(row[3]) ?? string.Empty,
			ClientAddress = PostgreSqlCatalog._String(row[4]),
			ClientHostName = PostgreSqlCatalog._String(row[5]),
			ClientPort = ((row[6] is null) ? null : (int) PostgreSqlCatalog._Long(row[6])),
			BackendType = PostgreSqlCatalog._String(row[7]) ?? string.Empty,
			State = PostgreSqlCatalog._String(row[8]),
			WaitEventType = PostgreSqlCatalog._String(row[9]),
			WaitEvent = PostgreSqlCatalog._String(row[10]),
			Query = PostgreSqlCatalog._String(row[11]) ?? string.Empty,
			BlockedBy = PostgreSqlCatalog._Strings(row[12]).Select(m => int.Parse(m, System.Globalization.CultureInfo.InvariantCulture)).ToList(),
			BackendStart = _Date(row[13]),
			TransactionStart = _Date(row[14]),
			QueryStart = _Date(row[15]),
			StateChange = _Date(row[16]),
			SessionDuration = _Duration(row[17]),
			TransactionDuration = _Duration(row[18]),
			QueryDuration = _Duration(row[19]),
			StateDuration = _Duration(row[20]),
			IsCurrentDatabase = PostgreSqlCatalog._Bool(row[21]),
			TransactionId = PostgreSqlCatalog._String(row[22]),
			TransactionXmin = PostgreSqlCatalog._String(row[23])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a time as local time.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the local time, NULL for NULL.</returns>
	private static DateTime? _Date(object? value)
	{
		return value switch
		{
			DateTime d => ((d.Kind == DateTimeKind.Utc) ? d.ToLocalTime() : d),
			DateTimeOffset o => o.LocalDateTime,
			_ => null
		};
	}


	/// <summary>Gets a duration from seconds.</summary>
	/// <param name="value">Value: seconds.</param>
	/// <returns>Returns the duration, never negative; NULL for NULL.</returns>
	private static TimeSpan? _Duration(object? value)
	{
		if(value is null) { return null; }
		return TimeSpan.FromSeconds(Math.Max(0, Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the process ID.</summary>
	public int Pid
	{
		get;
	}


	/// <summary>Gets the database, NULL for background processes without one.</summary>
	public string? Database
	{
		get; private init;
	}


	/// <summary>Gets the user, NULL for background processes without one.</summary>
	public string? User
	{
		get; private init;
	}


	/// <summary>Gets the application name, empty if the client has set none.</summary>
	public string ApplicationName
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the IP address of the client, NULL for a Unix socket or a background process.</summary>
	public string? ClientAddress
	{
		get; private init;
	}


	/// <summary>Gets the host name of the client, NULL unless the server resolves host names (<c>log_hostname</c>).</summary>
	public string? ClientHostName
	{
		get; private init;
	}


	/// <summary>Gets the TCP port of the client, NULL if not known; -1 for a Unix socket.</summary>
	public int? ClientPort
	{
		get; private init;
	}


	/// <summary>Gets the client as it is shown: host name or address and port, <c>local</c> for a Unix socket, empty for a
	///          background process.</summary>
	public string Client
	{
		get
		{
			if(ClientPort == -1) { return "local"; }
			string host = (ClientHostName ?? ClientAddress ?? string.Empty);
			return (((host.Length > 0) && (ClientPort is int port)) ? (host + ":" + port.ToString(System.Globalization.CultureInfo.InvariantCulture)) : host);
		}
	}


	/// <summary>Gets the type of the process, for example <c>client backend</c> or <c>autovacuum worker</c>.</summary>
	public string BackendType
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the state: <c>active</c>, <c>idle</c>, <c>idle in transaction</c>, <c>idle in transaction (aborted)</c>,
	///          <c>fastpath function call</c> or <c>disabled</c>; NULL if the server does not show it.</summary>
	public string? State
	{
		get; private init;
	}


	/// <summary>Gets the type of the event the session waits for, for example <c>Lock</c> or <c>Client</c>; NULL if it does not
	///          wait.</summary>
	public string? WaitEventType
	{
		get; private init;
	}


	/// <summary>Gets the event the session waits for, for example <c>transactionid</c>; NULL if it does not wait.</summary>
	public string? WaitEvent
	{
		get; private init;
	}


	/// <summary>Gets the wait as it is shown, for example <c>Lock: transactionid</c>; empty if the session does not wait.</summary>
	public string Wait
	{
		get { return ((WaitEventType is null) ? string.Empty : ((WaitEvent is null) ? WaitEventType : (WaitEventType + ": " + WaitEvent))); }
	}


	/// <summary>Gets the current query, or the last one of an idle session; empty if there is none.</summary>
	public string Query
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the process IDs of the sessions that hold locks this session waits for; empty if it does not wait for a lock.</summary>
	public IReadOnlyList<int> BlockedBy
	{
		get; private init;
	} = [];


	/// <summary>Gets the number of locks of the session in the snapshot.</summary>
	public int LockCount
	{
		get; internal set;
	}


	/// <summary>Gets the local time the session has started.</summary>
	public DateTime? BackendStart
	{
		get; private init;
	}


	/// <summary>Gets the local time the current transaction has started, NULL if there is none.</summary>
	public DateTime? TransactionStart
	{
		get; private init;
	}


	/// <summary>Gets the local time the current (or last) query has started, NULL if there is none.</summary>
	public DateTime? QueryStart
	{
		get; private init;
	}


	/// <summary>Gets the local time the state has changed last.</summary>
	public DateTime? StateChange
	{
		get; private init;
	}


	/// <summary>Gets how long the session is open.</summary>
	public TimeSpan? SessionDuration
	{
		get; private init;
	}


	/// <summary>Gets how long the current transaction is running, NULL if there is none.</summary>
	public TimeSpan? TransactionDuration
	{
		get; private init;
	}


	/// <summary>Gets how long the current (or last) query is running, NULL if there is none.</summary>
	public TimeSpan? QueryDuration
	{
		get; private init;
	}


	/// <summary>Gets how long the session is in its state.</summary>
	public TimeSpan? StateDuration
	{
		get; private init;
	}


	/// <summary>Gets if the session is connected to the database of the connection.</summary>
	public bool IsCurrentDatabase
	{
		get; private init;
	}


	/// <summary>Gets the transaction ID of the session, NULL if it has none (yet).</summary>
	public string? TransactionId
	{
		get; private init;
	}


	/// <summary>Gets the oldest transaction ID the session still sees (its <c>xmin</c> horizon), NULL if none.</summary>
	public string? TransactionXmin
	{
		get; private init;
	}


	/// <summary>Gets if the session is idle in a transaction, which holds its locks and keeps VACUUM from removing rows.</summary>
	public bool IsIdleInTransaction
	{
		get { return (State?.StartsWith("idle in transaction", StringComparison.Ordinal) ?? false); }
	}


	/// <summary>Gets if the session is a client session, not a background process.</summary>
	public bool IsClient
	{
		get { return (BackendType == "client backend"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (Pid.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (User ?? BackendType) + " " + (State ?? string.Empty)).TrimEnd();
	}
}
