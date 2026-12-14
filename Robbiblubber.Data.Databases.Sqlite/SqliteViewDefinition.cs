namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class describes an SQLite view, so it can be created or changed.</summary>
/// <remarks><para>SQLite cannot change or rename a view; <see cref="GetStatements"/> drops the original view, creates it again
///          and creates the triggers of the view (INSTEAD OF) again, which DROP VIEW drops as well.</para>
///          <para>A definition is read from the CREATE VIEW statement of a view with <see cref="Parse"/>.</para></remarks>
public sealed class SqliteViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (database) of the view, NULL or "main" for the main database.</param>
	/// <param name="name">Name, unquoted.</param>
	public SqliteViewDefinition(string? schema, string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		Schema = (string.Equals(schema, "main", StringComparison.OrdinalIgnoreCase) ? null : schema);
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes the line breaks of a query and removes a trailing semicolon.</summary>
	/// <param name="query">Query.</param>
	/// <returns>Returns the query with LF line breaks, trimmed.</returns>
	private static string _Normalize(string query)
	{
		return query.Replace("\r\n", "\n").Trim().TrimEnd(';').TrimEnd();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of qualified names in the schema of the view.</summary>
	internal string _Prefix
	{
		get { return (string.IsNullOrEmpty(Schema) ? string.Empty : (SqliteLanguage.Instance.QuoteIdentifier(Schema) + ".")); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema (database) of the view, NULL for the main database.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the qualified name.</summary>
	public string QualifiedName
	{
		get { return (_Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <summary>Gets the column names of the view, unquoted; empty if the view takes the names of its query.</summary>
	public List<string> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the query (SELECT statement) of the view.</summary>
	public string Query
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets the error of the definition, NULL if it is valid.</summary>
	public string? Error
	{
		get
		{
			if(string.IsNullOrWhiteSpace(Name)) { return "sqlite:view.error.name".LookUp("Enter a name."); }
			if(string.IsNullOrWhiteSpace(_Normalize(Query))) { return "sqlite:view.error.query".LookUp("Enter the query of the view."); }
			if(Columns.Any(string.IsNullOrWhiteSpace)) { return "sqlite:view.error.column".LookUp("A column name is empty."); }

			string? twice = Columns.GroupBy(m => m.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(m => m.Count() > 1)?.Key;
			if(twice is not null) { return "sqlite:view.error.twice".LookUp("The column $NAME occurs twice.", ("NAME", twice)); }

			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a definition from a CREATE VIEW statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="schema">Schema (database) whose <c>sqlite_master</c> holds the view, NULL or "main" for the main database.</param>
	/// <returns>Returns the definition.</returns>
	/// <exception cref="FormatException">Thrown when the statement is no CREATE VIEW statement.</exception>
	public static SqliteViewDefinition Parse(string sql, string? schema = null)
	{
		ArgumentNullException.ThrowIfNull(sql);

		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		int name = _SqliteDdl._FindName(sql, tokens, "VIEW");
		if((name < 0) || (!_SqliteDdl._Is(sql, tokens[0], "CREATE"))) { throw new FormatException("The statement is no CREATE VIEW statement."); }

		SqliteViewDefinition rval = new(schema, _SqliteDdl._Unquote(tokens[name].GetText(sql)));
		int i = (name + 1);
		if((i < tokens.Length) && (tokens[i].GetText(sql) == "("))
		{
			int close = _SqliteDdl._FindClose(sql, tokens, i);
			if(close < 0) { throw new FormatException("The column list is not closed."); }

			rval.Columns.AddRange(_SqliteDdl._SplitList(sql, tokens, i, close).Select(m => _SqliteDdl._Unquote(_SqliteDdl._Text(sql, tokens, m.Start, m.End))));
			i = (close + 1);
		}
		if(!((i + 1) < tokens.Length) || (!_SqliteDdl._Is(sql, tokens[i], "AS"))) { throw new FormatException("The statement has no query."); }

		rval.Query = _Normalize(sql[tokens[i + 1].Start..]);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE VIEW statement.</summary>
	/// <returns>Returns the statement, with the query in the lines after AS.</returns>
	public string GetCreateStatement()
	{
		string columns = ((Columns.Count == 0) ? string.Empty : (" (" + SqliteTableDefinition._Names(Columns.Select(m => m.Trim())) + ")"));
		return ("CREATE VIEW " + QualifiedName + columns + " AS\n" + _Normalize(Query));
	}


	/// <summary>Gets if the definition differs from another one.</summary>
	/// <param name="other">Other definition.</param>
	/// <returns>Returns TRUE if the name, the columns or the query differ.</returns>
	public bool IsChanged(SqliteViewDefinition other)
	{
		ArgumentNullException.ThrowIfNull(other);

		return ((!string.Equals(Name.Trim(), other.Name, StringComparison.Ordinal)) || (!Columns.Select(m => m.Trim()).SequenceEqual(other.Columns, StringComparer.Ordinal)) ||
				(!string.Equals(_Normalize(Query), _Normalize(other.Query), StringComparison.Ordinal)));
	}


	/// <summary>Gets the CREATE statements of the triggers of the view as they are after the change.</summary>
	/// <param name="original">Definition of the existing view.</param>
	/// <param name="triggers">CREATE TRIGGER statements of the triggers of the existing view.</param>
	/// <returns>Returns the statements with the new name of the view and the schema of the view.</returns>
	public IReadOnlyList<string> RenameTriggers(SqliteViewDefinition original, IEnumerable<string> triggers)
	{
		ArgumentNullException.ThrowIfNull(original);
		ArgumentNullException.ThrowIfNull(triggers);

		string name = Name.Trim();
		bool renamed = (!string.Equals(original.Name, name, StringComparison.Ordinal));

		return triggers.Select(m => _SqliteDdl._QualifyName((renamed ? _SqliteDdl._RenameIdentifiers(m, n => (SqliteTableDefinition._Same(n, original.Name) ? name : null)) : m),
															 "TRIGGER", _Prefix)).ToList();
	}


	/// <summary>Gets the statements that create the view or change the existing view to this definition.</summary>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="triggers">CREATE TRIGGER statements of the triggers of the existing view, which are created again.</param>
	/// <returns>Returns the statements, empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(SqliteViewDefinition? original, IEnumerable<string>? triggers = null)
	{
		if(original is null) { return [GetCreateStatement()]; }
		if(!IsChanged(original)) { return []; }

		return ["DROP VIEW " + original.QualifiedName, GetCreateStatement(), .. RenameTriggers(original, triggers ?? [])];
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteViewDefinition Clone()
	{
		SqliteViewDefinition rval = (SqliteViewDefinition) MemberwiseClone();
		rval.Columns = [.. Columns];

		return rval;
	}
}
