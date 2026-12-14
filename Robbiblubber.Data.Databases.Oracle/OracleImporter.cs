namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;



/// <summary>This class imports into an Oracle database: it executes SQL scripts, for example scripts of
///          <see cref="OracleExporter"/> or scripts for SQL*Plus.</summary>
/// <remarks><para>The import runs on the catalog connection, not on the connections of the editors, so the catalog cannot be used
///          while it runs. As in SQL*Plus, the statements run in a transaction that DDL statements commit; it is committed when the
///          script has run to its end, otherwise rolled back. The current schema (<c>ALTER SESSION SET CURRENT_SCHEMA</c>) is reset
///          at the end; other session settings that the script changes stay set.</para>
///          <para>Of the SQL*Plus commands, <c>EXEC</c> is executed as a PL/SQL block; the others (<c>SET</c>, <c>PROMPT</c>,
///          <c>@</c> and so on) are skipped. PL/SQL units, triggers and views that are created with compilation errors are
///          reported as errors.</para></remarks>
public sealed class OracleImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Minimum time between two progress reports, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly OracleCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the database.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not an Oracle catalog.</exception>
	public OracleImporter(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as OracleCatalog) ?? throw new ArgumentException("The catalog is not an Oracle catalog.", nameof(catalog)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text to execute for a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the text, NULL if the statement is skipped.</returns>
	private static string? _GetText(SqlStatement statement)
	{
		if((statement.Kind != SqlStatementKind.OTHER) || (statement.Verb != OracleLanguage.SQLPLUS_VERB)) { return statement.Text; }

		(string command, string args) = OracleLanguage._ParseSqlPlusCommand(statement.Text);
		if(((command == "EXEC") || (command == "EXECUTE")) && (args.Length > 0)) { return ("BEGIN " + args + "; END;"); }
		return null;
	}


	/// <summary>Executes a statement.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Transaction.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _ExecuteAsync(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = ((connection is OracleConnection) ? sql : OracleCatalog._GetGuestText(sql));
		cmd.CommandTimeout = 0;
		cmd.Transaction = transaction;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
	/// <returns>Returns the result; failed statements are in <see cref="OracleScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; the changes since the last commit
	///                                              have been rolled back.</exception>
	/// <remarks>The script is split as the editor splits it. Errors of statements do not throw: they are reported in the
	///          result.</remarks>
	public async Task<OracleScriptResult> ExecuteScriptAsync(string script, OracleScriptOptions? options = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = OracleLanguage.Instance.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start + statements[i].SqlOffset, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		OracleScriptResult rval = new() { Statements = statements.Count };

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			string? schema = OracleCatalog._String((await OracleCatalog._ReadAsync(connection, "SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') FROM DUAL", n).ConfigureAwait(false))[0][0]);

			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			DbTransaction? transaction = null;

			try
			{
				if(options.Schema is not null) { await OracleCatalog._ExecuteAsync(connection, "ALTER SESSION SET CURRENT_SCHEMA = " + _Catalog._Quote(options.Schema), n).ConfigureAwait(false); }
				transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);

				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					string? text = _GetText(statements[i]);
					if(text is null)
					{
						rval.Skipped++;
						continue;
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("oracle:import.progress.script".LookUp("Statement $number of $count…", ("number", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																											  ("count", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					try
					{
						await _ExecuteAsync(connection, transaction, text, n).ConfigureAwait(false);
						await _Catalog._CheckCompilationAsync(connection, text, n).ConfigureAwait(false);
						rval.Executed++;
					}
					catch(Exception ex) when ((ex is DbException or NotSupportedException) && (!n.IsCancellationRequested))
					{
						rval.Errors.Add(new(i + 1, lines[i], statements[i].Text, ex.Message));
						if(options.StopOnError)
						{
							rval.Stopped = true;
							return;
						}
					}
				}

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
				}
				finally
				{
					if(schema is not null) { await OracleCatalog._ExecuteAsync(connection, "ALTER SESSION SET CURRENT_SCHEMA = " + _Catalog._Quote(schema), CancellationToken.None).ConfigureAwait(false); }
				}
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}
}
