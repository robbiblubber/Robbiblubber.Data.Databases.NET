namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class imports into an H2 database: it executes SQL scripts, for example scripts of <see cref="H2Exporter"/> or of
///          <c>SCRIPT</c> of H2.</summary>
/// <remarks><para>The import runs on the catalog connection, not on the connections of the editors, so the catalog cannot be used
///          while it runs. The script is read and split on the client, so it also runs when the database is on a server.</para>
///          <para>H2 commits each DDL statement: the statements before an error or a cancellation stay executed. A transaction that
///          the script leaves open is committed when the script has run to its end, otherwise rolled back. The schema of the
///          connection is restored at the end.</para></remarks>
public sealed class H2Importer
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
	private readonly H2Catalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the database.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not an H2 catalog.</exception>
	public H2Importer(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as H2Catalog) ?? throw new ArgumentException("The catalog is not an H2 catalog.", nameof(catalog)));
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
	/// <returns>Returns the result; failed statements are in <see cref="H2ScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; the statements before stay
	///                                              executed.</exception>
	/// <remarks>The script is split as the editor splits it; client commands are skipped. Errors of statements do not throw: they
	///          are reported in the result.</remarks>
	public async Task<H2ScriptResult> ExecuteScriptAsync(string script, H2ScriptOptions? options = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = H2Language.Instance.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start + statements[i].SqlOffset, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		H2ScriptResult rval = new() { Statements = statements.Count };

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			List<_H2Row> rows = await _H2Row._ReadAsync(connection, "SELECT CURRENT_SCHEMA AS S", n).ConfigureAwait(false);
			string? schema = rows.FirstOrDefault()?._Text("S");

			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			bool ended = false;

			try
			{
				if(!string.IsNullOrEmpty(options.Schema)) { await _ExecuteAsync(connection, "SET SCHEMA " + H2Catalog._ScriptName(options.Schema), n).ConfigureAwait(false); }

				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					if(statements[i].Kind == SqlStatementKind.CLIENT_COMMAND)
					{
						rval.Skipped++;
						continue;
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("h2:import.progress".LookUp("Statement $number of $count…", ("number", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																									("count", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					try
					{
						await _ExecuteAsync(connection, statements[i].Text, n).ConfigureAwait(false);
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
				ended = true;
			}
			finally
			{
				try { await _ExecuteAsync(connection, (ended ? "COMMIT" : "ROLLBACK"), CancellationToken.None).ConfigureAwait(false); }
				finally
				{
					if(schema is not null) { await _ExecuteAsync(connection, "SET SCHEMA " + H2Catalog._ScriptName(schema), CancellationToken.None).ConfigureAwait(false); }
				}
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}
}
