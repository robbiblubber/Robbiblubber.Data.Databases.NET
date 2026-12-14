namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class imports into a database of the MySQL family: it executes SQL scripts, for example scripts of
///          <see cref="MySqlBaseExporter"/> or of <c>mysqldump</c> and <c>mariadb-dump</c>.</summary>
/// <remarks><para>The import runs on the catalog connection, not on the connections of the editors, so the catalog cannot be
///          used while it runs. The script is split as the editor splits it: <c>DELIMITER</c> lines change the delimiter and
///          are not sent to the server, client commands are skipped. Executable comments (<c>/*!40101 … */</c>) are sent to the
///          server, which runs them.</para>
///          <para>The settings of the session that scripts usually change (SQL mode, time zone, character sets, checks of foreign
///          keys and unique keys, auto commit) and the selected database are restored at the end. A transaction that the script
///          leaves open is committed when the script has run to its end, otherwise rolled back.</para></remarks>
public sealed class MySqlBaseImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Minimum time between two progress reports, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;

	/// <summary>Query of the settings that are restored.</summary>
	private const string _SETTINGS = "SELECT @@SESSION.sql_mode, @@SESSION.time_zone, @@SESSION.foreign_key_checks, @@SESSION.unique_checks, @@SESSION.autocommit, " +
									 "@@SESSION.character_set_client, @@SESSION.character_set_results, @@SESSION.collation_connection, DATABASE()";

	/// <summary>Statement that restores the settings.</summary>
	private const string _RESTORE = "SET SESSION sql_mode = @a, time_zone = @b, foreign_key_checks = @c, unique_checks = @d, autocommit = @e, " +
									"character_set_client = @f, character_set_results = @g, collation_connection = @h";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the server.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a catalog of the MySQL family.</exception>
	public MySqlBaseImporter(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as MySqlBaseCatalog) ?? throw new ArgumentException("The catalog is not a MySQL or MariaDB catalog.", nameof(catalog)));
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


	/// <summary>Restores the settings of the session.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="settings">Settings, as <see cref="_SETTINGS"/> reads them.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _RestoreAsync(DbConnection connection, object?[] settings)
	{
		await MySqlBaseCatalog._ReadAsync(connection, _RESTORE, CancellationToken.None, ("a", settings[0]), ("b", settings[1]), ("c", settings[2]), ("d", settings[3]),
										  ("e", settings[4]), ("f", settings[5]), ("g", settings[6]), ("h", settings[7])).ConfigureAwait(false);

		string? database = MySqlBaseCatalog._String(settings[8]);
		if(!string.IsNullOrEmpty(database)) { await _ExecuteAsync(connection, "USE " + MySqlBaseCatalog._Backtick(database), CancellationToken.None).ConfigureAwait(false); }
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
	/// <returns>Returns the result; failed statements are in <see cref="MySqlBaseScriptResult.Errors"/>.</returns>
	/// <exception cref="OperationCanceledException">Thrown when the script has been cancelled; the statements before stay
	///                                              executed.</exception>
	/// <remarks>Errors of statements do not throw: they are reported in the result. A database that does not exist in
	///          <see cref="MySqlBaseScriptOptions.Database"/> throws the exception of the server.</remarks>
	public async Task<MySqlBaseScriptResult> ExecuteScriptAsync(string script, MySqlBaseScriptOptions? options = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		options ??= new();

		IReadOnlyList<SqlStatement> statements = _Catalog.Provider.Language.Split(script);
		int[] lines = new int[statements.Count];
		int line = 1, position = 0;
		for(int i = 0; i < statements.Count; i++)
		{
			int start = Math.Min(statements[i].Start + statements[i].SqlOffset, script.Length);
			for(; position < start; position++) { if(script[position] == '\n') { line++; } }
			lines[i] = line;
		}

		MySqlBaseScriptResult rval = new() { Statements = statements.Count };

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			object?[] settings = (await MySqlBaseCatalog._ReadAsync(connection, _SETTINGS, n).ConfigureAwait(false))[0];
			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			bool ended = false;

			try
			{
				if(!string.IsNullOrEmpty(options.Database)) { await _ExecuteAsync(connection, "USE " + MySqlBaseCatalog._Backtick(options.Database), n).ConfigureAwait(false); }

				for(int i = 0; i < statements.Count; i++)
				{
					n.ThrowIfCancellationRequested();
					SqlStatement statement = statements[i];
					string text = statement.Text[Math.Min(statement.SqlOffset, statement.Text.Length)..].Trim();
					if((statement.Kind == SqlStatementKind.CLIENT_COMMAND) || (statement.Verb == MySqlBaseLanguage.DELIMITER_VERB) || (text.Length == 0))
					{
						rval.Skipped++;
						continue;
					}

					if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
					{
						reported = watch.ElapsedMilliseconds;
						progress?.Report("mysqlbase:import.progress".LookUp("Statement $number of $count…", ("number", (i + 1).ToString("N0", CultureInfo.CurrentCulture)),
																										   ("count", statements.Count.ToString("N0", CultureInfo.CurrentCulture))));
					}

					try
					{
						await _ExecuteAsync(connection, statement.Text, n).ConfigureAwait(false);
						rval.Executed++;
					}
					catch(DbException ex) when (!n.IsCancellationRequested)
					{
						rval.Errors.Add(new(i + 1, lines[i], statement.Text, ex.Message));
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
				try
				{
					await _ExecuteAsync(connection, (ended ? "COMMIT" : "ROLLBACK"), CancellationToken.None).ConfigureAwait(false);
				}
				finally { await _RestoreAsync(connection, settings).ConfigureAwait(false); }
			}
		}, cancellationToken).ConfigureAwait(false);

		return rval;
	}
}
