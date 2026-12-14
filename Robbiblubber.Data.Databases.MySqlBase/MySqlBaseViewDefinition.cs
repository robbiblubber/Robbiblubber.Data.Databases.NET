namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class describes a view of a server of the MySQL family, for the view editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new view.
///          <see cref="GetStatements"/> renames a view with <c>RENAME TABLE</c> and changes it with
///          <c>CREATE OR REPLACE VIEW</c>, which keeps the privileges on the view.</para>
///          <para>The server stores the query in a normalized form: names are quoted and the columns get aliases. MariaDB writes
///          the column names of the view as aliases into the query, so <see cref="Columns"/> is empty for MariaDB views.</para></remarks>
public sealed class MySqlBaseViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The server chooses the algorithm.</summary>
	public const string UNDEFINED = "UNDEFINED";

	/// <summary>The query of the view is merged into the statement that uses the view.</summary>
	public const string MERGE = "MERGE";

	/// <summary>The result of the view is written to a temporary table.</summary>
	public const string TEMPTABLE = "TEMPTABLE";

	/// <summary>The view runs with the privileges of its definer.</summary>
	public const string DEFINER = "DEFINER";

	/// <summary>The view runs with the privileges of the user who uses it.</summary>
	public const string INVOKER = "INVOKER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Expression of the algorithm in <c>SHOW CREATE VIEW</c>.</summary>
	private static readonly Regex _Algorithm = new(@"^CREATE\s+ALGORITHM=(\w+)", (RegexOptions.CultureInvariant | RegexOptions.IgnoreCase));

	/// <summary>Expression of the check option at the end of <c>SHOW CREATE VIEW</c>.</summary>
	private static readonly Regex _CheckOption = new(@"\s+WITH\s+(LOCAL|CASCADED)\s+CHECK\s+OPTION\s*$", (RegexOptions.CultureInvariant | RegexOptions.IgnoreCase));



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseViewDefinition(MySqlBaseCatalog catalog, string database, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a view from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	/// <remarks>If the user may not see the query (privilege <c>SHOW VIEW</c>), the definition is read-only
	///          (<see cref="ReadOnlyReason"/>).</remarks>
	public static async Task<MySqlBaseViewDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? head = (await c._QueryAsync("SELECT CHECK_OPTION, SECURITY_TYPE, DEFINER, IS_UPDATABLE, VIEW_DEFINITION FROM information_schema.VIEWS " +
											   "WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @n", cancellationToken, ("d", database), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(head is null) { return null; }

		string check = (MySqlBaseCatalog._String(head[0]) ?? string.Empty).ToUpperInvariant();
		MySqlBaseViewDefinition rval = new(c, database, name)
		{
			CheckOption = ((check is "LOCAL" or "CASCADED") ? check : null),
			Security = ((MySqlBaseCatalog._String(head[1]) ?? DEFINER).ToUpperInvariant()),
			Definer = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[2])),
			IsUpdatable = MySqlBaseCatalog._Bool(head[3])
		};

		string? create = null;
		try { create = await c._ShowCreateAsync("VIEW", c._Qualify(database, name), 1, cancellationToken).ConfigureAwait(false); }
		catch(DbException) {}

		if(create is null)
		{
			rval.Query = (MySqlBaseCatalog._String(head[4]) ?? string.Empty);
			rval.ReadOnlyReason = "mysqlbase:view.readonly.privilege".LookUp("You may not see the query of the view (privilege SHOW VIEW).");
			return rval;
		}

		rval._Parse(create);
		return rval;
	}


	/// <summary>Executes the query of a view and returns its first rows.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="definition">View.</param>
	/// <param name="rows">Maximum number of rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column names and the rows; NULL values are NULL.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the number of column names does not match the query.</exception>
	/// <remarks>The query is executed in the database of the view, in a read-only transaction that is rolled back. The
	///          default database of the connection is restored.</remarks>
	public static Task<(string[] Columns, List<object?[]> Rows)> PreviewAsync(ICatalog catalog, MySqlBaseViewDefinition definition, int rows, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(definition);

		string sql = ("SELECT * FROM (\n" + _MySqlBaseDefinitions._TrimStatement(definition.Query) + "\n) AS preview LIMIT " + Math.Max(rows, 0).ToString(CultureInfo.InvariantCulture));
		return c.UseConnectionAsync<(string[] Columns, List<object?[]> Rows)>(async (connection, n) =>
		{
			string? current = MySqlBaseCatalog._String((await MySqlBaseCatalog._ReadAsync(connection, "SELECT DATABASE()", n).ConfigureAwait(false))[0][0]);
			await MySqlBaseCatalog._ReadSetsAsync(connection, "USE " + c._Quote(definition.Database), n).ConfigureAwait(false);
			try
			{
				await MySqlBaseCatalog._ReadSetsAsync(connection, "START TRANSACTION READ ONLY", n).ConfigureAwait(false);

				await using DbCommand cmd = connection.CreateCommand();
				cmd.CommandText = sql;

				List<object?[]> rval = [];
				string[] columns;
				await using(DbDataReader re = await cmd.ExecuteReaderAsync(n).ConfigureAwait(false))
				{
					columns = Enumerable.Range(0, re.FieldCount).Select(re.GetName).ToArray();
					if(definition.Columns.Count > 0)
					{
						if(definition.Columns.Count != columns.Length)
						{
							throw new InvalidOperationException("mysqlbase:view.error.columncount".LookUp("The view has $count column names, but the query returns $result columns.",
																										("count", definition.Columns.Count.ToString(CultureInfo.CurrentCulture)),
																										("result", columns.Length.ToString(CultureInfo.CurrentCulture))));
						}
						columns = definition.Columns.Select(m => m.Trim()).ToArray();
					}

					while(await re.ReadAsync(n).ConfigureAwait(false))
					{
						object?[] row = new object?[re.FieldCount];
						for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
						rval.Add(row);
					}
				}
				return (columns, rval);
			}
			finally
			{
				await MySqlBaseCatalog._ReadSetsAsync(connection, "ROLLBACK", CancellationToken.None).ConfigureAwait(false);
				if(current is not null) { await MySqlBaseCatalog._ReadSetsAsync(connection, "USE " + c._Quote(current), CancellationToken.None).ConfigureAwait(false); }
			}
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:view.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("mysqlbase:view.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the algorithm, the column names and the query from the result of <c>SHOW CREATE VIEW</c>.</summary>
	/// <param name="create">Statement.</param>
	private void _Parse(string create)
	{
		Match m = _Algorithm.Match(create);
		if(m.Success) { Algorithm = m.Groups[1].Value.ToUpperInvariant(); }

		int pos = create.IndexOf(" VIEW ", StringComparison.OrdinalIgnoreCase);
		if(pos < 0) { Query = create; return; }

		pos += 6;
		_MySqlBaseDefinitions._ReadQualifiedName(create, ref pos);
		while((pos < create.Length) && (create[pos] == ' ')) { pos++; }
		if((pos < create.Length) && (create[pos] == '('))
		{
			int end = _MySqlBaseDefinitions._FindClosing(create, pos);
			if(end > pos)
			{
				foreach(string i in _MySqlBaseDefinitions._SplitList(create[(pos + 1)..end]))
				{
					int k = 0;
					Columns.Add(_MySqlBaseDefinitions._ReadName(i, ref k));
				}
				pos = (end + 1);
			}
		}

		string rest = create[pos..].TrimStart();
		if(rest.StartsWith("AS", StringComparison.OrdinalIgnoreCase)) { rest = rest[2..]; }
		Query = _CheckOption.Replace(rest, string.Empty).Trim();
	}


	/// <summary>Gets the part of CREATE VIEW from the algorithm to the check option.</summary>
	/// <param name="replace">Determines if <c>CREATE OR REPLACE</c> is written.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreate(bool replace)
	{
		string rval = ("CREATE " + (replace ? "OR REPLACE " : string.Empty));
		string algorithm = (Algorithm ?? UNDEFINED).Trim().ToUpperInvariant();
		if(algorithm != UNDEFINED) { rval += ("ALGORITHM=" + algorithm + " "); }
		rval += _MySqlBaseDefinitions._GetDefinerClause(Definer);
		if((Security ?? DEFINER).Trim().ToUpperInvariant() == INVOKER) { rval += "SQL SECURITY INVOKER "; }

		rval += ("VIEW " + QualifiedName);
		if(Columns.Count > 0) { rval += (" (" + string.Join(", ", Columns.Select(m => _Catalog._Quote(m.Trim()))) + ")"); }
		rval += (" AS\n" + _MySqlBaseDefinitions._TrimStatement(Query));
		if(!string.IsNullOrWhiteSpace(CheckOption)) { rval += ("\nWITH " + CheckOption.Trim().ToUpperInvariant() + " CHECK OPTION"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the names of the columns, unquoted; empty to use the names of the query.</summary>
	public List<string> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the query.</summary>
	public string Query
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the algorithm: <see cref="UNDEFINED"/>, <see cref="MERGE"/> or <see cref="TEMPTABLE"/>.</summary>
	public string Algorithm
	{
		get; set;
	} = UNDEFINED;


	/// <summary>Gets or sets whose privileges the view runs with: <see cref="DEFINER"/> or <see cref="INVOKER"/>.</summary>
	public string Security
	{
		get; set;
	} = DEFINER;


	/// <summary>Gets or sets the definer as <c>user@host</c>; NULL for the current user.</summary>
	public string? Definer
	{
		get; set;
	}


	/// <summary>Gets or sets the check option: <c>LOCAL</c> or <c>CASCADED</c>; NULL for none.</summary>
	/// <remarks>Rows that are inserted or changed through the view must satisfy its WHERE clause.</remarks>
	public string? CheckOption
	{
		get; set;
	}


	/// <summary>Gets if the server lets rows be inserted, changed and deleted through the view.</summary>
	public bool IsUpdatable
	{
		get; private set;
	}


	/// <summary>Gets why the view cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _Catalog._Qualify(Database, Name.Trim()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseViewDefinition Clone()
	{
		MySqlBaseViewDefinition rval = (MySqlBaseViewDefinition) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseViewDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The view needs a name."); }
		if(string.IsNullOrWhiteSpace(_MySqlBaseDefinitions._TrimStatement(Query))) { return _Error("query", "Enter the query of the view."); }
		if(Columns.Any(string.IsNullOrWhiteSpace)) { return _Error("column", "A column name is empty."); }
		if(Columns.Select(m => m.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Columns.Count) { return _Error("duplicate", "The view has a column name twice."); }
		if((Algorithm ?? UNDEFINED).Trim().ToUpperInvariant() is not (UNDEFINED or MERGE or TEMPTABLE)) { return _Error("algorithm", "The algorithm is UNDEFINED, MERGE or TEMPTABLE."); }
		if((Security ?? DEFINER).Trim().ToUpperInvariant() is not (DEFINER or INVOKER)) { return _Error("security", "The security is DEFINER or INVOKER."); }
		if((CheckOption is not null) && (CheckOption.Trim().ToUpperInvariant() is not ("LOCAL" or "CASCADED" or ""))) { return _Error("checkoption", "The check option is LOCAL or CASCADED."); }
		if((!string.IsNullOrWhiteSpace(CheckOption)) && ((Algorithm ?? UNDEFINED).Trim().ToUpperInvariant() == TEMPTABLE))
		{
			return _Error("temptable", "A view with the algorithm TEMPTABLE cannot be changed, so it has no check option.");
		}
		return _MySqlBaseDefinitions._GetDefinerError(Definer);
	}


	/// <summary>Gets the statements that create the view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>A renamed view is renamed with <c>RENAME TABLE</c> first; any other change is made with
	///          <c>CREATE OR REPLACE VIEW</c>.</remarks>
	public IReadOnlyList<string> GetStatements(MySqlBaseViewDefinition? original)
	{
		if(original is null) { return [_GetCreate(false)]; }

		List<string> rval = [];
		if(Name.Trim() != original.Name) { rval.Add("RENAME TABLE " + original.QualifiedName + " TO " + QualifiedName); }

		MySqlBaseViewDefinition renamed = original.Clone();
		renamed.Name = Name;
		if(_GetCreate(true) != renamed._GetCreate(true)) { rval.Add(_GetCreate(true)); }
		return rval;
	}
}
