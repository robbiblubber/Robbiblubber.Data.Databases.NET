namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Globalization;

using Microsoft.Data.Sqlite;

using SQLitePCL;

using Robbiblubber.Localization;



/// <summary>This class backs up an SQLite database to a file and restores it from one, with the online backup API of SQLite.</summary>
/// <remarks><para>The backup is a consistent copy, also while the database is open, written by other connections or in WAL mode.
///          The pages are copied in steps, so the progress is reported and the copy can be stopped between two steps.</para>
///          <para>Both run on the catalog connection. A database in memory that is not shared (<c>:memory:</c>) belongs to one
///          connection, so the catalog connection sees its own, empty database; shared databases in memory
///          (<c>file:name?mode=memory&amp;cache=shared</c>) can be backed up and restored.</para>
///          <para>If the catalog connection is no SQLite connection of Microsoft.Data.Sqlite, for example when the provider is guest
///          of an ODBC connection, the backup API is not reachable through it; the database file is then opened with a connection
///          of its own. Databases without file cannot be backed up or restored that way.</para></remarks>
public sealed class SqliteBackup
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of pages copied per step.</summary>
	private const int _PAGES_PER_STEP = 64;

	/// <summary>Time to wait after SQLite has reported that the database is busy, in milliseconds.</summary>
	private const int _BUSY_DELAY = 50;

	/// <summary>Number of busy steps in a row after which the copy fails.</summary>
	private const int _BUSY_LIMIT = 200;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	public SqliteBackup(SqliteDatabaseItem database)
	{
		ArgumentNullException.ThrowIfNull(database);
		_Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a connection to a file without pooling.</summary>
	/// <param name="file">File.</param>
	/// <param name="mode">Open mode.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the open connection.</returns>
	private static async Task<SqliteConnection> _OpenAsync(string file, SqliteOpenMode mode, CancellationToken cancellationToken)
	{
		SqliteConnection rval = new(new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ConnectionString);
		try { await rval.OpenAsync(cancellationToken).ConfigureAwait(false); }
		catch
		{
			await rval.DisposeAsync().ConfigureAwait(false);
			throw;
		}
		return rval;
	}


	/// <summary>Gets the connection handle of a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns the handle.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is no open SQLite connection.</exception>
	private static sqlite3 _Handle(DbConnection connection)
	{
		return (((connection as SqliteConnection)?.Handle) ?? throw new InvalidOperationException("The connection is no open SQLite connection."));
	}


	/// <summary>Runs a copy on the catalog connection, or on a connection of its own to the database file if the catalog connection
	///          is no SQLite connection.</summary>
	/// <param name="settings">Settings of the database.</param>
	/// <param name="mode">Open mode for a connection of its own.</param>
	/// <param name="action">Copy; it gets the connection and the schema of the database on it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the copy.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a connection of its own is needed and the database has no file.</exception>
	private Task<int> _UseConnectionAsync(SqliteDatabaseSettings settings, SqliteOpenMode mode, Func<DbConnection, string, CancellationToken, Task<int>> action,
										  CancellationToken cancellationToken)
	{
		return _Database.Catalog.UseConnectionAsync(async (m, n) =>
		{
			if(m is SqliteConnection) { return await action(m, _Database._Schema, n).ConfigureAwait(false); }
			if(string.IsNullOrEmpty(settings.File))
			{
				throw new InvalidOperationException("sqlite:backup.error.nofile".LookUp("Over this connection, only databases with a file can be backed up and restored."));
			}

			await using SqliteConnection own = await _OpenAsync(settings.File, mode, n).ConfigureAwait(false);
			return await action(own, "main", n).ConfigureAwait(false);
		}, cancellationToken);
	}


	/// <summary>Checks a database file with <c>PRAGMA quick_check</c>.</summary>
	/// <param name="connection">Connection to the file.</param>
	/// <param name="file">File, for the message.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the file is no database or the check finds an error.</exception>
	private static async Task _CheckAsync(SqliteConnection connection, string file, CancellationToken cancellationToken)
	{
		List<object?[]> rows;
		try { rows = await SqliteCatalog._ReadAsync(connection, "PRAGMA quick_check", cancellationToken).ConfigureAwait(false); }
		catch(SqliteException ex)
		{
			throw new InvalidOperationException("sqlite:backup.error.nodatabase".LookUp("$FILE is no SQLite database: $MESSAGE", ("FILE", file), ("MESSAGE", ex.Message)), ex);
		}

		string[] result = rows.Select(m => (SqliteCatalog._String(m[0]) ?? string.Empty)).ToArray();
		if((result.Length != 1) || (result[0] != "ok"))
		{
			throw new InvalidOperationException("sqlite:backup.error.check".LookUp("The check of $FILE has found errors: $MESSAGE", ("FILE", file), ("MESSAGE", string.Join("; ", result.Take(5)))));
		}
	}


	/// <summary>Copies a database page by page with the backup API.</summary>
	/// <param name="target">Target connection.</param>
	/// <param name="targetSchema">Schema of the target database.</param>
	/// <param name="source">Source connection.</param>
	/// <param name="sourceSchema">Schema of the source database.</param>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token; it is checked between two steps.</param>
	/// <returns>Returns the number of pages.</returns>
	/// <exception cref="SqliteException">Thrown when SQLite reports an error or the database stays busy.</exception>
	private static async Task<int> _CopyAsync(DbConnection target, string targetSchema, DbConnection source, string sourceSchema, IProgress<string>? progress, CancellationToken cancellationToken)
	{
		sqlite3 targetHandle = _Handle(target);
		sqlite3_backup? backup = raw.sqlite3_backup_init(targetHandle, targetSchema, _Handle(source), sourceSchema);
		if(backup is null) { throw new SqliteException(raw.sqlite3_errmsg(targetHandle).utf8_to_string(), raw.sqlite3_errcode(targetHandle)); }

		int rval = 0, busy = 0;
		try
		{
			while(true)
			{
				cancellationToken.ThrowIfCancellationRequested();

				int rc = raw.sqlite3_backup_step(backup, _PAGES_PER_STEP);
				rval = raw.sqlite3_backup_pagecount(backup);
				if(rc == raw.SQLITE_DONE) { break; }

				if((rc == raw.SQLITE_BUSY) || (rc == raw.SQLITE_LOCKED))
				{
					if(++busy > _BUSY_LIMIT) { throw new SqliteException("sqlite:backup.error.busy".LookUp("The database is in use by another connection."), rc); }
					await Task.Delay(_BUSY_DELAY, cancellationToken).ConfigureAwait(false);
					continue;
				}
				if(rc != raw.SQLITE_OK) { throw new SqliteException(raw.sqlite3_errmsg(targetHandle).utf8_to_string(), rc); }

				busy = 0;
				if((progress is not null) && (rval > 0))
				{
					int done = (rval - raw.sqlite3_backup_remaining(backup));
					progress.Report("sqlite:backup.progress".LookUp("$PERCENT % copied ($DONE of $COUNT pages)…", ("PERCENT", (done * 100 / rval).ToString(CultureInfo.CurrentCulture)),
																	 ("DONE", done.ToString("N0", CultureInfo.CurrentCulture)), ("COUNT", rval.ToString("N0", CultureInfo.CurrentCulture))));
				}
			}
		}
		finally { raw.sqlite3_backup_finish(backup); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public SqliteDatabaseItem Database
	{
		get { return _Database; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Backs up the database to a file.</summary>
	/// <param name="file">File; an existing file is replaced when the backup is complete.</param>
	/// <param name="verify">Determines if the backup is checked with <c>PRAGMA quick_check</c>.</param>
	/// <param name="progress">Progress that gets the copied share, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of pages of the backup.</returns>
	/// <remarks>The backup is written to <c>file.tmp</c> and renamed when it is complete and checked, so a failed or stopped backup
	///          leaves an existing file unchanged.</remarks>
	public async Task<int> BackupAsync(string file, bool verify = true, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(file);
		file = Path.GetFullPath(file);

		SqliteDatabaseSettings settings = await _Database.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
		if((!string.IsNullOrEmpty(settings.File)) && string.Equals(Path.GetFullPath(settings.File), file, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("sqlite:backup.error.self".LookUp("The backup cannot replace the database itself."));
		}

		string temp = (file + ".tmp");
		if(File.Exists(temp)) { File.Delete(temp); }
		try
		{
			int rval = 0;
			await using(SqliteConnection target = await _OpenAsync(temp, SqliteOpenMode.ReadWriteCreate, cancellationToken).ConfigureAwait(false))
			{
				rval = await _UseConnectionAsync(settings, SqliteOpenMode.ReadOnly, (m, s, n) => _CopyAsync(target, "main", m, s, progress, n), cancellationToken).ConfigureAwait(false);
				if(verify)
				{
					progress?.Report("sqlite:backup.progress.check".LookUp("Checking the backup…"));
					await _CheckAsync(target, file, cancellationToken).ConfigureAwait(false);
				}
			}
			File.Move(temp, file, true);

			return rval;
		}
		finally
		{
			try { if(File.Exists(temp)) { File.Delete(temp); } } catch(IOException) {}
		}
	}


	/// <summary>Restores the database from a backup file: all its objects and rows are replaced.</summary>
	/// <param name="file">File.</param>
	/// <param name="verify">Determines if the file is checked with <c>PRAGMA quick_check</c> before it is restored.</param>
	/// <param name="progress">Progress that gets the copied share, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of pages that have been restored.</returns>
	/// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the file is the database itself, no database or has errors.</exception>
	/// <remarks>SQLite replaces the database in one step at the end of the copy; a stopped or failed restore leaves it unchanged.
	///          Other connections must not hold a transaction meanwhile.</remarks>
	public async Task<int> RestoreAsync(string file, bool verify = true, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(file);
		file = Path.GetFullPath(file);
		if(!File.Exists(file)) { throw new FileNotFoundException("sqlite:import.error.nofile".LookUp("The file $FILE does not exist.", ("FILE", file)), file); }

		SqliteDatabaseSettings settings = await _Database.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
		if((!string.IsNullOrEmpty(settings.File)) && string.Equals(Path.GetFullPath(settings.File), file, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("sqlite:backup.error.restoreself".LookUp("The database cannot be restored from itself."));
		}

		await using SqliteConnection source = await _OpenAsync(file, SqliteOpenMode.ReadOnly, cancellationToken).ConfigureAwait(false);
		if(verify)
		{
			progress?.Report("sqlite:backup.progress.checkfile".LookUp("Checking the file…"));
			await _CheckAsync(source, file, cancellationToken).ConfigureAwait(false);
		}
		else
		{
			try { await SqliteCatalog._ReadAsync(source, "SELECT count(*) FROM sqlite_master", cancellationToken).ConfigureAwait(false); }
			catch(SqliteException ex)
			{
				throw new InvalidOperationException("sqlite:backup.error.nodatabase".LookUp("$FILE is no SQLite database: $MESSAGE", ("FILE", file), ("MESSAGE", ex.Message)), ex);
			}
		}

		return await _UseConnectionAsync(settings, SqliteOpenMode.ReadWrite, (m, s, n) => _CopyAsync(m, s, source, "main", progress, n), cancellationToken).ConfigureAwait(false);
	}
}
