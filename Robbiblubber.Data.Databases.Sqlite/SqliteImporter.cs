namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Microsoft.Data.Sqlite;

using SQLitePCL;

using Robbiblubber.Localization;



/// <summary>This class imports into an SQLite database: it executes SQL scripts and copies tables and views from other SQLite
///          database files.</summary>
/// <remarks><para>The import runs on the catalog connection, not on the connections of the editors, so the catalog cannot be used
///          while it runs. The state of foreign keys of the connection is restored at the end, and a transaction is never left
///          open.</para>
///          <para>The objects of a database file are copied in the order of <see cref="_SqliteCopy"/>; triggers of existing tables fire
///          when rows are added to them.</para></remarks>
public sealed class SqliteImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Alias of the attached database file of <see cref="ImportDatabaseAsync"/>.</summary>
	private const string _ALIAS = "_rqoon_import";

	/// <summary>Minimum time between two progress reports of a script, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;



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
	public SqliteImporter(SqliteDatabaseItem database)
	{
		ArgumentNullException.ThrowIfNull(database);
		_Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if a statement is a PRAGMA.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE for a PRAGMA.</returns>
	private static bool _IsPragma(SqlStatement statement)
	{
		return string.Equals(statement.Verb, "PRAGMA", StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Checks if the connection is in a transaction.</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns TRUE if a transaction is open.</returns>
	private static bool _InTransaction(DbConnection connection)
	{
		return ((connection is SqliteConnection m) && (m.Handle is not null) && (raw.sqlite3_get_autocommit(m.Handle) == 0));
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

	/// <summary>Executes an SQL script.</summary>
	/// <param name="script">Script.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <param name="progress">Progress that gets the number of the running statement, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result; failed statements are in <see cref="SqliteScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; in one transaction, nothing has been
	///                                              changed then, otherwise the statements before stay executed.</exception>
	/// <remarks><para>The script is split as the editor splits it; client commands are skipped. Errors of statements do not throw:
	///          they are reported in the result.</para>
	///          <para>A transaction that a script without <see cref="SqliteScriptOptions.Transaction"/> leaves open is committed when the
	///          script has run to its end, otherwise rolled back.</para></remarks>
	public async Task<SqliteScriptResult> ExecuteScriptAsync(string script, SqliteScriptOptions? options = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = SqliteLanguage.Instance.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		SqliteScriptResult rval = new() { Statements = statements.Count };
		bool single = options.Transaction;
		bool _Skip(SqlStatement m) => ((m.Kind == SqlStatementKind.CLIENT_COMMAND) || (single && (m.Kind == SqlStatementKind.TRANSACTION)));

		int first = statements.Count, last = -1;
		if(single)
		{
			for(int i = 0; i < statements.Count; i++)
			{
				if(_Skip(statements[i]) || _IsPragma(statements[i])) { continue; }
				first = Math.Min(first, i);
				last = i;
			}
		}

		await _Database.Catalog.UseConnectionAsync(async (connection, n) =>
		{
			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			DbTransaction? transaction = null;
			bool foreignKeys = (SqliteCatalog._Long((await SqliteCatalog._ReadAsync(connection, "PRAGMA foreign_keys", n).ConfigureAwait(false)).FirstOrDefault()?[0]) != 0);
			bool ended = false;

			try
			{
				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					if(_Skip(statements[i]))
					{
						rval.Skipped++;
						continue;
					}

					if(single && (i == first)) { transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false); }
					if(single && (i > last) && (transaction is not null))
					{
						if(!await _CommitAsync(i)) { return; }
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("sqlite:import.progress.script".LookUp("Statement $NUMBER of $COUNT…", ("NUMBER", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																												("COUNT", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					try
					{
						await SqliteCatalog._ExecuteAsync(connection, transaction, statements[i].Text, n).ConfigureAwait(false);
						rval.Executed++;
					}
					catch(DbException ex)
					{
						rval.Errors.Add(new(i + 1, lines[i], statements[i].Text, ex.Message));
						if(options.StopOnError)
						{
							rval.Stopped = true;
							if(transaction is not null)
							{
								await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
								rval.RolledBack = true;
							}
							return;
						}
					}
				}

				if(transaction is not null) { await _CommitAsync(statements.Count); }
				ended = true;
			}
			finally
			{
				if(transaction is not null) { await transaction.DisposeAsync().ConfigureAwait(false); }
				if(_InTransaction(connection))
				{
					if(ended && (!single))
					{
						await SqliteCatalog._ExecuteAsync(connection, null, "COMMIT", CancellationToken.None).ConfigureAwait(false);
						rval.CommittedOpenTransaction = true;
					}
					else
					{
						await SqliteCatalog._ExecuteAsync(connection, null, "ROLLBACK", CancellationToken.None).ConfigureAwait(false);
						rval.RolledBack = true;
					}
				}
				await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA foreign_keys = " + (foreignKeys ? "ON" : "OFF"), CancellationToken.None).ConfigureAwait(false);
			}

			async Task<bool> _CommitAsync(int index)
			{
				DbTransaction current = transaction!;
				transaction = null;
				try
				{
					await current.CommitAsync(n).ConfigureAwait(false);
					return true;
				}
				catch(Exception ex) when (ex is DbException or InvalidOperationException)
				{
					int number = Math.Clamp(index, 1, Math.Max(1, statements.Count));
					rval.Errors.Add(new(number, ((lines.Length == 0) ? 1 : lines[number - 1]), "COMMIT", ex.Message));
					rval.Stopped = rval.RolledBack = true;
					return false;
				}
				finally { await current.DisposeAsync().ConfigureAwait(false); }
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}


	/// <summary>Imports tables and views from an SQLite database file.</summary>
	/// <param name="file">File.</param>
	/// <param name="options">Options.</param>
	/// <param name="progress">Progress that gets a text for each table and view, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the file is the database itself, or with
	///                                              <see cref="SqliteImportExisting.ERROR"/> when objects exist already.</exception>
	/// <remarks>The file is attached to the catalog connection and copied in one transaction, with foreign keys off; an error changes
	///          nothing.</remarks>
	public async Task ImportDatabaseAsync(string file, SqliteImportOptions options, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(file);
		ArgumentNullException.ThrowIfNull(options);

		file = Path.GetFullPath(file);
		if(!File.Exists(file)) { throw new FileNotFoundException("sqlite:import.error.nofile".LookUp("The file $FILE does not exist.", ("FILE", file)), file); }

		SqliteDatabaseSettings settings = await _Database.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
		if((!string.IsNullOrEmpty(settings.File)) && string.Equals(Path.GetFullPath(settings.File), file, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("sqlite:import.error.self".LookUp("The database cannot be imported into itself."));
		}

		await _Database.Catalog.UseConnectionAsync(async (connection, n) =>
		{
			await SqliteCatalog._ReadAsync(connection, "ATTACH DATABASE @f AS " + _SqliteCopy._Quote(_ALIAS), n, ("@f", file)).ConfigureAwait(false);
			bool foreignKeys = false;
			try
			{
				foreignKeys = await _SqliteCopy._ForeignKeysOffAsync(connection, n).ConfigureAwait(false);
				_SqliteCopyPlan plan = await _SqliteCopy._ReadPlanAsync(connection, null, _ALIAS, options.Tables, options.Views, options.Indexes, options.Triggers, n).ConfigureAwait(false);

				await using DbTransaction transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);
				await _SqliteCopy._CopyAsync(connection, transaction, plan, _ALIAS, _Database._Schema, options.Existing, options.Data,
											 m => progress?.Report("sqlite:import.progress".LookUp("Importing $NAME…", ("NAME", m.Name))), n).ConfigureAwait(false);
				await transaction.CommitAsync(n).ConfigureAwait(false);
			}
			finally
			{
				if(foreignKeys) { await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA foreign_keys = ON", CancellationToken.None).ConfigureAwait(false); }
				await SqliteCatalog._ExecuteAsync(connection, null, "DETACH DATABASE " + _SqliteCopy._Quote(_ALIAS), CancellationToken.None).ConfigureAwait(false);
			}
		}, cancellationToken).ConfigureAwait(false);
	}
}
