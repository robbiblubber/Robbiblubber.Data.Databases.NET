namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class holds a snapshot of the activity of an Oracle database: the sessions (<c>V$SESSION</c>) and their locks
///          (<c>V$LOCK</c>), and cancels statements, kills and disconnects sessions.</summary>
/// <remarks><para>The snapshot is read on the catalog connection, which is left out. Reading it needs read access to the dynamic
///          performance views, for example the role <c>SELECT_CATALOG_ROLE</c> or the privilege <c>SELECT ANY DICTIONARY</c>;
///          without it, <see cref="LoadAsync"/> throws an <see cref="UnauthorizedAccessException"/> that says so. In a pluggable
///          database, the views show the sessions of that database. The tables of locks are named by <c>DBA_OBJECTS</c>, or by
///          <c>ALL_OBJECTS</c> if the user may not read it.</para>
///          <para>Cancelling statements, killing and disconnecting sessions needs the privilege <c>ALTER SYSTEM</c>.</para></remarks>
public sealed class OracleActivity
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Columns and source of the sessions; parameters <c>:idle</c>, <c>:bg</c> and <c>:mine</c> (1 or 0). <c>$objects</c>
	///          is replaced by the view of the objects.</summary>
	private const string _SESSIONS_SQL = "SELECT s.sid, s.serial#, s.username, s.schemaname, s.status, s.type, s.osuser, s.machine, s.port, s.program, s.module, " +
										 "s.action, s.client_info, s.service_name, s.logon_time, s.last_call_et, s.sql_id, s.prev_sql_id, s.event, s.wait_class, " +
										 "s.state, s.wait_time_micro, s.blocking_session, s.final_blocking_session, t.start_date, ROUND((SYSDATE - t.start_date) * 86400), " +
										 "(SELECT q.sql_fulltext FROM v$sql q WHERE q.sql_id = NVL(s.sql_id, s.prev_sql_id) AND ROWNUM = 1), " +
										 "(SELECT o.owner || '.' || o.object_name FROM $objects o WHERE o.object_id = s.row_wait_obj# AND s.blocking_session IS NOT NULL), " +
										 "(SELECT c.name FROM v$containers c WHERE c.con_id = s.con_id) " +
										 "FROM v$session s LEFT JOIN v$transaction t ON t.addr = s.taddr " +
										 "WHERE s.sid <> SYS_CONTEXT('USERENV', 'SID') AND (:idle = 1 OR s.status <> 'INACTIVE') AND (:bg = 1 OR s.type = 'USER') " +
										 "AND (:mine = 0 OR s.username = SYS_CONTEXT('USERENV', 'SESSION_USER')) ORDER BY s.sid";

	/// <summary>Columns and source of the locks; <c>$objects</c> is replaced by the view of the objects.</summary>
	private const string _LOCKS_SQL = "SELECT l.sid, l.type, l.lmode, l.request, l.id1, l.id2, l.ctime, l.block, o.owner, o.object_name " +
									  "FROM v$lock l LEFT JOIN $objects o ON l.type = 'TM' AND o.object_id = l.id1 " +
									  "WHERE l.type IN ('TM', 'TX', 'UL') OR l.request > 0 ORDER BY l.sid, l.request DESC, l.type";

	/// <summary>Oracle error of a session that does not exist.</summary>
	private const string _NO_SESSION = "ORA-00030";

	/// <summary>Oracle error of a view that does not exist or may not be read.</summary>
	private const string _NO_VIEW = "ORA-00942";

	/// <summary>Placeholder of the view of the objects in the queries.</summary>
	private const string _OBJECTS = "$objects";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="sessions">Sessions.</param>
	/// <param name="locks">Locks.</param>
	private OracleActivity(DateTime time, IReadOnlyList<OracleSession> sessions, IReadOnlyList<OracleLock> locks)
	{
		Time = time;
		Sessions = sessions;
		Locks = locks;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the sessions and locks with a view of the objects.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="objects">View of the objects: <c>DBA_OBJECTS</c> or <c>ALL_OBJECTS</c>.</param>
	/// <param name="idle">Determines if inactive sessions are read.</param>
	/// <param name="currentUser">Determines if only the sessions of the user are read.</param>
	/// <param name="background">Determines if background processes are read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the sessions and the locks.</returns>
	private static async Task<(List<OracleSession> Sessions, List<OracleLock> Locks)> _ReadAsync(OracleCatalog catalog, string objects, bool idle, bool currentUser, bool background,
																								  CancellationToken cancellationToken)
	{
		List<OracleSession> sessions = [];
		foreach(object?[] i in await catalog._QueryAsync(_SESSIONS_SQL.Replace(_OBJECTS, objects, StringComparison.Ordinal), cancellationToken, ("idle", (idle ? 1 : 0)),
														 ("bg", (background ? 1 : 0)), ("mine", (currentUser ? 1 : 0))).ConfigureAwait(false))
		{
			sessions.Add(OracleSession._FromRow(i));
		}

		HashSet<int> sids = sessions.Select(m => m.Sid).ToHashSet();
		List<OracleLock> locks = [];
		foreach(object?[] i in await catalog._QueryAsync(_LOCKS_SQL.Replace(_OBJECTS, objects, StringComparison.Ordinal), cancellationToken).ConfigureAwait(false))
		{
			OracleLock l = OracleLock._FromRow(i);
			if(sids.Contains(l.Sid)) { locks.Add(l); }
		}
		return (sessions, locks);
	}


	/// <summary>Executes <c>ALTER SYSTEM</c> for a session.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement has been executed, FALSE if the session does not exist (any more).</returns>
	private static async Task<bool> _AlterSystemAsync(ICatalog catalog, string sql, CancellationToken cancellationToken)
	{
		try
		{
			await ((OracleCatalog) catalog).UseConnectionAsync((m, n) => OracleCatalog._ExecuteAsync(m, sql, n), cancellationToken).ConfigureAwait(false);
			return true;
		}
		catch(DbException ex) when (ex.Message.Contains(_NO_SESSION, StringComparison.Ordinal)) { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the activity of the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="idle">Determines if inactive sessions are read.</param>
	/// <param name="currentUser">Determines if only the sessions of the user of the connection are read.</param>
	/// <param name="background">Determines if background processes (PMON, DBW0, …) are read, not only user sessions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot; its locks are those of the sessions that have been read.</returns>
	/// <exception cref="UnauthorizedAccessException">Thrown when the user may not read the dynamic performance views.</exception>
	public static async Task<OracleActivity> LoadAsync(ICatalog catalog, bool idle = true, bool currentUser = false, bool background = false,
													   CancellationToken cancellationToken = default)
	{
		OracleCatalog cat = (OracleCatalog) catalog;
		DateTime time = DateTime.Now;

		List<OracleSession> sessions;
		List<OracleLock> locks;
		try
		{
			try { (sessions, locks) = await _ReadAsync(cat, "dba_objects", idle, currentUser, background, cancellationToken).ConfigureAwait(false); }
			catch(DbException ex) when (ex.Message.Contains(_NO_VIEW, StringComparison.Ordinal))
			{
				(sessions, locks) = await _ReadAsync(cat, "all_objects", idle, currentUser, background, cancellationToken).ConfigureAwait(false);
			}
		}
		catch(DbException ex) when (ex.Message.Contains(_NO_VIEW, StringComparison.Ordinal))
		{
			throw new UnauthorizedAccessException("oracle:activity.noaccess".LookUp("Reading the sessions needs read access to V$SESSION and V$LOCK, for example the role SELECT_CATALOG_ROLE or the privilege SELECT ANY DICTIONARY."), ex);
		}
		foreach(OracleSession i in sessions) { i.LockCount = locks.Count(m => m.Sid == i.Sid); }

		return new OracleActivity(time, sessions, locks);
	}


	/// <summary>Cancels the current statement of a session (<c>ALTER SYSTEM CANCEL SQL</c>); the session and its transaction go
	///          on.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="session">Session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement has been cancelled, FALSE if the session does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user lacks the privilege <c>ALTER SYSTEM</c>.</remarks>
	public static Task<bool> CancelQueryAsync(ICatalog catalog, OracleSession session, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(session);
		return _AlterSystemAsync(catalog, "ALTER SYSTEM CANCEL SQL " + OracleCatalog._Literal(session.Key), cancellationToken);
	}


	/// <summary>Kills a session at once (<c>ALTER SYSTEM KILL SESSION … IMMEDIATE</c>); its open transaction is rolled
	///          back.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="session">Session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the session has been killed, FALSE if it does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user lacks the privilege <c>ALTER SYSTEM</c>.</remarks>
	public static Task<bool> KillAsync(ICatalog catalog, OracleSession session, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(session);
		return _AlterSystemAsync(catalog, "ALTER SYSTEM KILL SESSION " + OracleCatalog._Literal(session.Key) + " IMMEDIATE", cancellationToken);
	}


	/// <summary>Disconnects a session when its open transaction has ended (<c>ALTER SYSTEM DISCONNECT SESSION …
	///          POST_TRANSACTION</c>); a session without transaction is disconnected at once.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="session">Session.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the session is disconnected, FALSE if it does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user lacks the privilege <c>ALTER SYSTEM</c>.</remarks>
	public static Task<bool> DisconnectAsync(ICatalog catalog, OracleSession session, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(session);
		return _AlterSystemAsync(catalog, "ALTER SYSTEM DISCONNECT SESSION " + OracleCatalog._Literal(session.Key) + " POST_TRANSACTION", cancellationToken);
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
	public IReadOnlyList<OracleSession> Sessions
	{
		get;
	}


	/// <summary>Gets the locks of the sessions, sorted by session ID, waiting locks first.</summary>
	public IReadOnlyList<OracleLock> Locks
	{
		get;
	}


	/// <summary>Gets the number of active user sessions (executing a call).</summary>
	public int ActiveCount
	{
		get { return Sessions.Count(m => m.IsActive && m.IsUser); }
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
	/// <param name="sid">Session ID.</param>
	/// <returns>Returns the session, NULL if it is not in the snapshot.</returns>
	public OracleSession? GetSession(int sid)
	{
		return Sessions.FirstOrDefault(m => m.Sid == sid);
	}


	/// <summary>Gets the sessions that block a session, directly or through other sessions.</summary>
	/// <param name="sid">Session ID.</param>
	/// <returns>Returns the session IDs, the direct one first; the session itself is not included.</returns>
	public IReadOnlyList<int> GetBlockingChain(int sid)
	{
		List<int> rval = [];
		for(int? i = GetSession(sid)?.BlockingSession; (i is int b) && (b != sid) && (!rval.Contains(b)); i = GetSession(b)?.BlockingSession)
		{
			rval.Add(b);
		}
		if((GetSession(sid)?.FinalBlockingSession is int final) && (final != sid) && (!rval.Contains(final))) { rval.Add(final); }
		return rval;
	}
}
