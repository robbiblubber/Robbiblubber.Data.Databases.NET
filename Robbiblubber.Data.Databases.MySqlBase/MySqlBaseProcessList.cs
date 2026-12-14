namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;



/// <summary>This class holds a snapshot of the process list of a server of the MySQL family, with the open InnoDB transactions and
///          the lock waits, and kills queries and connections.</summary>
/// <remarks><para>The snapshot is read on the catalog connection, which is left out. Without the privilege <c>PROCESS</c> the server
///          only shows the processes of the user, and the transactions and lock waits cannot be read
///          (<see cref="LocksAvailable"/>).</para>
///          <para>Lock waits are read from InnoDB (row locks: <c>performance_schema.data_lock_waits</c> on MySQL,
///          <c>information_schema.INNODB_LOCK_WAITS</c> on MariaDB) and, on MySQL, from <c>performance_schema.metadata_locks</c>
///          (table locks, for example of <c>ALTER TABLE</c>); a process that waits for a metadata lock is shown as blocked by all
///          processes that hold a lock on the object. Idle processes do not wait, so lock waits that the server still reports for them are
///          left out.</para>
///          <para>Killing the processes of other users needs the privilege <c>CONNECTION_ADMIN</c> or <c>SUPER</c> (MySQL) or
///          <c>CONNECTION ADMIN</c> (MariaDB).</para></remarks>
public sealed class MySqlBaseProcessList
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query of the processes; the columns time in milliseconds and progress are inserted.</summary>
	private const string _PROCESSES_SQL = "SELECT p.ID, p.USER, p.HOST, p.DB, p.COMMAND, p.TIME, p.STATE, p.INFO, {0} FROM information_schema.PROCESSLIST p " +
										  "WHERE p.ID <> CONNECTION_ID() ORDER BY p.ID";

	/// <summary>Query of the open InnoDB transactions.</summary>
	private const string _TRANSACTIONS_SQL = "SELECT trx_mysql_thread_id, trx_state, trx_started, TIMESTAMPDIFF(SECOND, trx_started, NOW()), trx_rows_locked, trx_rows_modified " +
											 "FROM information_schema.INNODB_TRX";

	/// <summary>Query of the row lock waits on MySQL: waiting and blocking process.</summary>
	private const string _MYSQL_WAITS_SQL = "SELECT r.trx_mysql_thread_id, b.trx_mysql_thread_id FROM performance_schema.data_lock_waits w " +
											"JOIN information_schema.INNODB_TRX r ON r.trx_id = w.REQUESTING_ENGINE_TRANSACTION_ID " +
											"JOIN information_schema.INNODB_TRX b ON b.trx_id = w.BLOCKING_ENGINE_TRANSACTION_ID; " +
											"SELECT DISTINCT tw.PROCESSLIST_ID, tb.PROCESSLIST_ID FROM performance_schema.metadata_locks w " +
											"JOIN performance_schema.metadata_locks b ON b.OBJECT_TYPE = w.OBJECT_TYPE AND b.OBJECT_SCHEMA <=> w.OBJECT_SCHEMA " +
											"AND b.OBJECT_NAME <=> w.OBJECT_NAME AND b.LOCK_STATUS = 'GRANTED' AND b.OWNER_THREAD_ID <> w.OWNER_THREAD_ID " +
											"JOIN performance_schema.threads tw ON tw.THREAD_ID = w.OWNER_THREAD_ID JOIN performance_schema.threads tb ON tb.THREAD_ID = b.OWNER_THREAD_ID " +
											"WHERE w.LOCK_STATUS = 'PENDING' AND tw.PROCESSLIST_ID IS NOT NULL AND tb.PROCESSLIST_ID IS NOT NULL";

	/// <summary>Query of the row lock waits on MariaDB: waiting and blocking process.</summary>
	private const string _MARIADB_WAITS_SQL = "SELECT r.trx_mysql_thread_id, b.trx_mysql_thread_id FROM information_schema.INNODB_LOCK_WAITS w " +
											  "JOIN information_schema.INNODB_TRX r ON r.trx_id = w.requesting_trx_id JOIN information_schema.INNODB_TRX b ON b.trx_id = w.blocking_trx_id";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="processes">Processes.</param>
	/// <param name="locksAvailable">Determines if the transactions and lock waits have been read.</param>
	private MySqlBaseProcessList(DateTime time, IReadOnlyList<MySqlBaseProcess> processes, bool locksAvailable)
	{
		Time = time;
		Processes = processes;
		LocksAvailable = locksAvailable;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the ID of a process as text for <c>KILL</c>.</summary>
	/// <param name="id">ID.</param>
	/// <returns>Returns the ID.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the ID is not positive.</exception>
	private static string _Id(long id)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
		return id.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Kills a query or a connection.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="statement">Statement: <c>KILL QUERY</c> or <c>KILL CONNECTION</c>.</param>
	/// <param name="id">ID of the process.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement has been executed, FALSE if the process does not exist (any more).</returns>
	private static async Task<bool> _KillAsync(ICatalog catalog, string statement, long id, CancellationToken cancellationToken)
	{
		MySqlBaseCatalog cat = ((catalog as MySqlBaseCatalog) ?? throw new ArgumentException("The catalog is not a MySQL or MariaDB catalog.", nameof(catalog)));
		string sql = (statement + " " + _Id(id));
		return await cat.UseConnectionAsync(async (m, n) =>
		{
			object?[] row = (await MySqlBaseCatalog._ReadAsync(m, "SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE ID = @p", n, ("p", id)).ConfigureAwait(false))[0];
			if((MySqlBaseCatalog._Long(row[0]) ?? 0) == 0) { return false; }

			await MySqlBaseCatalog._ReadAsync(m, sql, n).ConfigureAwait(false);
			return true;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the process list of the server.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="idle">Determines if idle processes (<c>Sleep</c>) are read.</param>
	/// <param name="database">Name of the database whose processes are read, NULL for all.</param>
	/// <param name="system">Determines if the processes of the server itself (event scheduler, replication) are read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot.</returns>
	/// <remarks>A process that blocks others is always read, even if it is idle or works in another database.</remarks>
	public static async Task<MySqlBaseProcessList> LoadAsync(ICatalog catalog, bool idle = true, string? database = null, bool system = false, CancellationToken cancellationToken = default)
	{
		MySqlBaseCatalog cat = ((catalog as MySqlBaseCatalog) ?? throw new ArgumentException("The catalog is not a MySQL or MariaDB catalog.", nameof(catalog)));
		bool maria = (cat.Features.Flavor == MySqlBaseFlavor.MARIADB);
		DateTime time = DateTime.Now;

		return await cat.UseConnectionAsync(async (m, n) =>
		{
			List<MySqlBaseProcess> all = (await MySqlBaseCatalog._ReadAsync(m, string.Format(CultureInfo.InvariantCulture, _PROCESSES_SQL, (maria ? "p.TIME_MS, p.PROGRESS" : "NULL, NULL")), n)
																.ConfigureAwait(false)).Select(MySqlBaseProcess._FromRow).ToList();
			Dictionary<long, MySqlBaseProcess> byId = all.ToDictionary(k => k.Id);

			bool locks = true;
			try
			{
				List<List<object?[]>> sets = await MySqlBaseCatalog._ReadSetsAsync(m, _TRANSACTIONS_SQL + "; " + (maria ? _MARIADB_WAITS_SQL : _MYSQL_WAITS_SQL), n).ConfigureAwait(false);
				foreach(object?[] i in sets[0])
				{
					if(byId.TryGetValue(MySqlBaseCatalog._Long(i[0]) ?? 0, out MySqlBaseProcess? p)) { p._SetTransaction(i); }
				}
				foreach(IGrouping<long, long> i in sets.Skip(1).SelectMany(s => s).Select(r => (Waiting: (MySqlBaseCatalog._Long(r[0]) ?? 0), Blocking: (MySqlBaseCatalog._Long(r[1]) ?? 0)))
													 .Where(r => r.Waiting != r.Blocking).Distinct().GroupBy(r => r.Waiting, r => r.Blocking))
				{
					if(byId.TryGetValue(i.Key, out MySqlBaseProcess? p) && (!p.IsIdle)) { p.BlockedBy = i.Distinct().Order().ToList(); }
				}
			}
			catch(Exception) when (!n.IsCancellationRequested) { locks = false; }

			HashSet<long> blocking = all.SelectMany(p => p.BlockedBy).ToHashSet();
			List<MySqlBaseProcess> rval = all.Where(p => blocking.Contains(p.Id) || ((idle || (!p.IsIdle)) && (system || (!p.IsSystem)) &&
														 ((database is null) || string.Equals(p.Database, database, StringComparison.Ordinal)))).ToList();
			return new MySqlBaseProcessList(time, rval, locks);
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Kills the running statement of a process (<c>KILL QUERY</c>); the connection stays open.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="id">ID of the process.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement has been executed, FALSE if the process does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user may not kill the process.</remarks>
	public static Task<bool> KillQueryAsync(ICatalog catalog, long id, CancellationToken cancellationToken = default)
	{
		return _KillAsync(catalog, "KILL QUERY", id, cancellationToken);
	}


	/// <summary>Kills a connection (<c>KILL CONNECTION</c>); its open transaction is rolled back.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="id">ID of the process.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the statement has been executed, FALSE if the process does not exist (any more).</returns>
	/// <remarks>The server throws an error if the user may not kill the process.</remarks>
	public static Task<bool> KillConnectionAsync(ICatalog catalog, long id, CancellationToken cancellationToken = default)
	{
		return _KillAsync(catalog, "KILL CONNECTION", id, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the processes, sorted by ID.</summary>
	public IReadOnlyList<MySqlBaseProcess> Processes
	{
		get;
	}


	/// <summary>Gets if the transactions and lock waits have been read; FALSE if the user lacks the privilege <c>PROCESS</c>.</summary>
	public bool LocksAvailable
	{
		get;
	}


	/// <summary>Gets the number of processes that run a statement (not idle).</summary>
	public int ActiveCount
	{
		get { return Processes.Count(m => (!m.IsIdle) && (!m.IsSystem)); }
	}


	/// <summary>Gets the number of processes that wait for a lock held by another process.</summary>
	public int BlockedCount
	{
		get { return Processes.Count(m => m.BlockedBy.Count > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a process.</summary>
	/// <param name="id">ID.</param>
	/// <returns>Returns the process, NULL if it is not in the snapshot.</returns>
	public MySqlBaseProcess? GetProcess(long id)
	{
		return Processes.FirstOrDefault(m => m.Id == id);
	}


	/// <summary>Gets the processes that block a process, directly or through other processes.</summary>
	/// <param name="id">ID.</param>
	/// <returns>Returns the IDs, the direct ones first; the process itself is not included.</returns>
	public IReadOnlyList<long> GetBlockingChain(long id)
	{
		List<long> rval = [];
		Queue<long> queue = new([id]);
		while(queue.Count > 0)
		{
			foreach(long i in GetProcess(queue.Dequeue())?.BlockedBy ?? [])
			{
				if((i == id) || rval.Contains(i)) { continue; }
				rval.Add(i);
				queue.Enqueue(i);
			}
		}
		return rval;
	}
}
