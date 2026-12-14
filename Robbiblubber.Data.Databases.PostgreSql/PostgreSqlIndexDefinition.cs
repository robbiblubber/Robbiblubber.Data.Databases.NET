namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class describes a PostgreSQL index, for the index editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new index.
///          <see cref="GetStatements"/> renames the index and changes its comment with ALTER INDEX and COMMENT; any other change
///          drops the index and creates it again.</para>
///          <para>Indexes of constraints (primary key, UNIQUE, exclusion) and indexes of partitions that belong to an index of the
///          partitioned table are read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed partial class PostgreSqlIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default access method.</summary>
	public const string BTREE = "btree";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema of the table, unquoted; the index is created in the same schema.</param>
	/// <param name="table">Table or materialized view, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public PostgreSqlIndexDefinition(string schema, string table, string name)
	{
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the table and the index, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the table or materialized view, unquoted.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is unique.</summary>
	public bool IsUnique
	{
		get; set;
	}


	/// <summary>Gets or sets the access method, for example <c>btree</c>, <c>hash</c>, <c>gist</c> or <c>gin</c>.</summary>
	public string Method
	{
		get; set;
	} = BTREE;


	/// <summary>Gets the key columns.</summary>
	public List<PostgreSqlIndexColumn> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets the columns that are stored in the index without being part of the key (INCLUDE), unquoted.</summary>
	public List<string> Include
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the condition of a partial index, NULL for none.</summary>
	public string? Where
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the index cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name of the index as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index from the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such index.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<PostgreSqlIndexDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? head = (await PostgreSqlCatalog._ReadAsync(m, "SELECT x.indexrelid::bigint, t.relname::text, x.indisunique, am.amname::text, pg_get_expr(x.indpred, x.indrelid, true), " +
																	  "obj_description(x.indexrelid, 'pg_class'), x.indnkeyatts::int, pg_get_indexdef(x.indexrelid), " +
																	  "(SELECT k.conname::text FROM pg_constraint k WHERE k.conindid = x.indexrelid AND k.conrelid = x.indrelid " +
																	  "AND k.contype IN ('p', 'u', 'x') LIMIT 1), " +
																	  "(SELECT quote_ident(pn.nspname) || '.' || quote_ident(p.relname) FROM pg_inherits h JOIN pg_class p ON p.oid = h.inhparent " +
																	  "JOIN pg_namespace pn ON pn.oid = p.relnamespace WHERE h.inhrelid = x.indexrelid LIMIT 1) " +
																	  "FROM pg_class i JOIN pg_namespace s ON s.oid = i.relnamespace JOIN pg_index x ON x.indexrelid = i.oid " +
																	  "JOIN pg_class t ON t.oid = x.indrelid JOIN pg_am am ON am.oid = i.relam " +
																	  "WHERE s.nspname = @s AND i.relname = @n", n, ("s", schema), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
			if(head is null) { return null; }

			long oid = PostgreSqlCatalog._Long(head[0]);
			PostgreSqlIndexDefinition rval = new(schema, PostgreSqlCatalog._String(head[1])!, name)
			{
				IsUnique = PostgreSqlCatalog._Bool(head[2]),
				Method = (PostgreSqlCatalog._String(head[3]) ?? BTREE),
				Where = PostgreSqlCatalog._String(head[4]),
				Comment = PostgreSqlCatalog._String(head[5])
			};
			if(PostgreSqlCatalog._String(head[8]) is string constraint)
			{
				rval.ReadOnlyReason = "postgresql:index.readonly.constraint".LookUp("The index belongs to the constraint $name; change it in the table properties.", ("name", constraint));
			}
			else if(PostgreSqlCatalog._String(head[9]) is string parent)
			{
				rval.ReadOnlyReason = "postgresql:index.readonly.partition".LookUp("The index belongs to the index $name of the partitioned table; change that one.", ("name", parent));
			}

			int keys = (int) PostgreSqlCatalog._Long(head[6]);
			string definition = (PostgreSqlCatalog._String(head[7]) ?? string.Empty);
			List<string> elements = _GetElements(definition, rval.Method);

			foreach(object?[] i in await PostgreSqlCatalog._ReadAsync(m, "SELECT k.n, pg_get_indexdef(x.indexrelid, k.n, true), pg_get_indexdef(x.indexrelid, k.n, false), " +
																		 "COALESCE(x.indoption[k.n - 1], 0)::int " +
																		 "FROM pg_index x CROSS JOIN generate_series(1, x.indnatts) k(n) WHERE x.indexrelid = @o::oid ORDER BY k.n",
																		 n, ("o", oid)).ConfigureAwait(false))
			{
				int k = (int) PostgreSqlCatalog._Long(i[0]);
				string expression = (PostgreSqlCatalog._String(i[1]) ?? string.Empty);
				if(k > keys)
				{
					rval.Include.Add(_Unquote(expression));
					continue;
				}

				int option = (int) PostgreSqlCatalog._Long(i[3]);
				PostgreSqlIndexColumn column = new(expression) { IsDescending = ((option & 1) != 0) };
				bool first = ((option & 2) != 0);
				column.NullsFirst = ((first == column.IsDescending) ? null : first);
				if(k <= elements.Count) { _ReadOptions(column, elements[k - 1], (PostgreSqlCatalog._String(i[2]) ?? string.Empty)); }
				rval.Columns.Add(column);
			}

			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key columns of the definition of an index as PostgreSQL writes it.</summary>
	/// <param name="definition">Result of <c>pg_get_indexdef</c>.</param>
	/// <param name="method">Access method.</param>
	/// <returns>Returns the columns with their options, empty if the definition cannot be read.</returns>
	private static List<string> _GetElements(string definition, string method)
	{
		int start = definition.IndexOf(" USING " + method + " (", StringComparison.Ordinal);
		if(start < 0) { return []; }

		start = definition.IndexOf('(', start);
		int end = _PostgreSqlSql._FindClose(definition, start);
		return ((end < 0) ? [] : _PostgreSqlSql._Split(definition[(start + 1)..end]));
	}


	/// <summary>Reads the collation and the operator class of a column from its part of the definition.</summary>
	/// <param name="column">Column.</param>
	/// <param name="element">Part of the definition, for example <c>name COLLATE "C" text_pattern_ops DESC</c>.</param>
	/// <param name="expression">Column or expression as <c>pg_get_indexdef</c> writes it for the column.</param>
	private static void _ReadOptions(PostgreSqlIndexColumn column, string element, string expression)
	{
		string rest;
		if(element.StartsWith("(" + expression + ")", StringComparison.Ordinal)) { rest = element[(expression.Length + 2)..]; }
		else if(element.StartsWith(expression, StringComparison.Ordinal)) { rest = element[expression.Length..]; }
		else { return; }

		rest = rest.Trim();
		foreach(string i in new[] { "NULLS FIRST", "NULLS LAST", "DESC", "ASC" })
		{
			if(rest.EndsWith(i, StringComparison.Ordinal)) { rest = rest[..^i.Length].TrimEnd(); }
		}

		Match m = _Collate().Match(rest);
		if(m.Success)
		{
			column.Collation = m.Groups[1].Value;
			rest = m.Groups[2].Value.Trim();
		}
		if(rest.Length > 0) { column.OperatorClass = rest; }
	}


	/// <summary>Gets a regular expression that matches a COLLATE clause: group 1 is the collation, group 2 the rest.</summary>
	/// <returns>Returns the regular expression.</returns>
	[GeneratedRegex("^COLLATE\\s+((?:\"(?:[^\"]|\"\")+\"|[A-Za-z_][A-Za-z0-9_$]*)(?:\\.(?:\"(?:[^\"]|\"\")+\"|[A-Za-z_][A-Za-z0-9_$]*))*)(.*)$", RegexOptions.Singleline)]
	private static partial Regex _Collate();


	/// <summary>Removes the quotes of an identifier.</summary>
	/// <param name="name">Name as it is written in SQL.</param>
	/// <returns>Returns the name.</returns>
	private static string _Unquote(string name)
	{
		return (((name.Length >= 2) && name.StartsWith('"') && name.EndsWith('"')) ? name[1..^1].Replace("\"\"", "\"") : name);
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:index.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("postgresql:index.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE INDEX statement.</summary>
	/// <param name="name">Name as it is written in SQL.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name)
	{
		string rval = ("CREATE " + (IsUnique ? "UNIQUE " : string.Empty) + "INDEX " + name + " ON " + QualifiedTable);
		if(!string.Equals(Method.Trim(), BTREE, StringComparison.OrdinalIgnoreCase)) { rval += (" USING " + Method.Trim()); }
		rval += (" (" + string.Join(", ", Columns.Select(m => m.ToSql())) + ")");
		if(Include.Count > 0) { rval += (" INCLUDE (" + string.Join(", ", Include.Select(PostgreSqlCatalog._Quote)) + ")"); }
		if(!string.IsNullOrWhiteSpace(Where)) { rval += (" WHERE " + Where.Trim()); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlIndexDefinition Clone()
	{
		PostgreSqlIndexDefinition rval = (PostgreSqlIndexDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.Include = Include.ToList();
		return rval;
	}


	/// <summary>Gets the CREATE INDEX statement.</summary>
	/// <returns>Returns the statement, without terminating semicolon.</returns>
	public string GetCreateStatement()
	{
		return _GetCreateStatement(PostgreSqlCatalog._Quote(Name));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlIndexDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The index needs a name."); }
		if(string.IsNullOrWhiteSpace(Method)) { return _Error("method", "The index needs a method."); }
		if(Columns.Count == 0) { return _Error("columns", "The index needs at least one column or expression."); }
		if(Columns.Any(m => string.IsNullOrWhiteSpace(m.Expression))) { return _Error("expression", "Every column of the index needs a column or an expression."); }
		if(IsUnique && (!string.Equals(Method.Trim(), BTREE, StringComparison.OrdinalIgnoreCase))) { return _Error("unique", "Only B-tree indexes can be unique."); }
		if(Include.Any(string.IsNullOrWhiteSpace)) { return _Error("include", "An included column has no name."); }

		return null;
	}


	/// <summary>Gets the statements that create the index or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>If anything but the name and the comment changes, the index is dropped and created again.</remarks>
	public IReadOnlyList<string> GetStatements(PostgreSqlIndexDefinition? original)
	{
		List<string> rval = [];
		bool comment = ((original is null) ? (Comment is not null) : (Comment != original.Comment));

		if((original is not null) && (original._GetCreateStatement("x") != _GetCreateStatement("x")))
		{
			rval.Add("DROP INDEX " + original.QualifiedName);
			original = null;
			comment = (Comment is not null);
		}

		if(original is null) { rval.Add(GetCreateStatement()); }
		else if(Name != original.Name) { rval.Add("ALTER INDEX " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name)); }

		if(comment) { rval.Add("COMMENT ON INDEX " + QualifiedName + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}
}
