namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a SQL Server view, for the view editor.</summary>
/// <remarks><para>The parts are read from the statement that SQL Server stores: the column names, the options
///          <c>SCHEMABINDING</c> and <c>VIEW_METADATA</c>, the query and <c>WITH CHECK OPTION</c>. Comments in front of the query
///          are lost.</para>
///          <para><see cref="GetStatements"/> writes <c>CREATE OR ALTER VIEW</c>, which keeps the permissions of the view. A
///          renamed view is created under the new name and the old one is dropped afterwards; its permissions are lost then.
///          Encrypted views are read-only.</para></remarks>
public sealed class SqlServerViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	public SqlServerViewDefinition(string? database, string schema, string name)
	{
		Database = database;
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the names of the columns as they are written in SQL, separated by commas; NULL for the names of the
	///          query.</summary>
	public string? Columns
	{
		get; set;
	}


	/// <summary>Gets or sets the query.</summary>
	public string Query
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the view is bound to the schema of its tables (<c>SCHEMABINDING</c>): they cannot be changed in a
	///          way that affects the view.</summary>
	public bool SchemaBinding
	{
		get; set;
	}


	/// <summary>Gets or sets if clients get the metadata of the view instead of its tables (<c>VIEW_METADATA</c>).</summary>
	public bool ViewMetadata
	{
		get; set;
	}


	/// <summary>Gets or sets if inserted and updated rows must meet the condition of the query (<c>WITH CHECK OPTION</c>).</summary>
	public bool CheckOption
	{
		get; set;
	}


	/// <summary>Gets why the view cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a view from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerViewDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync(database, "SELECT m.definition, v.with_check_option, v.is_ms_shipped FROM sys.views v LEFT JOIN sys.sql_modules m ON m.object_id = v.object_id " +
														"WHERE v.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(schema) + ") AND v.name = " + SqlServerCatalog._Literal(name),
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		SqlServerViewDefinition rval = new(database, schema, name) { CheckOption = SqlServerCatalog._Bool(row[1]) };
		if(SqlServerCatalog._String(row[0]) is not string text)
		{
			rval.ReadOnlyReason = "sqlserver:view.readonly.encrypted".LookUp("The view is encrypted; its definition cannot be read.");
			return rval;
		}
		if(SqlServerCatalog._Bool(row[2])) { rval.ReadOnlyReason = "sqlserver:view.readonly.system".LookUp("The view belongs to SQL Server."); }
		if(!rval._Parse(text)) { rval.ReadOnlyReason ??= "sqlserver:view.readonly.parse".LookUp("The definition of the view cannot be read; change it with a script."); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return SqlServerDefinitions._Error("view", key, text);
	}


	/// <summary>Removes a <c>WITH CHECK OPTION</c> and semicolons at the end of a query.</summary>
	/// <param name="query">Query.</param>
	/// <param name="checkOption">Returns if the query ended with <c>WITH CHECK OPTION</c>.</param>
	/// <returns>Returns the query.</returns>
	internal static string _StripCheckOption(string query, out bool checkOption)
	{
		checkOption = false;
		string rval = query.Trim().TrimEnd(';').TrimEnd();
		List<SqlToken> tokens = SqlServerDefinitions._Tokens(rval);
		int n = tokens.Count;
		if((n >= 3) && (SqlServerDefinitions._Word(tokens, rval, n - 3) == "WITH") && (SqlServerDefinitions._Word(tokens, rval, n - 2) == "CHECK") &&
		   (SqlServerDefinitions._Word(tokens, rval, n - 1) == "OPTION"))
		{
			checkOption = true;
			rval = rval[..tokens[n - 3].Start].TrimEnd().TrimEnd(';').TrimEnd();
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the parts of the view from its statement.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns TRUE if the statement could be read, otherwise returns FALSE.</returns>
	private bool _Parse(string text)
	{
		if((_SqlServerModule._Read(text) is not _SqlServerModule m) || (m.Kind != "VIEW")) { return false; }

		Columns = m._ReadParentheses();
		if(m._ReadWith("AS") is string options)
		{
			foreach(string i in options.Split(',').Select(n => n.Trim().ToUpperInvariant()))
			{
				switch(i)
				{
					case "SCHEMABINDING": SchemaBinding = true; break;
					case "VIEW_METADATA": ViewMetadata = true; break;
					case "ENCRYPTION": break;
					default: return false;
				}
			}
		}
		if(m._ReadBody() is not string body) { return false; }

		Query = _StripCheckOption(body, out bool check);
		CheckOption |= check;
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerViewDefinition Clone()
	{
		return (SqlServerViewDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerViewDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The view needs a name of at most 128 characters."); }
		if(string.IsNullOrWhiteSpace(Query)) { return _Error("query", "The view needs a query."); }
		if(Columns?.Trim().Length == 0) { return _Error("columns", "Leave the columns empty to use the names of the query."); }
		return null;
	}


	/// <summary>Gets the statement that creates the view or changes it.</summary>
	/// <param name="name">Name of the view.</param>
	/// <param name="createOrAlter">Determines if the statement is <c>CREATE OR ALTER</c>, otherwise <c>CREATE</c>.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name, bool createOrAlter)
	{
		List<string> options = [];
		if(SchemaBinding) { options.Add("SCHEMABINDING"); }
		if(ViewMetadata) { options.Add("VIEW_METADATA"); }

		return ((createOrAlter ? "CREATE OR ALTER VIEW " : "CREATE VIEW ") + SqlServerCatalog._Qualify(Schema, name) +
				(string.IsNullOrWhiteSpace(Columns) ? string.Empty : (" (" + Columns.Trim() + ")")) +
				((options.Count > 0) ? (" WITH " + string.Join(", ", options)) : string.Empty) + "\nAS\n" +
				_StripCheckOption(Query, out bool check) + ((CheckOption || check) ? "\nWITH CHECK OPTION" : string.Empty));
	}


	/// <summary>Gets the statements that create the view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerViewDefinition? original)
	{
		List<string> rval = [];
		if(original is null) { rval.Add(_GetCreateStatement(Name, false)); }
		else if(Name != original.Name)
		{
			rval.Add(_GetCreateStatement(Name, false));
			rval.Add("DROP VIEW " + original.QualifiedName);
		}
		else if(_GetCreateStatement(Name, true) != original._GetCreateStatement(Name, true)) { rval.Add(_GetCreateStatement(Name, true)); }
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
