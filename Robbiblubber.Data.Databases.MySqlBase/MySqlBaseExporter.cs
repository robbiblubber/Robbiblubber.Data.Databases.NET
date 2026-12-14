namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class exports objects of a database of the MySQL family to an SQL script, as the command line client and
///          <see cref="MySqlBaseImporter"/> run it.</summary>
/// <remarks><para>The objects are written per database: sequences, tables, functions, procedures and views (views in the order of
///          their dependencies), then the rows, the values of the sequences, the triggers and the events, so the rows are loaded
///          without triggers. Foreign keys stay in their tables; the script turns <c>foreign_key_checks</c> off while it runs.</para>
///          <para>Routines, triggers and events are enclosed in <c>DELIMITER ;;</c> lines and created with the <c>sql_mode</c>
///          they have been created with, events also with their time zone. The script restores the settings of the session at its
///          end.</para>
///          <para>The rows are read in one transaction with a consistent snapshot, so the rows of InnoDB tables are consistent.
///          Times of the type <c>TIMESTAMP</c> are read and written in UTC. Generated columns are not exported as data; invisible
///          columns are. System-versioned tables (MariaDB) are exported with their current rows.</para>
///          <para>The export runs on the catalog connection, so the catalog cannot be used while it runs.</para></remarks>
public sealed class MySqlBaseExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of the text of an INSERT statement before it is ended.</summary>
	private const int _MAX_INSERT_LENGTH = 1_000_000;

	/// <summary>SQL mode of the script, as <c>mysqldump</c> uses it: zeros in auto increment columns are kept, backslashes escape.</summary>
	private const string _SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";

	/// <summary>Time zone of the script.</summary>
	private const string _TIME_ZONE = "+00:00";

	/// <summary>Delimiter of routines, triggers and events in the script.</summary>
	private const string _DELIMITER = ";;";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the DEFINER clause at the start of a CREATE statement.</summary>
	private static readonly Regex _DefinerPattern = new(@"(?<=^\s*CREATE\s+(?:OR\s+REPLACE\s+)?(?:ALGORITHM\s*=\s*\w+\s+)?)DEFINER\s*=\s*(?:`(?:[^`]|``)*`|'(?:[^']|'')*'|[^\s@]+)" +
														@"(?:@(?:`(?:[^`]|``)*`|'(?:[^']|'')*'|\S+))?\s+",
														RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the start of a CREATE DATABASE statement without IF NOT EXISTS.</summary>
	private static readonly Regex _CreateDatabasePattern = new(@"^\s*CREATE\s+(?:DATABASE|SCHEMA)\s+(?!IF\s+NOT\s+EXISTS\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Data types whose values are written as hexadecimal literals.</summary>
	private static readonly HashSet<string> _BinaryTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		"binary", "varbinary", "tinyblob", "blob", "mediumblob", "longblob", "geometry", "point", "linestring", "polygon", "multipoint",
		"multilinestring", "multipolygon", "geometrycollection", "geomcollection", "vector"
	};

	/// <summary>Data types whose values are written as numbers.</summary>
	private static readonly HashSet<string> _NumericTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		"tinyint", "smallint", "mediumint", "int", "integer", "bigint", "decimal", "numeric", "float", "double", "real", "year"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Options.</summary>
	private readonly MySqlBaseExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the items.</param>
	/// <param name="options">Options.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a catalog of the MySQL family.</exception>
	public MySqlBaseExporter(ICatalog catalog, MySqlBaseExportOptions options)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(options);

		_Catalog = ((catalog as MySqlBaseCatalog) ?? throw new ArgumentException("The catalog is not a MySQL or MariaDB catalog.", nameof(catalog)));
		_Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL literal of a text, as <c>mysqldump</c> writes it.</summary>
	/// <param name="text">Text, NULL for NULL.</param>
	/// <returns>Returns the literal: NULL or a string in single quotes, with backslash escapes for backslashes, quotes, line
	///          breaks, NUL and Ctrl+Z.</returns>
	/// <remarks>The literal needs a SQL mode without <c>NO_BACKSLASH_ESCAPES</c>. Line breaks are written as escapes, so a change
	///          of the line endings of the script does not change the data.</remarks>
	internal static string _Literal(string? text)
	{
		if(text is null) { return "NULL"; }

		StringBuilder rval = new("'", text.Length + 8);
		foreach(char i in text)
		{
			switch(i)
			{
				case '\\': rval.Append(@"\\"); break;
				case '\'': rval.Append(@"\'"); break;
				case '\n': rval.Append(@"\n"); break;
				case '\r': rval.Append(@"\r"); break;
				case '\0': rval.Append(@"\0"); break;
				case '\x1A': rval.Append(@"\Z"); break;
				default: rval.Append(i); break;
			}
		}
		return rval.Append('\'').ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes text; its line breaks become the line breaks of the writer.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns a task.</returns>
	private static Task _WriteAsync(TextWriter writer, string text)
	{
		return writer.WriteAsync(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", writer.NewLine));
	}


	/// <summary>Gets the text of a statement with a delimiter.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="delimiter">Delimiter.</param>
	/// <returns>Returns the statement, ending with the delimiter.</returns>
	private static string _Statement(string sql, string delimiter = ";")
	{
		sql = sql.Trim();
		if(delimiter == ";") { return (sql.EndsWith(';') ? sql : (sql + ";")); }
		return (sql + delimiter);
	}


	/// <summary>Gets the names that a statement mentions.</summary>
	/// <param name="language">Language.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the names without quotes.</returns>
	private static HashSet<string> _GetNames(ISqlLanguage language, string sql)
	{
		HashSet<string> rval = new(StringComparer.Ordinal);
		foreach(SqlToken i in language.Tokenize(sql))
		{
			if(i.Kind == SqlTokenKind.IDENTIFIER) { rval.Add(i.GetText(sql)); }
			else if(i.Kind == SqlTokenKind.QUOTED_IDENTIFIER)
			{
				string text = i.GetText(sql);
				if(text.Length >= 2) { rval.Add(text[1..^1].Replace("``", "`")); }
			}
		}
		return rval;
	}


	/// <summary>Orders views by their dependencies, otherwise by their names.</summary>
	/// <param name="language">Language.</param>
	/// <param name="views">Views of one database.</param>
	/// <returns>Returns the views in the order of creation. A view depends on the views whose names it mentions; a dependency cycle
	///          is broken at the first view by name.</returns>
	private static List<_Unit> _OrderViews(ISqlLanguage language, IReadOnlyList<_Unit> views)
	{
		Dictionary<_Unit, HashSet<string>> open = views.ToDictionary(m => m, m => _GetNames(language, m.Create ?? string.Empty));
		HashSet<string> names = new(views.Select(m => m.Name), StringComparer.Ordinal);
		foreach(KeyValuePair<_Unit, HashSet<string>> i in open)
		{
			i.Value.IntersectWith(names);
			i.Value.Remove(i.Key.Name);
		}

		List<_Unit> rval = new(views.Count);
		while(open.Count > 0)
		{
			_Unit next = (open.Where(m => m.Value.Count == 0).Select(m => m.Key).OrderBy(m => m.Name, StringComparer.Ordinal).FirstOrDefault() ??
						  open.Keys.OrderBy(m => m.Name, StringComparer.Ordinal).First());
			open.Remove(next);
			rval.Add(next);
			foreach(HashSet<string> i in open.Values) { i.Remove(next.Name); }
		}
		return rval;
	}


	/// <summary>Gets the order of a kind in the script.</summary>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the order: sequences, tables, functions, procedures, views, events.</returns>
	private static int _GetOrder(CatalogKind kind)
	{
		if(kind == CatalogKind.Sequence) { return 0; }
		if(kind == CatalogKind.Table) { return 1; }
		if(kind == CatalogKind.Function) { return 2; }
		if(kind == CatalogKind.Procedure) { return 3; }
		if(kind == CatalogKind.View) { return 4; }
		return 5;
	}


	/// <summary>Gets the keyword of a kind in CREATE and DROP statements.</summary>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the keyword.</returns>
	private static string _GetKeyword(CatalogKind kind)
	{
		if(kind == CatalogKind.Sequence) { return "SEQUENCE"; }
		if(kind == CatalogKind.Table) { return "TABLE"; }
		if(kind == CatalogKind.Function) { return "FUNCTION"; }
		if(kind == CatalogKind.Procedure) { return "PROCEDURE"; }
		if(kind == CatalogKind.View) { return "VIEW"; }
		return "EVENT";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the DEFINER clause of a statement unless the options keep it.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement.</returns>
	private string _Definer(string sql)
	{
		return (_Options.Definers ? sql : _DefinerPattern.Replace(sql, string.Empty, 1));
	}


	/// <summary>Collects the units of the items of the options.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the units, without duplicates.</returns>
	private async Task<List<_Unit>> _CollectAsync(CancellationToken cancellationToken)
	{
		List<_Unit> rval = new();
		HashSet<string> keys = new(StringComparer.Ordinal);

		void _Add(ICatalogItem item, string database, CatalogKind kind)
		{
			if(keys.Add(kind.Key + "\0" + database + "\0" + item.Name)) { rval.Add(new(item, database, item.Name, kind)); }
		}

		async Task _AddAsync(ICatalogItem item)
		{
			cancellationToken.ThrowIfCancellationRequested();
			switch(item)
			{
				case MySqlBaseDatabaseItem database:
					foreach(ICatalogItem i in await database.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case CatalogFolder folder:
					if(folder.Parent is not MySqlBaseDatabaseItem) { break; }
					foreach(ICatalogItem i in await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case MySqlBaseTableItem table:
					if(((table.Kind == CatalogKind.Table) || (table.Kind == CatalogKind.View)) && (table.TableType != "SYSTEM VIEW")) { _Add(table, table.Database, table.Kind); }
					break;
				case MySqlBaseObjectItem obj:
					if((obj.Kind == CatalogKind.Sequence) || (obj.Kind == CatalogKind.Function) || (obj.Kind == CatalogKind.Procedure) || (obj.Kind == MySqlBaseKinds.Event))
					{
						_Add(obj, obj.Database, obj.Kind);
					}
					break;
			}
		}

		foreach(ICatalogItem i in _Options.Items) { await _AddAsync(i).ConfigureAwait(false); }
		return rval;
	}


	/// <summary>Reads the statements of a unit.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="unit">Unit.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>A statement that cannot be read (the object no longer exists, or the user may not see it) stays NULL.</remarks>
	private async Task _LoadAsync(DbConnection connection, _Unit unit, CancellationToken cancellationToken)
	{
		string name = _Catalog._Qualify(unit.Database, unit.Name);
		object?[]? row;
		try
		{
			row = (await MySqlBaseCatalog._ReadAsync(connection, "SHOW CREATE " + _GetKeyword(unit.Kind) + " " + name, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		}
		catch(DbException) { row = null; }
		if(row is null) { return; }

		if((unit.Kind == CatalogKind.Function) || (unit.Kind == CatalogKind.Procedure))
		{
			unit.SqlMode = MySqlBaseCatalog._String(row[1]);
			unit.Create = MySqlBaseCatalog._String(row[2]);
		}
		else if(unit.Kind == MySqlBaseKinds.Event)
		{
			unit.SqlMode = MySqlBaseCatalog._String(row[1]);
			unit.TimeZone = MySqlBaseCatalog._String(row[2]);
			unit.Create = MySqlBaseCatalog._String(row[3]);
		}
		else { unit.Create = MySqlBaseCatalog._String(row[1]); }

		if(unit.Create is null) { return; }
		unit.Create = _Definer(unit.Create.Trim());
		if((unit.Kind != CatalogKind.Table) || (!_Options.Triggers)) { return; }

		List<object?[]> triggers = await MySqlBaseCatalog._ReadAsync(connection, "SELECT TRIGGER_NAME FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = @d AND EVENT_OBJECT_TABLE = @t " +
																				 "ORDER BY ACTION_TIMING = 'AFTER', EVENT_MANIPULATION, ACTION_ORDER", cancellationToken,
																	 ("d", unit.Database), ("t", unit.Name)).ConfigureAwait(false);
		foreach(object?[] i in triggers)
		{
			string trigger = MySqlBaseCatalog._String(i[0])!;
			object?[]? t = (await MySqlBaseCatalog._ReadAsync(connection, "SHOW CREATE TRIGGER " + _Catalog._Qualify(unit.Database, trigger), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			if((t is not null) && (MySqlBaseCatalog._String(t[2]) is string sql)) { unit.Triggers.Add((trigger, _Definer(sql.Trim()), MySqlBaseCatalog._String(t[1]))); }
		}
	}


	/// <summary>Writes the rows of a table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="unit">Table.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows.</returns>
	/// <remarks>Numbers are written as they are, bits as binary literals, binary and spatial values as hexadecimal literals, all
	///          other values as strings in the character set of the connection.</remarks>
	private async Task<long> _WriteRowsAsync(DbConnection connection, _Unit unit, TextWriter writer, CancellationToken cancellationToken)
	{
		List<object?[]> columns = await MySqlBaseCatalog._ReadAsync(connection, "SELECT COLUMN_NAME, DATA_TYPE, EXTRA FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t " +
																				"ORDER BY ORDINAL_POSITION", cancellationToken, ("d", unit.Database), ("t", unit.Name)).ConfigureAwait(false);
		List<(string Name, char Format)> list = new();
		foreach(object?[] i in columns)
		{
			string extra = (MySqlBaseCatalog._String(i[2]) ?? string.Empty).ToUpperInvariant();
			if(extra.Contains("VIRTUAL GENERATED", StringComparison.Ordinal) || extra.Contains("STORED GENERATED", StringComparison.Ordinal) ||
			   extra.Contains("PERSISTENT GENERATED", StringComparison.Ordinal)) { continue; }

			string type = (MySqlBaseCatalog._String(i[1]) ?? string.Empty);
			char format = (type.Equals("bit", StringComparison.OrdinalIgnoreCase) ? 'B' : (_BinaryTypes.Contains(type) ? 'X' : (_NumericTypes.Contains(type) ? 'N' : 'S')));
			list.Add((MySqlBaseCatalog._String(i[0])!, format));
		}
		if(list.Count == 0) { return 0; }

		string insert = ("INSERT INTO " + MySqlBaseCatalog._Backtick(unit.Name) + " (" + string.Join(", ", list.Select(m => MySqlBaseCatalog._Backtick(m.Name))) + ") VALUES");
		int perInsert = Math.Max(1, _Options.RowsPerInsert);
		long rval = 0;
		int inStatement = 0, length = 0;

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandTimeout = 0;
		cmd.CommandText = ("SELECT " + string.Join(", ", list.Select(m => m.Format switch
		{
			'B' => ("BIN(" + MySqlBaseCatalog._Backtick(m.Name) + " + 0)"),
			'X' => ("HEX(" + MySqlBaseCatalog._Backtick(m.Name) + ")"),
			_ => ("CAST(" + MySqlBaseCatalog._Backtick(m.Name) + " AS CHAR)")
		})) + " FROM " + _Catalog._Qualify(unit.Database, unit.Name));

		await using DbDataReader rd = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		StringBuilder text = new();
		while(await rd.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			text.Clear();
			text.Append((inStatement == 0) ? (insert + "\n    (") : ",\n    (");
			for(int i = 0; i < list.Count; i++)
			{
				if(i > 0) { text.Append(", "); }

				string? value = (rd.IsDBNull(i) ? null : MySqlBaseCatalog._String(rd.GetValue(i)));
				if(value is null) { text.Append("NULL"); }
				else
				{
					switch(list[i].Format)
					{
						case 'B': text.Append("b'").Append(value).Append('\''); break;
						case 'X': text.Append("X'").Append(value).Append('\''); break;
						case 'N': text.Append(value); break;
						default: text.Append(_Literal(value)); break;
					}
				}
			}
			text.Append(')');
			rval++;
			inStatement++;
			length += text.Length;
			if((inStatement >= perInsert) || (length >= _MAX_INSERT_LENGTH))
			{
				text.Append(";\n");
				inStatement = length = 0;
			}

			await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);
		}
		if(inStatement > 0) { await _WriteAsync(writer, ";\n").ConfigureAwait(false); }
		if(rval > 0) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }

		return rval;
	}


	/// <summary>Writes the statements of one database.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="units">Units of the database.</param>
	/// <param name="use">Determines if the database is selected with <c>USE</c>.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private async Task _WriteDatabaseAsync(DbConnection connection, string database, List<_Unit> units, bool use, TextWriter writer, IProgress<string>? progress,
										   CancellationToken cancellationToken)
	{
		bool structure = _Options.Structure;
		string mode = _SQL_MODE;

		async Task _ModeAsync(string? value)
		{
			value ??= _SQL_MODE;
			if(value == mode) { return; }
			await _WriteAsync(writer, "SET SESSION sql_mode = " + _Literal(value) + ";\n").ConfigureAwait(false);
			mode = value;
		}

		async Task _ProgramAsync(string sql)
		{
			await _WriteAsync(writer, "DELIMITER " + _DELIMITER + "\n" + _Statement(sql, _DELIMITER) + "\nDELIMITER ;\n\n").ConfigureAwait(false);
		}

		if(use)
		{
			await _WriteAsync(writer, "--\n-- " + "mysqlbase:export.database".LookUp("Database $name", ("name", database)) + "\n--\n\n").ConfigureAwait(false);
			if(_Options.CreateDatabase)
			{
				object?[]? row = (await MySqlBaseCatalog._ReadAsync(connection, "SHOW CREATE DATABASE " + MySqlBaseCatalog._Backtick(database), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
				string create = ((row is not null) && (MySqlBaseCatalog._String(row[1]) is string sql)) ? sql.Trim() : ("CREATE DATABASE " + MySqlBaseCatalog._Backtick(database));
				await _WriteAsync(writer, _Statement(_CreateDatabasePattern.Replace(create, "CREATE DATABASE IF NOT EXISTS ", 1)) + "\n").ConfigureAwait(false);
			}
			await _WriteAsync(writer, "USE " + MySqlBaseCatalog._Backtick(database) + ";\n\n").ConfigureAwait(false);
		}

		ISqlLanguage language = _Catalog.Provider.Language;
		List<_Unit> ordered = [.. units.Where(m => _GetOrder(m.Kind) < 4).OrderBy(m => _GetOrder(m.Kind)).ThenBy(m => m.Name, StringComparer.Ordinal),
							   .. _OrderViews(language, units.Where(m => m.Kind == CatalogKind.View).ToList()),
							   .. units.Where(m => m.Kind == MySqlBaseKinds.Event).OrderBy(m => m.Name, StringComparer.Ordinal)];
		foreach(_Unit i in ordered.Where(m => m.Create is null))
		{
			await _WriteAsync(writer, "-- " + "mysqlbase:export.unreadable".LookUp("The definition of $name cannot be read.", ("name", _Catalog._Qualify(i.Database, i.Name))) + "\n\n").ConfigureAwait(false);
		}
		ordered.RemoveAll(m => m.Create is null);

		if(structure)
		{
			if(_Options.Drop)
			{
				StringBuilder drop = new();
				foreach(_Unit i in ordered.AsEnumerable().Reverse()) { drop.Append("DROP " + _GetKeyword(i.Kind) + " IF EXISTS " + MySqlBaseCatalog._Backtick(i.Name) + ";\n"); }
				if(drop.Length > 0) { await _WriteAsync(writer, drop.Append('\n').ToString()).ConfigureAwait(false); }
			}

			foreach(_Unit i in ordered.Where(m => m.Kind != MySqlBaseKinds.Event))
			{
				cancellationToken.ThrowIfCancellationRequested();
				if((i.Kind == CatalogKind.Function) || (i.Kind == CatalogKind.Procedure))
				{
					await _ModeAsync(i.SqlMode).ConfigureAwait(false);
					await _ProgramAsync(i.Create!).ConfigureAwait(false);
				}
				else
				{
					await _ModeAsync(null).ConfigureAwait(false);
					await _WriteAsync(writer, _Statement(i.Create!) + "\n\n").ConfigureAwait(false);
				}
			}
			await _ModeAsync(null).ConfigureAwait(false);
		}

		if(_Options.Data)
		{
			foreach(_Unit i in ordered.Where(m => m.Kind == CatalogKind.Table))
			{
				cancellationToken.ThrowIfCancellationRequested();
				progress?.Report("mysqlbase:export.progress".LookUp("Exporting $name…", ("name", _Catalog._Qualify(i.Database, i.Name))));
				await _WriteRowsAsync(connection, i, writer, cancellationToken).ConfigureAwait(false);
			}

			StringBuilder values = new();
			foreach(_Unit i in ordered.Where(m => m.Kind == CatalogKind.Sequence))
			{
				object?[]? row = (await MySqlBaseCatalog._ReadAsync(connection, "SELECT next_not_cached_value FROM " + _Catalog._Qualify(i.Database, i.Name), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
				if((row is not null) && (MySqlBaseCatalog._Long(row[0]) is long value))
				{
					values.Append("DO SETVAL(" + MySqlBaseCatalog._Backtick(i.Name) + ", " + value.ToString(CultureInfo.InvariantCulture) + ", 0);\n");
				}
			}
			if(values.Length > 0) { await _WriteAsync(writer, values.Append('\n').ToString()).ConfigureAwait(false); }
		}

		if(structure)
		{
			if(_Options.Triggers)
			{
				foreach((string Name, string Sql, string? SqlMode) i in ordered.Where(m => m.Kind == CatalogKind.Table).SelectMany(m => m.Triggers))
				{
					await _ModeAsync(i.SqlMode).ConfigureAwait(false);
					await _ProgramAsync(i.Sql).ConfigureAwait(false);
				}
			}
			foreach(_Unit i in ordered.Where(m => m.Kind == MySqlBaseKinds.Event))
			{
				await _ModeAsync(i.SqlMode).ConfigureAwait(false);
				bool zone = ((i.TimeZone is string tz) && (tz != _TIME_ZONE));
				if(zone) { await _WriteAsync(writer, "SET SESSION time_zone = " + _Literal(i.TimeZone) + ";\n").ConfigureAwait(false); }
				await _ProgramAsync(i.Create!).ConfigureAwait(false);
				if(zone) { await _WriteAsync(writer, "SET SESSION time_zone = " + _Literal(_TIME_ZONE) + ";\n\n").ConfigureAwait(false); }
			}
			await _ModeAsync(null).ConfigureAwait(false);
		}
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
	public MySqlBaseExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>The time zone of the catalog connection is UTC while the export runs, and is restored afterwards.</remarks>
	public async Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		List<_Unit> units = await _CollectAsync(cancellationToken).ConfigureAwait(false);
		List<string> databases = units.Select(m => m.Database).Distinct(StringComparer.Ordinal).ToList();
		bool use = (_Options.CreateDatabase || (databases.Count > 1));

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			string zone = (MySqlBaseCatalog._String((await MySqlBaseCatalog._ReadAsync(connection, "SELECT @@SESSION.time_zone", n).ConfigureAwait(false))[0][0]) ?? "SYSTEM");
			await MySqlBaseCatalog._ReadAsync(connection, "SET SESSION time_zone = '" + _TIME_ZONE + "'", n).ConfigureAwait(false);
			bool transaction = false;
			try
			{
				foreach(_Unit i in units)
				{
					n.ThrowIfCancellationRequested();
					progress?.Report("mysqlbase:export.progress.read".LookUp("Reading $name…", ("name", _Catalog._Qualify(i.Database, i.Name))));
					await _LoadAsync(connection, i, n).ConfigureAwait(false);
				}

				string names = string.Join(", ", databases.Select(MySqlBaseCatalog._Backtick));
				await _WriteAsync(writer, "-- " + "mysqlbase:export.header".LookUp("$product export of $databases", ("product", _Catalog.Features.ProductName), ("databases", names)) + "\n").ConfigureAwait(false);
				await _WriteAsync(writer, "-- " + "mysqlbase:export.server".LookUp("Server version $version", ("version", _Catalog.Features.Version.ToString())) + "\n").ConfigureAwait(false);
				await _WriteAsync(writer, "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\n\n").ConfigureAwait(false);
				await _WriteAsync(writer, "SET NAMES utf8mb4;\n" +
										  "SET @rqoon_sql_mode = @@SESSION.sql_mode, @rqoon_foreign_key_checks = @@SESSION.foreign_key_checks, " +
										  "@rqoon_unique_checks = @@SESSION.unique_checks, @rqoon_time_zone = @@SESSION.time_zone;\n" +
										  "SET SESSION sql_mode = '" + _SQL_MODE + "', foreign_key_checks = 0, unique_checks = 0, time_zone = '" + _TIME_ZONE + "';\n\n").ConfigureAwait(false);

				if(_Options.Data && units.Any(m => (m.Kind == CatalogKind.Table) || (m.Kind == CatalogKind.Sequence)))
				{
					await MySqlBaseCatalog._ReadAsync(connection, "SET TRANSACTION ISOLATION LEVEL REPEATABLE READ", n).ConfigureAwait(false);
					await MySqlBaseCatalog._ReadAsync(connection, "START TRANSACTION WITH CONSISTENT SNAPSHOT, READ ONLY", n).ConfigureAwait(false);
					transaction = true;
				}

				foreach(string i in databases)
				{
					await _WriteDatabaseAsync(connection, i, units.Where(m => m.Database == i).ToList(), use, writer, progress, n).ConfigureAwait(false);
				}

				await _WriteAsync(writer, "SET SESSION sql_mode = @rqoon_sql_mode, foreign_key_checks = @rqoon_foreign_key_checks, unique_checks = @rqoon_unique_checks, " +
										  "time_zone = @rqoon_time_zone;\n").ConfigureAwait(false);
				await writer.FlushAsync(n).ConfigureAwait(false);
			}
			finally
			{
				if(transaction) { await MySqlBaseCatalog._ReadAsync(connection, "COMMIT", CancellationToken.None).ConfigureAwait(false); }
				await MySqlBaseCatalog._ReadAsync(connection, "SET SESSION time_zone = @z", CancellationToken.None, ("z", zone)).ConfigureAwait(false);
			}
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Unit                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes an exported object with its statements.</summary>
	/// <param name="item">Item.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	private sealed class _Unit(ICatalogItem item, string database, string name, CatalogKind kind)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the item.</summary>
		public ICatalogItem Item
		{
			get;
		} = item;


		/// <summary>Gets the database.</summary>
		public string Database
		{
			get;
		} = database;


		/// <summary>Gets the name.</summary>
		public string Name
		{
			get;
		} = name;


		/// <summary>Gets the kind.</summary>
		public CatalogKind Kind
		{
			get;
		} = kind;


		/// <summary>Gets or sets the CREATE statement, NULL if it cannot be read.</summary>
		public string? Create
		{
			get; set;
		}


		/// <summary>Gets or sets the SQL mode of a routine or an event, NULL for others.</summary>
		public string? SqlMode
		{
			get; set;
		}


		/// <summary>Gets or sets the time zone of an event, NULL for others.</summary>
		public string? TimeZone
		{
			get; set;
		}


		/// <summary>Gets the triggers of a table: name, CREATE statement and SQL mode.</summary>
		public List<(string Name, string Sql, string? SqlMode)> Triggers
		{
			get;
		} = [];
	}
}
