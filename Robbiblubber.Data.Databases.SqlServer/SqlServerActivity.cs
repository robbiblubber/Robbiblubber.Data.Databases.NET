namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class holds a snapshot of the activity of a SQL Server: the sessions (<c>sys.dm_exec_sessions</c>) with their
///          requests and their locks (<c>sys.dm_tran_locks</c>), and ends sessions (<c>KILL</c>).</summary>
/// <remarks><para>The snapshot is read on the catalog connection, which is left out. Reading it needs the permission
///          <c>VIEW SERVER STATE</c> (SQL Server 2022 and later: <c>VIEW SERVER PERFORMANCE STATE</c>), in Azure SQL Database
///          <c>VIEW DATABASE STATE</c>; without it, <see cref="LoadAsync"/> throws an <see cref="UnauthorizedAccessException"/>
///          that says so. The objects of locks on rows, keys and pages are named for the database of the connection only;
///          locks on objects are named in every database. At most <see cref="MAX_LOCKS"/> locks are read.</para>
///          <para>Ending sessions needs the permission <c>ALTER ANY CONNECTION</c>, for example by the server role
///          <c>processadmin</c>. SQL Server cannot cancel the statement of another session without ending it.</para></remarks>
public sealed class SqlServerActivity
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of locks that are read.</summary>
	public const int MAX_LOCKS = 5000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns and source of the sessions; <c>$idle</c>, <c>$system</c> and <c>$mine</c> are replaced by 1 or 0.</summary>
	private const string _SESSIONS_SQL = "SELECT s.session_id, s.login_name, s.host_name, s.program_name, s.status, s.is_user_process, s.login_time, " +
										 "DB_NAME(COALESCE(r.database_id, s.database_id)), s.open_transaction_count, c.client_net_address, c.client_tcp_port, r.status, r.command, " +
										 "DATEDIFF_BIG(MILLISECOND, COALESCE(r.start_time, s.last_request_end_time, s.login_time), GETDATE()), r.wait_type, r.wait_time, r.wait_resource, " +
										 "r.blocking_session_id, r.cpu_time, r.percent_complete, x.begin_time, DATEDIFF_BIG(MILLISECOND, x.begin_time, GETDATE()), " +
										 "COALESCE(CASE WHEN q.text IS NOT NULL THEN SUBSTRING(q.text, r.statement_start_offset / 2 + 1, CASE WHEN r.statement_end_offset < 0 " +
										 "THEN LEN(q.text) + 1 ELSE (r.statement_end_offset - r.statement_start_offset) / 2 + 1 END) END, l.text), s.host_process_id " +
										 "FROM sys.dm_exec_sessions s " +
										 "OUTER APPLY (SELECT TOP (1) * FROM sys.dm_exec_requests e WHERE e.session_id = s.session_id ORDER BY e.request_id) r " +
										 "LEFT JOIN sys.dm_exec_connections c ON c.session_id = s.session_id AND c.parent_connection_id IS NULL " +
										 "OUTER APPLY (SELECT MIN(a.transaction_begin_time) AS begin_time FROM sys.dm_tran_session_transactions t " +
										 "JOIN sys.dm_tran_active_transactions a ON a.transaction_id = t.transaction_id WHERE t.session_id = s.session_id) x " +
										 "OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) q OUTER APPLY sys.dm_exec_sql_text(c.most_recent_sql_handle) l " +
										 "WHERE s.session_id <> @@SPID AND ($idle = 1 OR r.session_id IS NOT NULL OR s.open_transaction_count > 0) " +
										 "AND ($system = 1 OR s.is_user_process = 1) AND ($mine = 0 OR s.login_name = SUSER_SNAME()) ORDER BY s.session_id";

	/// <summary>Columns and source of the locks.</summary>
	private const string _LOCKS_SQL = "SELECT TOP (5000) l.request_session_id, l.resource_type, l.request_mode, l.request_status, DB_NAME(l.resource_database_id), " +
									  "CASE WHEN l.resource_type = 'OBJECT' THEN OBJECT_SCHEMA_NAME(l.resource_associated_entity_id, l.resource_database_id) + '.' + " +
									  "OBJECT_NAME(l.resource_associated_entity_id, l.resource_database_id) " +
									  "WHEN l.resource_type IN ('PAGE', 'KEY', 'RID', 'HOBT') AND l.resource_database_id = DB_ID() THEN " +
									  "(SELECT TOP (1) OBJECT_SCHEMA_NAME(p.object_id) + '.' + OBJECT_NAME(p.object_id) FROM sys.partitions p WHERE p.hobt_id = l.resource_associated_entity_id) END, " +
									  "l.resource_description, l.resource_associated_entity_id, w.wait_duration_ms, " +
									  "CONCAT(l.resource_type, '|', l.resource_database_id, '|', l.resource_associated_entity_id, '|', l.resource_subtype, '|', l.resource_description) " +
									  "FROM sys.dm_tran_locks l LEFT JOIN sys.dm_os_waiting_tasks w ON w.resource_address = l.lock_owner_address " +
									  "WHERE l.request_session_id <> @@SPID AND NOT (l.resource_type = 'DATABASE' AND l.request_mode = 'S' AND l.request_status = 'GRANT') " +
									  "ORDER BY CASE l.request_status WHEN 'GRANT' THEN 1 ELSE 0 END, l.request_session_id, l.resource_type";

	/// <summary>Error of a session that does not exist.</summary>
	private const int _NO_SESSION = 6106;

	/// <summary>Errors of missing permissions: denied (300), not permitted (297), denied in a database (262).</summary>
	private static readonly int[] _NO_PERMISSION = [300, 297, 262];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="sessions">Sessions.</param>
	/// <param name="locks">Locks.</param>
	private SqlServerActivity(DateTime time, IReadOnlyList<SqlServerSession> sessions, IReadOnlyList<SqlServerLock> locks)
	{
		Time = time;
		Sessions = sessions;
		Locks = locks;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if an exception is the error of a missing permission.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if a permission is missing, otherwise returns FALSE.</returns>
	internal static bool _IsPermissionError(Exception exception)
	{
		return _NO_PERMISSION.Any(m => SqlServerCatalog._IsError(exception, m));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the activity of the server.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="idle">Determines if idle sessions are read; sessions with an open transaction are always read.</param>
	/// <param name="currentLogin">Determines if only the sessions of the login of the connection are read.</param>
	/// <param name="system">Determines if system processes are read, not only user sessions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot; its locks are those of the sessions that have been read.</returns>
	/// <exception cref="UnauthorizedAccessException">Thrown when the login may not read the state of the server.</exception>
	public static async Task<SqlServerActivity> LoadAsync(ICatalog catalog, bool idle = true, bool currentLogin = false, bool system = false, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog cat = (SqlServerCatalog) catalog;
		DateTime time = DateTime.Now;
		string sql = _SESSIONS_SQL.Replace("$idle", (idle ? "1" : "0"), StringComparison.Ordinal).Replace("$system", (system ? "1" : "0"), StringComparison.Ordinal)
								  .Replace("$mine", (currentLogin ? "1" : "0"), StringComparison.Ordinal);

		List<SqlServerSession> sessions = [];
		List<SqlServerLock> locks = [];
		try
		{
			foreach(object?[] i in await cat._QueryAsync(null, sql, cancellationToken).ConfigureAwait(false)) { sessions.Add(SqlServerSession._FromRow(i)); }

			HashSet<int> ids = sessions.Select(m => m.Id).ToHashSet();
			List<SqlServerLock> all = (await cat._QueryAsync(null, _LOCKS_SQL, cancellationToken).ConfigureAwait(false)).Select(SqlServerLock._FromRow).ToList();
			HashSet<string> waited = all.Where(m => !m.Granted).Select(m => m.ResourceKey).ToHashSet(StringComparer.Ordinal);
			foreach(SqlServerLock i in all)
			{
				if(i.Granted && waited.Contains(i.ResourceKey) && all.Any(m => (!m.Granted) && (m.Session != i.Session) && (m.ResourceKey == i.ResourceKey))) { i.IsBlocking = true; }
				if(ids.Contains(i.Session)) { locks.Add(i); }
			}
		}
		catch(DbException ex) when (_IsPermissionError(ex))
		{
			throw new UnauthorizedAccessException("sqlserver:activity.noaccess".LookUp("Reading the sessions needs the permission VIEW SERVER STATE (SQL Server 2022 and later: VIEW SERVER PERFORMANCE STATE; Azure SQL Database: VIEW DATABASE STATE)."), ex);
		}
		foreach(SqlServerSession i in sessions) { i.LockCount = locks.Count(m => m.Session == i.Id); }

		return new SqlServerActivity(time, sessions, locks) { AreLocksComplete = (locks.Count < MAX_LOCKS) };
	}


	/// <summary>Ends a session (<c>KILL</c>); its open transaction is rolled back.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="session">Session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the session has been ended, FALSE if it does not exist (any more).</returns>
	/// <remarks>The server throws an error if the login lacks the permission <c>ALTER ANY CONNECTION</c>, for its own session and
	///          for system processes. Rolling back a long transaction may take time; the session shows <c>KILLED/ROLLBACK</c>
	///          meanwhile.</remarks>
	public static async Task<bool> KillAsync(ICatalog catalog, SqlServerSession session, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(session);
		try
		{
			await ((SqlServerCatalog) catalog)._ExecuteInAsync(null, ["KILL " + session.Id.ToString(CultureInfo.InvariantCulture)], cancellationToken).ConfigureAwait(false);
			return true;
		}
		catch(DbException ex) when (SqlServerCatalog._IsError(ex, _NO_SESSION)) { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the sessions, sorted by session ID.</summary>
	public IReadOnlyList<SqlServerSession> Sessions
	{
		get;
	}


	/// <summary>Gets the locks of the sessions, waiting locks first, then by session ID.</summary>
	public IReadOnlyList<SqlServerLock> Locks
	{
		get;
	}


	/// <summary>Gets if all locks have been read, not only the first <see cref="MAX_LOCKS"/>.</summary>
	public bool AreLocksComplete
	{
		get; private init;
	} = true;


	/// <summary>Gets the number of active user sessions (executing a request).</summary>
	public int ActiveCount
	{
		get { return Sessions.Count(m => m.IsActive && m.IsUserProcess); }
	}


	/// <summary>Gets the number of sessions that are blocked by another session.</summary>
	public int BlockedCount
	{
		get { return Sessions.Count(m => m.BlockingSession is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a session.</summary>
	/// <param name="id">Session ID.</param>
	/// <returns>Returns the session, NULL if it is not in the snapshot.</returns>
	public SqlServerSession? GetSession(int id)
	{
		return Sessions.FirstOrDefault(m => m.Id == id);
	}


	/// <summary>Gets the sessions that block a session, directly or through other sessions.</summary>
	/// <param name="id">Session ID.</param>
	/// <returns>Returns the session IDs, the direct one first, the one at the head of the chain last; the session itself is not
	///          included.</returns>
	public IReadOnlyList<int> GetBlockingChain(int id)
	{
		List<int> rval = [];
		for(int? i = GetSession(id)?.BlockingSession; (i is int b) && (b != id) && (!rval.Contains(b)); i = GetSession(b)?.BlockingSession)
		{
			rval.Add(b);
		}
		return rval;
	}


	/// <summary>Gets the sessions at the head of blocking chains: they block others and are not blocked themselves.</summary>
	/// <returns>Returns the session IDs, sorted.</returns>
	public IReadOnlyList<int> GetHeadBlockers()
	{
		HashSet<int> blocking = Sessions.Where(m => m.BlockingSession is not null).Select(m => m.BlockingSession!.Value).ToHashSet();
		return blocking.Where(m => GetSession(m)?.BlockingSession is null).Order().ToList();
	}
}
