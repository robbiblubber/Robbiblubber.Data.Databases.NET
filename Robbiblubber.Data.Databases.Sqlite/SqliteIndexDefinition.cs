namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes an SQLite index, so it can be created or changed.</summary>
/// <remarks><para>SQLite cannot change an index; <see cref="GetStatements"/> drops the original index and creates it again.</para>
///          <para>A definition is read from the CREATE INDEX statement of an index with <see cref="Parse"/>.</para></remarks>
public sealed class SqliteIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (database) of the index, NULL or "main" for the main database.</param>
	/// <param name="table">Table, unquoted.</param>
	public SqliteIndexDefinition(string? schema, string table)
	{
		ArgumentNullException.ThrowIfNull(table);

		Schema = schema;
		Table = table;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of qualified names in the schema of the index.</summary>
	private string _Prefix
	{
		get
		{
			if(string.IsNullOrEmpty(Schema) || string.Equals(Schema, "main", StringComparison.OrdinalIgnoreCase)) { return string.Empty; }
			return (SqliteLanguage.Instance.QuoteIdentifier(Schema) + ".");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema (database) of the index, NULL for the main database.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the table, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the index is unique.</summary>
	public bool IsUnique
	{
		get; set;
	}


	/// <summary>Gets the columns.</summary>
	public List<SqliteIndexColumn> Columns
	{
		get;
	} = [];


	/// <summary>Gets or sets the condition of a partial index (without WHERE), NULL or empty for an index of all rows.</summary>
	public string? Where
	{
		get; set;
	}


	/// <summary>Gets the qualified name.</summary>
	public string QualifiedName
	{
		get { return (_Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <summary>Gets the error that keeps the definition from being created, NULL if it is valid.</summary>
	/// <remarks>The texts are localized.</remarks>
	public string? Error
	{
		get
		{
			if(string.IsNullOrWhiteSpace(Name)) { return "sqlite:index.error.name".LookUp("Enter a name."); }
			if(Columns.Count == 0) { return "sqlite:index.error.columns".LookUp("Add at least one column."); }
			if(Columns.Any(m => string.IsNullOrWhiteSpace(m.Expression))) { return "sqlite:index.error.expression".LookUp("A column has no expression."); }

			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a definition from a CREATE INDEX statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="schema">Schema (database) of the index, NULL or "main" for the main database.</param>
	/// <returns>Returns the definition.</returns>
	/// <exception cref="FormatException">Thrown when the statement is no CREATE INDEX statement.</exception>
	public static SqliteIndexDefinition Parse(string sql, string? schema = null)
	{
		ArgumentNullException.ThrowIfNull(sql);

		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		int name = _SqliteDdl._FindName(sql, tokens, "INDEX");
		if((name < 0) || (!_SqliteDdl._Is(sql, tokens[0], "CREATE"))) { throw new FormatException("The statement is no CREATE INDEX statement."); }

		int on = Array.FindIndex(tokens, name + 1, m => _SqliteDdl._Is(sql, m, "ON"));
		if((on < 0) || ((on + 2) >= tokens.Length)) { throw new FormatException("The statement has no table."); }

		int open = (on + 2);
		string table = _SqliteDdl._Unquote(tokens[on + 1].GetText(sql));
		if((tokens[open].GetText(sql) == ".") && ((open + 2) < tokens.Length))
		{
			table = _SqliteDdl._Unquote(tokens[open + 1].GetText(sql));
			open += 2;
		}
		if(tokens[open].GetText(sql) != "(") { throw new FormatException("The statement has no columns."); }

		int close = _SqliteDdl._FindClose(sql, tokens, open);
		if(close < 0) { throw new FormatException("The column list is not closed."); }

		SqliteIndexDefinition rval = new(schema, table)
		{
			Name = _SqliteDdl._Unquote(tokens[name].GetText(sql)),
			IsUnique = tokens.Take(name).Any(m => _SqliteDdl._Is(sql, m, "UNIQUE"))
		};

		foreach((int Start, int End) i in _SqliteDdl._SplitList(sql, tokens, open, close))
		{
			int end = i.End;
			bool desc = false;
			string? collation = null;

			if((end > i.Start) && (_SqliteDdl._Is(sql, tokens[end - 1], "DESC") || _SqliteDdl._Is(sql, tokens[end - 1], "ASC")))
			{
				desc = _SqliteDdl._Is(sql, tokens[end - 1], "DESC");
				end--;
			}
			if(((end - 2) > i.Start) && _SqliteDdl._Is(sql, tokens[end - 2], "COLLATE"))
			{
				collation = tokens[end - 1].GetText(sql);
				end -= 2;
			}
			rval.Columns.Add(new(_SqliteDdl._Text(sql, tokens, i.Start, end), collation, desc));
		}

		if(((close + 1) < tokens.Length) && _SqliteDdl._Is(sql, tokens[close + 1], "WHERE"))
		{
			int last = tokens.Length;
			if(tokens[last - 1].GetText(sql) == ";") { last--; }
			rval.Where = _SqliteDdl._Text(sql, tokens, close + 2, last);
		}

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE INDEX statement.</summary>
	/// <returns>Returns the statement, without terminating semicolon.</returns>
	public string GetCreateStatement()
	{
		SqliteLanguage lang = SqliteLanguage.Instance;
		StringBuilder rval = new("CREATE ");

		if(IsUnique) { rval.Append("UNIQUE "); }
		rval.Append("INDEX ").Append(QualifiedName).Append(" ON ").Append(lang.QuoteIdentifier(Table)).Append(" (");
		rval.Append(string.Join(", ", Columns.Select(m => m.ToSql()))).Append(')');
		if(!string.IsNullOrWhiteSpace(Where)) { rval.Append(" WHERE ").Append(Where.Trim()); }

		return rval.ToString();
	}


	/// <summary>Gets the statements that create the index or change an existing one.</summary>
	/// <param name="original">Definition of the existing index, NULL for a new index.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if the index does not change. An existing index is
	///          dropped and created again.</returns>
	public IReadOnlyList<string> GetStatements(SqliteIndexDefinition? original = null)
	{
		string create = GetCreateStatement();
		if(original is null) { return [create]; }
		if(create == original.GetCreateStatement()) { return []; }

		return ["DROP INDEX " + original.QualifiedName, create];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return GetCreateStatement();
	}
}
