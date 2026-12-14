namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds a snapshot of the activity of a PostgreSQL server: the sessions (<c>pg_stat_activity</c>) and their
///          locks (<c>pg_locks</c>), and cancels queries and terminates sessions.</summary>
/// <remarks><para>The snapshot is read on the catalog connection, which is left out. Without the role <c>pg_read_all_stats</c> (or
///          superuser) the server hides the query and state of sessions of other roles; their <see cref="PostgreSqlSession.Query"/>
///          is then <c>&lt;insufficient privilege&gt;</c>.</para>
///          <para>Cancelling and terminating the sessions of other roles needs the role <c>pg_signal_backend</c> or superuser;
///          sessions of superusers can only be signalled by superusers.</para></remarks>
public sealed class PostgreSqlActivity
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns and source of the sessions; parameters <c>@idle</c>, <c>@db</c> and <c>@bg</c>.</summary>
	private const string _SESSIONS_SQL = "SELECT a.pid, a.datname::text, a.usename::text, a.application_name, host(a.client_addr), a.client_hostname, a.client_port, " +
										 "a.backend_type, a.state, a.wait_event_type, a.wait_event, a.query, pg_blocking_pids(a.pid), " +
										 "a.backend_start, a.xact_start, a.query_start, a.state_change, " +
										 "EXTRACT(EPOCH FROM now() - a.backend_start)::float8, EXTRACT(EPOCH FROM now() - a.xact_start)::float8, " +
										 "EXTRACT(EPOCH FROM now() - a.query_start)::float8, EXTRACT(EPOCH FROM now() - a.state_change)::float8, " +
										 "a.datname = current_database(), a.backend_xid::text, a.backend_xmin::text " +
										 "FROM pg_stat_activity a WHERE a.pid <> pg_backend_pid() " +
										 "AND (@idle OR a.state IS DISTINCT FROM 'idle') AND ((NOT @db) OR a.datname = current_database()) " +
										 "AND (@bg OR a.backend_type = 'client backend') ORDER BY a.pid";

	/// <summary>Columns and source of the locks.</summary>
	private const string _LOCKS_SQL = "SELECT l.pid, l.locktype, l.mode, l.granted, d.datname::text, " +
									  "CASE WHEN l.relation IS NULL THEN NULL WHEN l.database IN (0, (SELECT oid FROM pg_database WHERE datname = current_database())) " +
									  "THEN l.relation::regclass::text ELSE l.relation::text END, " +
									  "l.page, l.tuple, l.virtualxid, l.transactionid::text, l.classid::bigint, l.objid::bigint, l.objsubid " +
									  "FROM pg_locks l LEFT JOIN pg_database d ON d.oid = l.database WHERE l.pid IS NOT NULL AND l.pid <> pg_backend_pid() " +
									  "ORDER BY l.pid, l.granted, l.locktype, l.mode";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="sessions">Sessions.</param>
	/// <param name="locks">Locks.</param>
	private PostgreSqlActivity(DateTime time, IReadOnlyList<PostgreSqlSession> sessions, IReadOnlyList<PostgreSqlLock> locks)
	{
		Time = time;
		Sessions = sessions;
		Locks = locks;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the activity of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="idle">Determines if idle sessions are read.</param>
	/// <param name="currentDatabase">Determines if only the sessions of the database of the connection are read.</param>
	/// <param name="background">Determines if background processes (autovacuum, WAL writer, …) are read, not only client
	///                          sessions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot; its locks are those of the sessions that have been read.</returns>
	public static async Task<PostgreSqlActivity> LoadAsync(ICatalog catalog, bool idle = true, bool currentDatabase = false, bool background = false,
														   CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		DateTime time = DateTime.Now;

		List<PostgreSqlSession> sessions = [];
		foreach(object?[] i in await cat._QueryAsync(_SESSIONS_SQL, cancellationToken, ("idle", idle), ("db", currentDatabase), ("bg", background)).ConfigureAwait(false))
		{
			sessions.Add(PostgreSqlSession._FromRow(i));
		}

		HashSet<int> pids = sessions.Select(m => m.Pid).ToHashSet();
		List<PostgreSqlLock> locks = [];
		foreach(object?[] i in await cat._QueryAsync(_LOCKS_SQL, cancellationToken).ConfigureAwait(false))
		{
			PostgreSqlLock l = PostgreSqlLock._FromRow(i);
			if(pids.Contains(l.Pid)) { locks.Add(l); }
		}
		foreach(PostgreSqlSession i in sessions) { i.LockCount = locks.Count(m => m.Pid == i.Pid); }

		return new PostgreSqlActivity(time, sessions, locks);
	}


	/// <summary>Cancels the current query of a session (<c>pg_cancel_backend</c>).</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="pid">Process ID of the session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the signal has been sent, FALSE if the session does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user may not signal the session.</remarks>
	public static async Task<bool> CancelQueryAsync(ICatalog catalog, int pid, CancellationToken cancellationToken = default)
	{
		return PostgreSqlCatalog._Bool(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT pg_cancel_backend(@p)", cancellationToken, ("p", pid)).ConfigureAwait(false));
	}


	/// <summary>Terminates a session (<c>pg_terminate_backend</c>); its open transaction is rolled back.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="pid">Process ID of the session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the signal has been sent, FALSE if the session does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user may not signal the session.</remarks>
	public static async Task<bool> TerminateAsync(ICatalog catalog, int pid, CancellationToken cancellationToken = default)
	{
		return PostgreSqlCatalog._Bool(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT pg_terminate_backend(@p)", cancellationToken, ("p", pid)).ConfigureAwait(false));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the sessions, sorted by process ID.</summary>
	public IReadOnlyList<PostgreSqlSession> Sessions
	{
		get;
	}


	/// <summary>Gets the locks of the sessions, sorted by process ID, waiting locks first.</summary>
	public IReadOnlyList<PostgreSqlLock> Locks
	{
		get;
	}


	/// <summary>Gets the number of active sessions (running a query).</summary>
	public int ActiveCount
	{
		get { return Sessions.Count(m => m.State == "active"); }
	}


	/// <summary>Gets the number of sessions that wait for a lock held by another session.</summary>
	public int BlockedCount
	{
		get { return Sessions.Count(m => m.BlockedBy.Count > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a session.</summary>
	/// <param name="pid">Process ID.</param>
	/// <returns>Returns the session, NULL if it is not in the snapshot.</returns>
	public PostgreSqlSession? GetSession(int pid)
	{
		return Sessions.FirstOrDefault(m => m.Pid == pid);
	}


	/// <summary>Gets the sessions that block a session, directly or through other sessions.</summary>
	/// <param name="pid">Process ID.</param>
	/// <returns>Returns the process IDs, the direct ones first; the session itself is not included.</returns>
	public IReadOnlyList<int> GetBlockingChain(int pid)
	{
		List<int> rval = [];
		Queue<int> queue = new([pid]);
		while(queue.Count > 0)
		{
			foreach(int i in GetSession(queue.Dequeue())?.BlockedBy ?? [])
			{
				if((i == pid) || rval.Contains(i)) { continue; }
				rval.Add(i);
				queue.Enqueue(i);
			}
		}
		return rval;
	}
}
