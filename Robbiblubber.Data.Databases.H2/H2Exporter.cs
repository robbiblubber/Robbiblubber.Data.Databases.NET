namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class exports from an H2 database: it writes SQL scripts with <c>SCRIPT</c> of H2.</summary>
/// <remarks><para><c>SCRIPT</c> runs without <c>TO</c>: H2 returns the statements as rows, so the script is written on the client,
///          also when the database is on a server. The statements are written as H2 returns them: in an order that H2 can run,
///          with foreign keys and checks at the end and with LOBs as literals. <see cref="H2Importer"/> runs the scripts.</para>
///          <para>The export runs on the catalog connection, so the catalog cannot be used while it runs.</para></remarks>
public sealed class H2Exporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Minimum time between two progress reports, in milliseconds.</summary>
	private const int _REPORT_INTERVAL = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statements of users, roles and rights.</summary>
	private static readonly Regex _UserStatement = new("^(?:CREATE\\s+(?:USER|ROLE)|ALTER\\s+USER|GRANT|REVOKE)\\s", RegexOptions.IgnoreCase);

	/// <summary>Owner of a schema in <c>CREATE SCHEMA</c>.</summary>
	private static readonly Regex _SchemaOwner = new("^(CREATE\\s+SCHEMA\\s+(?:IF\\s+NOT\\s+EXISTS\\s+)?\"(?:[^\"]|\"\")*\")\\s+AUTHORIZATION\\s+\"(?:[^\"]|\"\")*\"",
													 RegexOptions.IgnoreCase);

	/// <summary>INSERT statement.</summary>
	private static readonly Regex _Insert = new("^INSERT\\s", RegexOptions.IgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly H2Catalog _Catalog;

	/// <summary>Options.</summary>
	private readonly H2ExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the database.</param>
	/// <param name="options">Options, NULL for the defaults (the whole database).</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not an H2 catalog.</exception>
	public H2Exporter(ICatalog catalog, H2ExportOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as H2Catalog) ?? throw new ArgumentException("The catalog is not an H2 catalog.", nameof(catalog)));
		_Options = (options ?? new());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the whole database is exported.</summary>
	private bool _Whole
	{
		get { return (_Options.Items.Count == 0); }
	}


	/// <summary>Gets if the users, roles and rights are exported.</summary>
	private bool _Users
	{
		get { return (_Options.Users && _Options.Structure && _Whole); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prepares a statement of <c>SCRIPT</c> for the export.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="structure">Determines if the structure is exported; FALSE keeps only INSERT statements.</param>
	/// <param name="users">Determines if users, roles and rights are exported; FALSE removes them and the owners of the
	///                     schemas.</param>
	/// <returns>Returns the statement without trailing white space, NULL if it is not exported.</returns>
	internal static string? _Filter(string? statement, bool structure, bool users)
	{
		string rval = (statement ?? string.Empty).Trim();
		if((rval.Length == 0) || (rval == ";")) { return null; }

		if(!structure) { return (_Insert.IsMatch(rval) ? rval : null); }
		if(!users)
		{
			if(_UserStatement.IsMatch(rval)) { return null; }
			rval = _SchemaOwner.Replace(rval, "$1");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the first word of a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the word in upper case.</returns>
	private static string _GetVerb(string statement)
	{
		int n = 0;
		while((n < statement.Length) && (!char.IsWhiteSpace(statement[n]))) { n++; }
		return statement[..n].ToUpperInvariant();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the <c>SCRIPT</c> statement of the options.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement.</returns>
	/// <exception cref="InvalidOperationException">Thrown when neither structure nor data are exported, or when the items hold no
	///                                             schema, table or view.</exception>
	internal async Task<string> _GetCommandAsync(CancellationToken cancellationToken)
	{
		if((!_Options.Structure) && (!_Options.Data)) { throw new InvalidOperationException("Neither the structure nor the data are exported."); }

		List<string> rval = ["SCRIPT"];
		if(!_Options.Data) { rval.Add("NODATA"); }
		if(_Options.OneRowPerInsert) { rval.Add("SIMPLE"); }
		if(_Options.ColumnNames) { rval.Add("COLUMNS"); }
		if(!(_Users && _Options.Passwords)) { rval.Add("NOPASSWORDS"); }
		if(!(_Options.Settings && _Options.Structure)) { rval.Add("NOSETTINGS"); }
		if(_Options.Drop && _Options.Structure) { rval.Add("DROP"); }

		if(_Whole) { return string.Join(" ", rval); }

		List<H2SchemaItem> schemas = _Options.Items.OfType<H2SchemaItem>().Distinct().ToList();
		List<H2TableItem> tables = _Options.Items.OfType<H2TableItem>().Distinct().ToList();
		if((schemas.Count == 0) && (tables.Count == 0)) { throw new InvalidOperationException("The items hold no schema, table or view."); }

		if(tables.Count == 0)
		{
			rval.Add("SCHEMA " + string.Join(", ", schemas.Select(m => H2Catalog._ScriptName(m.Name))));
			return string.Join(" ", rval);
		}

		List<string> names = [];
		foreach(H2SchemaItem i in schemas)
		{
			foreach(_H2Row j in await _Catalog._GetTablesAsync(i.Name, cancellationToken).ConfigureAwait(false))
			{
				if(j._Text("TABLE_NAME") is string name) { names.Add(H2Catalog._ScriptName(i.Name, name)); }
			}
		}
		names.AddRange(tables.Select(m => H2Catalog._ScriptName(m.SchemaName, m.Name)));

		rval.Add("TABLE " + string.Join(", ", names.Distinct(StringComparer.Ordinal)));
		return string.Join(" ", rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets the options.</summary>
	public H2ExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets the number of the written statements, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the options export nothing (<see cref="H2ExportOptions.Structure"/>
	///                                             and <see cref="H2ExportOptions.Data"/> off, or no schema, table or view in
	///                                             <see cref="H2ExportOptions.Items"/>).</exception>
	public async Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		string command = await _GetCommandAsync(cancellationToken).ConfigureAwait(false);
		string database = (_Catalog.Items.FirstOrDefault()?.Name ?? string.Empty);
		bool structure = _Options.Structure, users = _Users;

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			await writer.WriteLineAsync("-- " + "h2:export.header".LookUp("H2 export of database $name", ("name", database))).ConfigureAwait(false);
			await writer.WriteLineAsync("-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).ConfigureAwait(false);

			Stopwatch watch = Stopwatch.StartNew();
			long reported = -_REPORT_INTERVAL;
			int count = 0;
			string? verb = null;
			bool multiline = false;

			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = command;
			cmd.CommandTimeout = 0;
			await using DbDataReader reader = await cmd.ExecuteReaderAsync(n).ConfigureAwait(false);
			while(await reader.ReadAsync(n).ConfigureAwait(false))
			{
				string? statement = _Filter((reader.IsDBNull(0) ? null : reader.GetString(0)), structure, users);
				if(statement is null) { continue; }

				string v = _GetVerb(statement);
				bool lines = statement.Contains('\n');
				if((verb is null) || (v != verb) || lines || multiline) { await writer.WriteLineAsync().ConfigureAwait(false); }
				await writer.WriteLineAsync(statement.ReplaceLineEndings(writer.NewLine)).ConfigureAwait(false);
				verb = v;
				multiline = lines;
				count++;

				if((watch.ElapsedMilliseconds - reported) >= _REPORT_INTERVAL)
				{
					reported = watch.ElapsedMilliseconds;
					progress?.Report("h2:export.progress".LookUp("$count statements written…", ("count", count.ToString("N0", CultureInfo.CurrentCulture))));
				}
			}
			await writer.FlushAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets the number of the written statements, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the options export nothing.</exception>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}
}
