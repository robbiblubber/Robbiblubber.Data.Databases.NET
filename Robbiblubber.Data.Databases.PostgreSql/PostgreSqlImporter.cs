namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Npgsql;

using Robbiblubber.Localization;



/// <summary>This class imports into a PostgreSQL database: it executes SQL scripts, for example scripts of
///          <see cref="PostgreSqlExporter"/> or of pg_dump in the plain format.</summary>
/// <remarks><para>The import runs on the catalog connection with the search path of the connection, not on the connections of the
///          editors, so the catalog cannot be used while it runs. Settings that the script changes are reset at the end, and a
///          transaction is never left open.</para>
///          <para><c>COPY … FROM stdin</c> with its data is executed as psql executes it; without Npgsql (as guest of ODBC), the
///          data is inserted with <c>INSERT</c> statements (<see cref="_PostgreSqlCopy"/>). Commands of psql (<c>\restrict</c>,
///          <c>\connect</c> and others) are skipped.</para></remarks>
public sealed class PostgreSqlImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint of a statement.</summary>
	private const string _SAVEPOINT = "_rqoon_import";

	/// <summary>Name of the savepoint that checks for an open transaction.</summary>
	private const string _CHECK_SAVEPOINT = "_rqoon_check";

	/// <summary>SQL state of an aborted transaction.</summary>
	private const string _IN_FAILED_TRANSACTION = "25P02";

	/// <summary>SQL state of a statement that needs a transaction.</summary>
	private const string _NO_ACTIVE_TRANSACTION = "25P01";

	/// <summary>Minimum time between two progress reports, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly PostgreSqlCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the database.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a PostgreSQL catalog.</exception>
	public PostgreSqlImporter(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as PostgreSqlCatalog) ?? throw new ArgumentException("The catalog is not a PostgreSQL catalog.", nameof(catalog)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _ExecuteAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		(string Command, string Data)? copy = PostgreSqlLanguage.Instance._GetCopy(sql);
		if((copy is (string command, string data)) && (connection is NpgsqlConnection npgsql))
		{
			await using TextWriter writer = await npgsql.BeginTextImportAsync(command, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(data.AsMemory(), cancellationToken).ConfigureAwait(false);
			return;
		}

		IEnumerable<string> statements = ((copy is (string c, string d)) ? _PostgreSqlCopy._ToInserts(c, d).Statements : [sql]);
		foreach(string i in statements)
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = i;
			cmd.CommandTimeout = 0;
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
	}


	/// <summary>Removes the commands of psql (<c>\restrict</c>, <c>\connect</c> and others) from the start of a statement; each
	///          ends at the end of its line.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the statement without the commands, NULL if nothing is left to execute.</returns>
	private static string? _RemoveMetaCommands(string text)
	{
		for(int count = 0; ; count++)
		{
			int n = -1;
			foreach(SqlToken i in PostgreSqlLanguage.Instance.Tokenize(text))
			{
				if((i.Kind != SqlTokenKind.WHITESPACE) && (i.Kind != SqlTokenKind.COMMENT)) { n = i.Start; break; }
			}
			if(n < 0) { return null; }

			if((text[n] != '\\') || (n + 1 >= text.Length) || (!char.IsLetter(text[n + 1]))) { return ((count == 0) ? text : text[n..]); }

			int eol = text.IndexOf('\n', n);
			if(eol < 0) { return null; }
			text = text[(eol + 1)..];
		}
	}


	/// <summary>Ends a transaction that the script has left open.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="commit">Determines if an open transaction is committed; an aborted transaction is always rolled back.</param>
	/// <returns>Returns TRUE if a transaction has been committed, FALSE if it has been rolled back, NULL if none was open.</returns>
	/// <remarks>A savepoint shows the state: it needs a transaction, and it fails in an aborted transaction.</remarks>
	private static async Task<bool?> _EndTransactionAsync(DbConnection connection, bool commit)
	{
		try
		{
			await _ExecuteAsync(connection, "SAVEPOINT " + _CHECK_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
			await _ExecuteAsync(connection, "RELEASE SAVEPOINT " + _CHECK_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
		}
		catch(DbException ex) when (ex.SqlState == _NO_ACTIVE_TRANSACTION) { return null; }
		catch(DbException ex) when (ex.SqlState == _IN_FAILED_TRANSACTION) { commit = false; }

		await _ExecuteAsync(connection, (commit ? "COMMIT" : "ROLLBACK"), CancellationToken.None).ConfigureAwait(false);
		return commit;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes an SQL script.</summary>
	/// <param name="script">Script.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <param name="progress">Progress that gets the number of the running statement, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result; failed statements are in <see cref="PostgreSqlScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; in one transaction, nothing has been
	///                                              changed then, otherwise the statements before stay executed.</exception>
	/// <remarks><para>The script is split as the editor splits it; client commands are skipped. Errors of statements do not throw:
	///          they are reported in the result.</para>
	///          <para>A transaction that a script without <see cref="PostgreSqlScriptOptions.Transaction"/> leaves open is committed
	///          when the script has run to its end, otherwise rolled back.</para></remarks>
	public async Task<PostgreSqlScriptResult> ExecuteScriptAsync(string script, PostgreSqlScriptOptions? options = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = PostgreSqlLanguage.Instance.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start + statements[i].SqlOffset, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		PostgreSqlScriptResult rval = new() { Statements = statements.Count };
		bool single = options.Transaction;
		bool savepoints = (single && (!options.StopOnError));
		bool _Skip(SqlStatement m) => ((m.Kind == SqlStatementKind.CLIENT_COMMAND) || (single && (m.Kind == SqlStatementKind.TRANSACTION)));

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			_SearchPath path = await PostgreSqlCatalog._GetSearchPathAsync(connection, n).ConfigureAwait(false);
			await PostgreSqlCatalog._ReadAsync(connection, "SELECT set_config('search_path', @p, false)", n, ("p", path.Text)).ConfigureAwait(false);

			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			DbTransaction? transaction = null;
			bool ended = false;

			try
			{
				if(single && statements.Any(m => !_Skip(m))) { transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false); }

				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					string? text = (_Skip(statements[i]) ? null : _RemoveMetaCommands(statements[i].Text));
					if(text is null)
					{
						rval.Skipped++;
						continue;
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("postgresql:import.progress.script".LookUp("Statement $number of $count…", ("number", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																													("count", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					if(savepoints) { await _ExecuteAsync(connection, "SAVEPOINT " + _SAVEPOINT, n).ConfigureAwait(false); }
					try
					{
						await _ExecuteAsync(connection, text, n).ConfigureAwait(false);
						if(savepoints) { await _ExecuteAsync(connection, "RELEASE SAVEPOINT " + _SAVEPOINT, n).ConfigureAwait(false); }
						rval.Executed++;
					}
					catch(Exception ex) when ((ex is DbException or NotSupportedException) && (!n.IsCancellationRequested))
					{
						rval.Errors.Add(new(i + 1, lines[i], statements[i].Text, ((ex is PostgresException m) ? PostgreSqlInterpreter._GetMessageText(m.MessageText, m.Detail, m.Hint) : ex.Message)));
						if(options.StopOnError)
						{
							rval.Stopped = true;
							if(transaction is not null)
							{
								await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
								await transaction.DisposeAsync().ConfigureAwait(false);
								transaction = null;
								rval.RolledBack = true;
							}
							return;
						}
						if(savepoints)
						{
							await _ExecuteAsync(connection, "ROLLBACK TO SAVEPOINT " + _SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
							await _ExecuteAsync(connection, "RELEASE SAVEPOINT " + _SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
						}
					}
				}

				if(transaction is not null)
				{
					DbTransaction current = transaction;
					transaction = null;
					try
					{
						await current.CommitAsync(n).ConfigureAwait(false);
					}
					catch(Exception ex) when (ex is DbException or InvalidOperationException)
					{
						int number = Math.Max(1, statements.Count);
						rval.Errors.Add(new(number, ((lines.Length == 0) ? 1 : lines[number - 1]), "COMMIT", ex.Message));
						rval.Stopped = rval.RolledBack = true;
					}
					finally { await current.DisposeAsync().ConfigureAwait(false); }
				}
				ended = true;
			}
			finally
			{
				try
				{
					if(transaction is not null)
					{
						await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
						await transaction.DisposeAsync().ConfigureAwait(false);
						rval.RolledBack = true;
					}
					else if(await _EndTransactionAsync(connection, (ended && (!single))).ConfigureAwait(false) is bool committed)
					{
						if(committed) { rval.CommittedOpenTransaction = true; }
						else { rval.RolledBack = true; }
					}
				}
				finally
				{
					await PostgreSqlCatalog._ReadAsync(connection, "RESET ALL", CancellationToken.None).ConfigureAwait(false);
					await PostgreSqlCatalog._ReadAsync(connection, "SELECT set_config('search_path', 'pg_catalog', false)", CancellationToken.None).ConfigureAwait(false);
				}
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}
}
