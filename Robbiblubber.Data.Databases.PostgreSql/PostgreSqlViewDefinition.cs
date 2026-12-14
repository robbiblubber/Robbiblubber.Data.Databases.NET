namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes a PostgreSQL view or materialized view, for the view editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new view.
///          <see cref="GetStatements"/> renames a view with ALTER VIEW and changes its query with CREATE OR REPLACE VIEW, which
///          PostgreSQL allows only if the existing columns keep their names and types; new columns can be added at the end.</para>
///          <para>A materialized view whose query changes is dropped and created again, and its indexes are created again.
///          Objects that depend on it prevent that.</para></remarks>
public sealed class PostgreSqlViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="materialized">Determines if the view is a materialized view.</param>
	public PostgreSqlViewDefinition(string schema, string name, bool materialized = false)
	{
		Schema = schema;
		Name = name;
		IsMaterialized = materialized;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets if the view is a materialized view.</summary>
	public bool IsMaterialized
	{
		get;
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


	/// <summary>Gets or sets the check option of a view: <c>LOCAL</c> or <c>CASCADED</c>; NULL for none.</summary>
	public string? CheckOption
	{
		get; set;
	}


	/// <summary>Gets or sets if a materialized view is filled when it is created.</summary>
	public bool WithData
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the indexes of a materialized view, which are created again when the view is created again.</summary>
	internal List<PostgreSqlIndexDefinition> _Indexes
	{
		get; set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a view or materialized view from the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<PostgreSqlViewDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		(PostgreSqlViewDefinition? rval, List<string> indexes) = await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? head = (await PostgreSqlCatalog._ReadAsync(m, "SELECT c.oid::bigint, c.relkind::text, pg_get_viewdef(c.oid, true), obj_description(c.oid, 'pg_class'), " +
																	  "c.relispopulated, (SELECT upper(substr(o, 14)) FROM unnest(c.reloptions) o WHERE o LIKE 'check_option=%') " +
																	  "FROM pg_class c JOIN pg_namespace s ON s.oid = c.relnamespace " +
																	  "WHERE s.nspname = @s AND c.relname = @n AND c.relkind IN ('v', 'm')", n, ("s", schema), ("n", name))
													 .ConfigureAwait(false)).FirstOrDefault();
			if(head is null) { return ((PostgreSqlViewDefinition?) null, new List<string>()); }

			PostgreSqlViewDefinition view = new(schema, name, (PostgreSqlCatalog._String(head[1]) == "m"))
			{
				Query = (PostgreSqlCatalog._String(head[2]) ?? string.Empty).Trim().TrimEnd(';').TrimEnd(),
				Comment = PostgreSqlCatalog._String(head[3]),
				WithData = PostgreSqlCatalog._Bool(head[4]),
				CheckOption = PostgreSqlCatalog._String(head[5])
			};
			List<string> names = (await PostgreSqlCatalog._ReadAsync(m, "SELECT i.relname::text FROM pg_index x JOIN pg_class i ON i.oid = x.indexrelid WHERE x.indrelid = @o::oid ORDER BY i.relname",
																	  n, ("o", PostgreSqlCatalog._Long(head[0]))).ConfigureAwait(false))
								 .Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
			return (view, names);
		}, cancellationToken).ConfigureAwait(false);

		if(rval is null) { return null; }
		foreach(string i in indexes)
		{
			if(await PostgreSqlIndexDefinition.LoadAsync(catalog, schema, i, cancellationToken).ConfigureAwait(false) is PostgreSqlIndexDefinition index) { rval._Indexes.Add(index); }
		}
		return rval;
	}


	/// <summary>Executes the query of a view and returns its first rows.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="definition">View.</param>
	/// <param name="rows">Maximum number of rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column names and the rows; NULL values are NULL.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the number of column names does not match the query.</exception>
	/// <remarks>The query is executed with the search path of the connection in a read-only transaction that is rolled back.</remarks>
	public static Task<(string[] Columns, List<object?[]> Rows)> PreviewAsync(ICatalog catalog, PostgreSqlViewDefinition definition, int rows, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(definition);

		string sql = ("SELECT * FROM (\n" + definition.Query.Trim().TrimEnd(';') + "\n) AS preview LIMIT " + Math.Max(rows, 0).ToString(CultureInfo.InvariantCulture));
		return c.UseConnectionAsync<(string[] Columns, List<object?[]> Rows)>(async (connection, n) =>
		{
			await using DbTransaction transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);
			_SearchPath path = await PostgreSqlCatalog._GetSearchPathAsync(connection, n).ConfigureAwait(false);
			await using(DbCommand setup = connection.CreateCommand())
			{
				setup.Transaction = transaction;
				setup.CommandText = "SET TRANSACTION READ ONLY";
				await setup.ExecuteNonQueryAsync(n).ConfigureAwait(false);

				setup.CommandText = "SELECT set_config('search_path', @p, true)";
				DbParameter p = setup.CreateParameter();
				p.ParameterName = "p";
				p.Value = path.Text;
				setup.Parameters.Add(p);
				await setup.ExecuteNonQueryAsync(n).ConfigureAwait(false);
			}

			await using DbCommand cmd = connection.CreateCommand();
			cmd.Transaction = transaction;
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
						throw new InvalidOperationException("postgresql:view.error.columncount".LookUp("The view has $count column names, but the query returns $result columns.",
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
			await transaction.RollbackAsync(n).ConfigureAwait(false);

			return (columns, rval);
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keyword of the view: <c>VIEW</c> or <c>MATERIALIZED VIEW</c>.</summary>
	private string _Keyword
	{
		get { return (IsMaterialized ? "MATERIALIZED VIEW" : "VIEW"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


	/// <summary>Gets the part of CREATE VIEW after the name.</summary>
	/// <returns>Returns the columns, the query and the options.</returns>
	private string _GetBody()
	{
		string rval = ((Columns.Count == 0) ? string.Empty : (" (" + string.Join(", ", Columns.Select(m => PostgreSqlCatalog._Quote(m.Trim()))) + ")"));
		rval += (" AS\n" + Query.Trim().TrimEnd(';').TrimEnd());
		if((!IsMaterialized) && (!string.IsNullOrWhiteSpace(CheckOption))) { rval += ("\nWITH " + CheckOption.Trim().ToUpperInvariant() + " CHECK OPTION"); }

		return rval;
	}


	/// <summary>Gets the statements that create the view.</summary>
	/// <param name="replace">Determines if CREATE OR REPLACE VIEW is used.</param>
	/// <param name="rval">List the statements are added to.</param>
	private void _AddCreate(bool replace, List<string> rval)
	{
		rval.Add("CREATE " + (replace ? "OR REPLACE " : string.Empty) + _Keyword + " " + QualifiedName + _GetBody() + (IsMaterialized ? (WithData ? "\nWITH DATA" : "\nWITH NO DATA") : string.Empty));
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:view.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("postgresql:view.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlViewDefinition Clone()
	{
		PostgreSqlViewDefinition rval = (PostgreSqlViewDefinition) MemberwiseClone();
		rval.Columns = Columns.ToList();
		rval._Indexes = _Indexes.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError()
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The view needs a name."); }
		if(string.IsNullOrWhiteSpace(Query.Trim().TrimEnd(';'))) { return _Error("query", "Enter the query of the view."); }
		if(Columns.Any(string.IsNullOrWhiteSpace)) { return _Error("column", "A column name is empty."); }
		if((CheckOption is not null) && (CheckOption.Trim().ToUpperInvariant() is not ("LOCAL" or "CASCADED" or "")))
		{
			return _Error("checkoption", "The check option is LOCAL or CASCADED.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>A view is renamed with ALTER VIEW and changed with CREATE OR REPLACE VIEW. A materialized view whose query or
	///          columns change is dropped and created again with its indexes and comment; if only <see cref="WithData"/> changes, it
	///          is refreshed WITH DATA or WITH NO DATA.</remarks>
	public IReadOnlyList<string> GetStatements(PostgreSqlViewDefinition? original)
	{
		List<string> rval = [];
		string comment = ("COMMENT ON " + _Keyword + " " + QualifiedName + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment)));

		if(original is null)
		{
			_AddCreate(false, rval);
			if(Comment is not null) { rval.Add(comment); }
			return rval;
		}

		if(Name != original.Name) { rval.Add("ALTER " + _Keyword + " " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name)); }

		bool changed = (_GetBody() != original._GetBody());
		if(changed && IsMaterialized)
		{
			rval.Add("DROP MATERIALIZED VIEW " + QualifiedName);
			_AddCreate(false, rval);
			foreach(PostgreSqlIndexDefinition i in _Indexes)
			{
				PostgreSqlIndexDefinition index = i.Clone();
				index.Table = Name;
				rval.AddRange(index.GetStatements(null));
			}
			if(Comment is not null) { rval.Add(comment); }
			return rval;
		}

		if(changed) { _AddCreate(true, rval); }
		if(IsMaterialized && (WithData != original.WithData)) { rval.Add("REFRESH MATERIALIZED VIEW " + QualifiedName + (WithData ? " WITH DATA" : " WITH NO DATA")); }
		if(Comment != original.Comment) { rval.Add(comment); }
		return rval;
	}
}
