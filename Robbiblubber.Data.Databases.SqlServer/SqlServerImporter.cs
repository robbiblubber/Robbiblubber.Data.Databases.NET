namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Microsoft.Data.SqlClient;

using Robbiblubber.Localization;



/// <summary>This class imports into a SQL Server database: it executes SQL scripts with <c>GO</c> batches, for example scripts of
///          <see cref="SqlServerExporter"/>, of SSMS (Generate Scripts) or of sqlcmd.</summary>
/// <remarks><para>The script is split as the editor splits it: at <c>GO</c> lines, and batches without context at semicolons.
///          <c>GO n</c> repeats the batch before it. Client commands and sqlcmd commands (<c>:setvar</c>, <c>:r</c> and the others)
///          are skipped; sqlcmd variables are not replaced.</para>
///          <para>The import runs on the catalog connection in the database it is created for, not on the connections of the
///          editors, so the catalog cannot be used while it runs. The database of the connection and the settings that scripts
///          often change (<c>XACT_ABORT</c>, <c>IMPLICIT_TRANSACTIONS</c>, <c>NOCOUNT</c>, <c>ANSI_NULLS</c>,
///          <c>QUOTED_IDENTIFIER</c>) are reset at the end, and a transaction is never left open.</para></remarks>
public sealed class SqlServerImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint of a statement.</summary>
	private const string _SAVEPOINT = "_rqoon_import";

	/// <summary>Minimum time between two progress reports, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly SqlServerCatalog _Catalog;

	/// <summary>Database, NULL for the database of the connection.</summary>
	private readonly string? _Database;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the server.</param>
	/// <param name="database">Database the script runs in; NULL for the database of the connection.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a SQL Server catalog.</exception>
	public SqlServerImporter(ICatalog catalog, string? database = null)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as SqlServerCatalog) ?? throw new ArgumentException("The catalog is not a SQL Server catalog.", nameof(catalog)));
		_Database = (string.IsNullOrWhiteSpace(database) ? null : database);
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
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.CommandTimeout = 0;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the state of the transaction of the connection (<c>XACT_STATE()</c>).</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns 1 for an open transaction, -1 for a transaction that can only be rolled back, 0 for none.</returns>
	private static async Task<int> _GetStateAsync(DbConnection connection)
	{
		object? value = (await SqlServerCatalog._ReadAsync(connection, "SELECT XACT_STATE()", CancellationToken.None).ConfigureAwait(false)).FirstOrDefault()?[0];
		return ((value is null) ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets the message and the line of an error.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="line">Line of the start of the batch in the script.</param>
	/// <returns>Returns the message and the line of the error in the script.</returns>
	private static (string Message, int Line) _GetError(Exception exception, int line)
	{
		if((exception is SqlException ex) && (ex.Errors.Count > 0))
		{
			Microsoft.Data.SqlClient.SqlError error = ex.Errors[0];
			return (string.Join(" ", ex.Errors.Cast<Microsoft.Data.SqlClient.SqlError>().Where(m => m.Class > 10).Select(m => m.Message).DefaultIfEmpty(error.Message)),
					line + Math.Max(0, error.LineNumber - 1));
		}
		return (_SqlServerOdbcException._Wrap(exception).Message, line);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets the database the script runs in, NULL for the database of the connection.</summary>
	public string? Database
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
	/// <returns>Returns the result; failed statements are in <see cref="SqlServerScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; in one transaction, nothing has been
	///                                              changed then, otherwise the statements before stay executed.</exception>
	/// <remarks><para>Errors of statements do not throw: they are reported in the result, with the line of the error in the
	///          script where SqlClient reports it, otherwise with the line of the statement.</para>
	///          <para>A transaction that a script without <see cref="SqlServerScriptOptions.Transaction"/> leaves open is committed
	///          when the script has run to its end, otherwise rolled back.</para></remarks>
	public async Task<SqlServerScriptResult> ExecuteScriptAsync(string script, SqlServerScriptOptions? options = null, IProgress<string>? progress = null,
																CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = SqlServerLanguage.Instance.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		SqlServerScriptResult rval = new() { Statements = statements.Count };
		bool single = options.Transaction;
		bool savepoints = (single && (!options.StopOnError));
		bool _Skip(SqlStatement m) => ((m.Kind == SqlStatementKind.CLIENT_COMMAND) || ((m.Kind == SqlStatementKind.OTHER) && (m.Verb == SqlServerLanguage.SQLCMD_VERB)) ||
									   (single && (m.Kind == SqlStatementKind.TRANSACTION)) || (m.Text.Trim().Length == 0));

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			string? home = SqlServerCatalog._String((await SqlServerCatalog._ReadAsync(connection, "SELECT DB_NAME()", n).ConfigureAwait(false)).FirstOrDefault()?[0]);
			if(_Database is not null) { await _ExecuteAsync(connection, "USE " + SqlServerCatalog._Quote(_Database), n).ConfigureAwait(false); }

			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			bool open = false, ended = false;

			// executes a statement; returns FALSE if it has failed, and sets Stopped if the script stops
			async Task<bool> _RunAsync(int index, string text)
			{
				if(savepoints) { await _ExecuteAsync(connection, "SAVE TRANSACTION " + _SAVEPOINT, n).ConfigureAwait(false); }
				try
				{
					await _ExecuteAsync(connection, text, n).ConfigureAwait(false);
					return true;
				}
				catch(Exception ex) when ((ex is DbException or InvalidOperationException) && (!n.IsCancellationRequested))
				{
					(string message, int at) = _GetError(ex, lines[index]);
					rval.Errors.Add(new(index + 1, at, statements[index].Text, message));

					int state = await _GetStateAsync(connection).ConfigureAwait(false);
					if(single && (state != 1))
					{
						if(state == -1) { await _ExecuteAsync(connection, "ROLLBACK TRANSACTION", CancellationToken.None).ConfigureAwait(false); }
						open = false;
						rval.Stopped = rval.RolledBack = true;
						return false;
					}
					if(options.StopOnError)
					{
						rval.Stopped = true;
						if(single)
						{
							await _ExecuteAsync(connection, "ROLLBACK TRANSACTION", CancellationToken.None).ConfigureAwait(false);
							open = false;
							rval.RolledBack = true;
						}
						return false;
					}
					if(savepoints) { await _ExecuteAsync(connection, "ROLLBACK TRANSACTION " + _SAVEPOINT, CancellationToken.None).ConfigureAwait(false); }
					return false;
				}
			}

			try
			{
				if(single && statements.Any(m => !_Skip(m)))
				{
					await _ExecuteAsync(connection, "BEGIN TRANSACTION", n).ConfigureAwait(false);
					open = true;
				}

				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					if(_Skip(statements[i]))
					{
						rval.Skipped++;
						continue;
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("sqlserver:import.progress.script".LookUp("Statement $number of $count…", ("number", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																												   ("count", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					bool ok = true;
					if((statements[i].Kind == SqlStatementKind.OTHER) && (statements[i].Verb == SqlServerLanguage.GO_VERB))
					{
						int count = SqlServerLanguage._GetRepeatCount(statements[i]);
						IReadOnlyList<SqlStatement> batch = SqlServerLanguage._GetRepeatedBatch(statements[i]);
						for(int run = 2; ok && (run <= count); run++)
						{
							foreach(SqlStatement j in batch.Where(m => !_Skip(m)))
							{
								if(!(ok = await _RunAsync(i, j.Text).ConfigureAwait(false))) { break; }
							}
						}
					}
					else { ok = await _RunAsync(i, statements[i].Text).ConfigureAwait(false); }

					if(rval.Stopped) { return; }
					if(ok) { rval.Executed++; }
				}

				if(open)
				{
					open = false;
					try
					{
						await _ExecuteAsync(connection, "IF @@TRANCOUNT > 0 COMMIT TRANSACTION", n).ConfigureAwait(false);
					}
					catch(Exception ex) when (ex is DbException or InvalidOperationException)
					{
						int number = Math.Max(1, statements.Count);
						rval.Errors.Add(new(number, ((lines.Length == 0) ? 1 : lines[number - 1]), "COMMIT", ex.Message));
						rval.Stopped = rval.RolledBack = true;
					}
				}
				ended = true;
			}
			finally
			{
				try
				{
					if(await _GetStateAsync(connection).ConfigureAwait(false) is int state && (state != 0))
					{
						bool commit = (ended && (!single) && (state == 1));
						await _ExecuteAsync(connection, (commit ? "WHILE @@TRANCOUNT > 0 COMMIT TRANSACTION" : "ROLLBACK TRANSACTION"), CancellationToken.None).ConfigureAwait(false);
						if(commit) { rval.CommittedOpenTransaction = true; }
						else { rval.RolledBack = true; }
					}
				}
				finally
				{
					await _ExecuteAsync(connection, "SET XACT_ABORT OFF; SET IMPLICIT_TRANSACTIONS OFF; SET NOCOUNT OFF; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON",
										CancellationToken.None).ConfigureAwait(false);
					if(home is not null) { await _ExecuteAsync(connection, "USE " + SqlServerCatalog._Quote(home), CancellationToken.None).ConfigureAwait(false); }
				}
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}
}
