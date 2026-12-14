namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a database of an SQLite connection: the main database or an attached database.</summary>
/// <remarks><para>The qualified name of the main database is empty, so its objects have unqualified names.</para>
///          <para>The main database is always called <c>main</c>, so it is shown with the name of its file; attached databases are
///          shown with their alias and the name of their file, for example <c>archive (archive.db)</c>. Databases in memory keep
///          their name.</para></remarks>
public sealed class SqliteDatabaseItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the database without directory, NULL for a database in memory or without file.</summary>
	private readonly string? _FileName;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="schema">Schema name (alias) of the database.</param>
	/// <param name="file">Database file as set in the connection, NULL if unknown.</param>
	internal SqliteDatabaseItem(SqliteCatalog catalog, string schema, string? file): base(catalog, null, schema, CatalogKind.Database, true)
	{
		File = file;
		_FileName = _GetFileName(file);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file name of a database file without directory.</summary>
	/// <param name="file">Database file: a path, a <c>file:</c> URI or a special name such as <c>:memory:</c>.</param>
	/// <returns>Returns the file name, NULL for an empty or special name.</returns>
	private static string? _GetFileName(string? file)
	{
		if(string.IsNullOrWhiteSpace(file) || file.StartsWith(':')) { return null; }

		if(file.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
		{
			file = file[5..];
			int n = file.IndexOf('?');
			if(n >= 0) { file = file[..n]; }
			if(file.StartsWith(':')) { return null; }
		}

		string rval = Path.GetFileName(file.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar));
		return ((rval.Length == 0) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the tables or views.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="views">Determines if views are loaded.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	/// <remarks>The schema table (<c>sqlite_schema</c>, <c>sqlite_temp_schema</c> for <c>temp</c>) is listed as a system table, like
	///          <c>sqlite_sequence</c>.</remarks>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadObjectsAsync(CatalogFolder folder, bool views, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT t.name, t.type, t.ncol, t.wr, t.strict, CASE WHEN t.type = 'table' THEN EXISTS (SELECT 1 FROM pragma_foreign_key_list(t.name, @s)) ELSE 0 END " +
																		  "FROM pragma_table_list t WHERE t.schema = @s AND t.type IN (" +
																		  (views ? "'view'" : "'table', 'virtual', 'shadow'") + ") " +
																		  "ORDER BY t.name COLLATE NOCASE", cancellationToken, ("@s", _Schema)).ConfigureAwait(false);

		return rows.Select(m => (ICatalogItem) new SqliteTableItem((SqliteCatalog) Catalog, folder, this, SqliteCatalog._String(m[0])!,
																	SqliteCatalog._String(m[1])!, (int) SqliteCatalog._Long(m[2]),
																	(SqliteCatalog._Long(m[3]) != 0), (SqliteCatalog._Long(m[4]) != 0), (SqliteCatalog._Long(m[5]) != 0)))
				   .ToList();
	}



	/// <summary>Reads the value of a pragma of this database.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="name">Pragma name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the value, NULL if the pragma returns nothing.</returns>
	private async Task<object?> _PragmaAsync(DbConnection connection, string name, CancellationToken cancellationToken)
	{
		return (await SqliteCatalog._ReadAsync(connection, "PRAGMA " + _QuotedSchema + "." + name, cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema name (alias) of the database.</summary>
	internal string _Schema
	{
		get { return Name; }
	}


	/// <summary>Gets the prefix for qualified names of objects in this database, empty for the main database.</summary>
	internal string _Prefix
	{
		get { return ((QualifiedName.Length == 0) ? string.Empty : (QualifiedName + ".")); }
	}


	/// <summary>Gets the quoted schema name, for SQL that needs an explicit schema.</summary>
	internal string _QuotedSchema
	{
		get { return SqliteLanguage.Instance.QuoteIdentifier(_Schema); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database file as set in the connection, NULL if unknown.</summary>
	public string? File
	{
		get;
	}


	/// <summary>Gets if the database is an attached database, not the main database.</summary>
	public bool IsAttached
	{
		get { return (!string.Equals(Name, "main", StringComparison.OrdinalIgnoreCase)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the settings of the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the settings.</returns>
	public Task<SqliteDatabaseSettings> GetSettingsAsync(CancellationToken cancellationToken = default)
	{
		return Catalog.UseConnectionAsync(async (m, n) =>
		{
			return new SqliteDatabaseSettings(_Schema)
			{
				File = SqliteCatalog._String((await SqliteCatalog._ReadAsync(m, "SELECT file FROM pragma_database_list WHERE name = @s", n, ("@s", _Schema)).ConfigureAwait(false))
											  .FirstOrDefault()?[0]),
				PageSize = SqliteCatalog._Long(await _PragmaAsync(m, "page_size", n).ConfigureAwait(false)),
				PageCount = SqliteCatalog._Long(await _PragmaAsync(m, "page_count", n).ConfigureAwait(false)),
				Encoding = (SqliteCatalog._String(await _PragmaAsync(m, "encoding", n).ConfigureAwait(false)) ?? string.Empty),
				JournalMode = (SqliteCatalog._String(await _PragmaAsync(m, "journal_mode", n).ConfigureAwait(false)) ?? "DELETE").ToUpperInvariant(),
				AutoVacuum = SqliteDatabaseSettings._GetAutoVacuum(SqliteCatalog._Long(await _PragmaAsync(m, "auto_vacuum", n).ConfigureAwait(false))),
				UserVersion = SqliteCatalog._Long(await _PragmaAsync(m, "user_version", n).ConfigureAwait(false)),
				ApplicationId = SqliteCatalog._Long(await _PragmaAsync(m, "application_id", n).ConfigureAwait(false))
			};
		}, cancellationToken);
	}


	/// <summary>Checks the database or a table.</summary>
	/// <param name="type">Check.</param>
	/// <param name="table">Table that is checked, NULL for the whole database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the problems found, an empty list if there are none.</returns>
	/// <remarks><para>Integrity and quick checks report at most 100 problems, as SQLite does by default; the messages are those of
	///          SQLite. A foreign key check reports every row that refers to a missing row, also if foreign keys are not
	///          enforced.</para>
	///          <para>The check reads the whole database or table, which may take a while for large files.</para></remarks>
	public Task<IReadOnlyList<SqliteCheckIssue>> CheckAsync(SqliteCheckType type, string? table = null, CancellationToken cancellationToken = default)
	{
		string arg = ((table is null) ? string.Empty : ("(" + SqliteLanguage.Instance.QuoteIdentifier(table) + ")"));

		return Catalog.UseConnectionAsync<IReadOnlyList<SqliteCheckIssue>>(async (m, n) =>
		{
			if(type != SqliteCheckType.FOREIGN_KEYS)
			{
				string pragma = ((type == SqliteCheckType.QUICK) ? "quick_check" : "integrity_check");
				List<object?[]> rows = await SqliteCatalog._ReadAsync(m, "PRAGMA " + _QuotedSchema + "." + pragma + arg, n).ConfigureAwait(false);

				return rows.Select(r => (SqliteCatalog._String(r[0]) ?? string.Empty).Trim()).Where(r => !r.Equals("ok", StringComparison.OrdinalIgnoreCase))
						   .Select(r => new SqliteCheckIssue(type, table, null, r)).ToList();
			}

			List<object?[]> violations = await SqliteCatalog._ReadAsync(m, "PRAGMA " + _QuotedSchema + ".foreign_key_check" + arg, n).ConfigureAwait(false);
			Dictionary<(string, long), string> messages = [];
			List<SqliteCheckIssue> rval = [];

			foreach(object?[] i in violations)
			{
				string name = (SqliteCatalog._String(i[0]) ?? string.Empty);
				string parent = (SqliteCatalog._String(i[2]) ?? string.Empty);
				long id = SqliteCatalog._Long(i[3]);

				if(!messages.TryGetValue((name, id), out string? message))
				{
					List<object?[]> keys = await SqliteCatalog._ReadAsync(m, "SELECT \"from\", \"to\" FROM pragma_foreign_key_list(@t, @s) WHERE id = @i ORDER BY seq",
																		   n, ("@t", name), ("@s", _Schema), ("@i", id)).ConfigureAwait(false);
					string from = string.Join(", ", keys.Select(r => SqliteCatalog._String(r[0])));
					string to = string.Join(", ", keys.Select(r => SqliteCatalog._String(r[1])).OfType<string>());

					message = ((to.Length == 0) ? "sqlite:check.foreignkey".LookUp("$COLUMNS: no row in $PARENT.", ("COLUMNS", from), ("PARENT", parent))
												: "sqlite:check.foreignkey.columns".LookUp("$COLUMNS: no row in $PARENT ($REFERENCES).", ("COLUMNS", from), ("PARENT", parent), ("REFERENCES", to)));
					messages[(name, id)] = message;
				}
				rval.Add(new SqliteCheckIssue(type, name, ((i[1] is null) ? null : SqliteCatalog._Long(i[1])), message));
			}
			return rval;
		}, cancellationToken);
	}


	/// <summary>Changes the settings of the database.</summary>
	/// <param name="original">Existing settings.</param>
	/// <param name="target">New settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are invalid or SQLite keeps another journal mode, for
	///                                              example WAL for a database in memory.</exception>
	/// <remarks>The statements of <see cref="SqliteDatabaseSettings.GetStatements"/> are executed one after the other without a
	///          transaction, because pragmas and VACUUM cannot run in one. A statement that fails stops the change; the statements
	///          before it stay executed.</remarks>
	public Task ApplySettingsAsync(SqliteDatabaseSettings original, SqliteDatabaseSettings target, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(original);
		ArgumentNullException.ThrowIfNull(target);
		if(target.GetError(original) is string error) { throw new InvalidOperationException(error); }

		return Catalog.UseConnectionAsync(async (m, n) =>
		{
			foreach(string i in target.GetStatements(original))
			{
				List<object?[]> rows = await SqliteCatalog._ReadAsync(m, i, n).ConfigureAwait(false);
				if(!i.Contains(".journal_mode = ", StringComparison.Ordinal)) { continue; }

				string mode = (SqliteCatalog._String(rows.FirstOrDefault()?[0]) ?? string.Empty);
				if(!string.Equals(mode, target.JournalMode, StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException("sqlite:database.error.journal".LookUp("SQLite keeps the journal mode $MODE; $TARGET is not possible for this database.",
																				   ("MODE", mode.ToUpperInvariant()), ("TARGET", target.JournalMode.ToUpperInvariant())));
				}
			}
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The file name for the main database, the alias followed by the file name for attached databases.</remarks>
	public override string DisplayName
	{
		get
		{
			if(_FileName is null) { return Name; }
			return (string.Equals(Name, "main", StringComparison.OrdinalIgnoreCase) ? _FileName : (Name + " (" + _FileName + ")"));
		}
	}


	/// <inheritdoc/>
	/// <remarks>Empty for the main database, the quoted alias for attached databases.</remarks>
	public override string QualifiedName
	{
		get { return (string.Equals(Name, "main", StringComparison.OrdinalIgnoreCase) ? string.Empty : SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([new CatalogFolder(Catalog, this, "databases:folder.tables", "Tables", (m, n) => _LoadObjectsAsync(m, false, n),
																			   contentKind: CatalogKind.Table),
															 new CatalogFolder(Catalog, this, "databases:folder.views", "Views", (m, n) => _LoadObjectsAsync(m, true, n),
																			   contentKind: CatalogKind.View)]);
	}


	/// <inheritdoc/>
	/// <remarks>The definition is a script: <c>ATTACH DATABASE</c> for an attached database, a comment with the file and the size,
	///          and the pragmas that can be set (<c>journal_mode</c>, <c>auto_vacuum</c>, <c>user_version</c>,
	///          <c>application_id</c>).</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<string?>(async (m, n) =>
		{
			string? file = SqliteCatalog._String((await SqliteCatalog._ReadAsync(m, "SELECT file FROM pragma_database_list WHERE name = @s", n, ("@s", _Schema))
																   .ConfigureAwait(false)).FirstOrDefault()?[0]);
			long pageSize = SqliteCatalog._Long(await _PragmaAsync(m, "page_size", n).ConfigureAwait(false));
			long pageCount = SqliteCatalog._Long(await _PragmaAsync(m, "page_count", n).ConfigureAwait(false));
			string? encoding = SqliteCatalog._String(await _PragmaAsync(m, "encoding", n).ConfigureAwait(false));
			string? journal = SqliteCatalog._String(await _PragmaAsync(m, "journal_mode", n).ConfigureAwait(false));
			long vacuum = SqliteCatalog._Long(await _PragmaAsync(m, "auto_vacuum", n).ConfigureAwait(false));
			long version = SqliteCatalog._Long(await _PragmaAsync(m, "user_version", n).ConfigureAwait(false));
			long application = SqliteCatalog._Long(await _PragmaAsync(m, "application_id", n).ConfigureAwait(false));

			bool main = string.Equals(_Schema, "main", StringComparison.OrdinalIgnoreCase);
			bool temp = string.Equals(_Schema, "temp", StringComparison.OrdinalIgnoreCase);
			StringBuilder rval = new();

			if(string.IsNullOrEmpty(file))
			{
				rval.Append("-- ").AppendLine("sqlite:definition.memory".LookUp("Database $NAME in memory", ("NAME", _Schema)));
			}
			else
			{
				if(!(main || temp)) { rval.Append("ATTACH DATABASE ").Append('\'').Append(file.Replace("'", "''")).Append('\'').Append(" AS ").Append(_QuotedSchema).AppendLine(";"); }
				rval.Append("-- ").AppendLine("sqlite:definition.database".LookUp("Database $NAME: $FILE", ("NAME", _Schema), ("FILE", file)));
			}
			rval.Append("-- ").AppendLine("sqlite:definition.size".LookUp("Size: $SIZE bytes ($PAGES pages of $PAGESIZE bytes), encoding $ENCODING",
																		  ("SIZE", (pageSize * pageCount).ToString("N0", CultureInfo.CurrentCulture)),
																		  ("PAGES", pageCount.ToString("N0", CultureInfo.CurrentCulture)),
																		  ("PAGESIZE", pageSize.ToString("N0", CultureInfo.CurrentCulture)),
																		  ("ENCODING", encoding ?? "?")));

			string prefix = ("PRAGMA " + _QuotedSchema + ".");
			if(!string.IsNullOrEmpty(journal)) { rval.Append(prefix).Append("journal_mode = ").Append(journal.ToUpperInvariant()).AppendLine(";"); }
			rval.Append(prefix).Append("auto_vacuum = ").Append(vacuum switch { 1 => "FULL", 2 => "INCREMENTAL", _ => "NONE" }).AppendLine(";");
			rval.Append(prefix).Append("user_version = ").Append(version.ToString(CultureInfo.InvariantCulture)).AppendLine(";");
			rval.Append(prefix).Append("application_id = ").Append(application.ToString(CultureInfo.InvariantCulture)).AppendLine(";");

			return rval.ToString();
		}, cancellationToken);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<IReadOnlyList<CatalogProperty>>(async (m, n) =>
		{
			object? file = (await SqliteCatalog._ReadAsync(m, "SELECT file FROM pragma_database_list WHERE name = @s", n, ("@s", _Schema)).ConfigureAwait(false))
						   .FirstOrDefault()?[0];
			long pageSize = SqliteCatalog._Long(await _PragmaAsync(m, "page_size", n).ConfigureAwait(false));
			long pageCount = SqliteCatalog._Long(await _PragmaAsync(m, "page_count", n).ConfigureAwait(false));

			return [new CatalogProperty("file", "databases:property.file".LookUp("File"), file),
					new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), pageSize * pageCount),
					new CatalogProperty("pagesize", "sqlite:property.pagesize".LookUp("Page size"), pageSize),
					new CatalogProperty("pagecount", "sqlite:property.pagecount".LookUp("Page count"), pageCount),
					new CatalogProperty("encoding", "sqlite:property.encoding".LookUp("Encoding"), await _PragmaAsync(m, "encoding", n).ConfigureAwait(false)),
					new CatalogProperty("journalmode", "sqlite:property.journalmode".LookUp("Journal mode"), await _PragmaAsync(m, "journal_mode", n).ConfigureAwait(false)),
					new CatalogProperty("autovacuum", "sqlite:property.autovacuum".LookUp("Auto vacuum"), await _PragmaAsync(m, "auto_vacuum", n).ConfigureAwait(false)),
					new CatalogProperty("userversion", "sqlite:property.userversion".LookUp("User version"), await _PragmaAsync(m, "user_version", n).ConfigureAwait(false))];
		}, cancellationToken);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return [new CatalogSqlAction("vacuum", "sqlite:action.vacuum", "Compact Database", CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM,
									 m => "VACUUM " + _QuotedSchema),
				new CatalogSqlAction("analyze", "sqlite:action.analyze", "Analyze", CatalogActionOption.REFRESH_ITEM, m => "ANALYZE " + _QuotedSchema)];
	}
}
