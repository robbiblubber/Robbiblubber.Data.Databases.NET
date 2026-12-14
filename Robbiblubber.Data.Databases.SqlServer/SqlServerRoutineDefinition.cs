namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a SQL Server procedure or function, for the editor of procedures and functions.</summary>
/// <remarks><para>The statement of the routine is read into its parts: the parameters, the result of a function (a scalar
///          type, an inline table or a table variable), the options after <c>WITH</c> and the body after <c>AS</c>. The
///          editor changes the parts, and the statement is written again from them with <c>CREATE OR ALTER</c>, which keeps
///          the permissions. The body is kept as it is.</para>
///          <para>A routine that is renamed is created under the new name, with its permissions, and the old one is dropped. A
///          function that changes between scalar, inline and table function is dropped and created again, because
///          <c>ALTER FUNCTION</c> cannot change that.</para>
///          <para>Encrypted routines, routines in assemblies (CLR), routines of SQL Server and statements that cannot be read
///          into parts are read-only.</para></remarks>
public sealed class SqlServerRoutineDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kind of procedures.</summary>
	public const string PROCEDURE = "PROCEDURE";

	/// <summary>Kind of functions.</summary>
	public const string FUNCTION = "FUNCTION";

	/// <summary>Function type of scalar functions (<c>RETURNS int</c>).</summary>
	public const string SCALAR = "SCALAR";

	/// <summary>Function type of inline table functions (<c>RETURNS TABLE AS RETURN SELECT …</c>).</summary>
	public const string INLINE = "INLINE";

	/// <summary>Function type of table functions with several statements (<c>RETURNS @t TABLE (…)</c>).</summary>
	public const string TABLE = "TABLE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Permissions on procedures and scalar functions.</summary>
	public static readonly IReadOnlyList<string> RoutinePermissions = ["EXECUTE", "VIEW DEFINITION", "ALTER", "CONTROL", "REFERENCES", "TAKE OWNERSHIP"];

	/// <summary>Permissions on table functions.</summary>
	public static readonly IReadOnlyList<string> TablePermissions = ["SELECT", "INSERT", "UPDATE", "DELETE", "VIEW DEFINITION", "ALTER", "CONTROL", "REFERENCES",
																	 "TAKE OWNERSHIP"];

	/// <summary>Values of <c>EXECUTE AS</c> that are no user names.</summary>
	public static readonly IReadOnlyList<string> ExecuteAsValues = ["CALLER", "OWNER", "SELF"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind: <see cref="PROCEDURE"/> or <see cref="FUNCTION"/>.</param>
	public SqlServerRoutineDefinition(string? database, string schema, string name, string kind)
	{
		Database = database;
		Schema = schema;
		Name = name;
		Kind = kind;
		FunctionType = ((kind == FUNCTION) ? SCALAR : null);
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


	/// <summary>Gets the kind: <see cref="PROCEDURE"/> or <see cref="FUNCTION"/>.</summary>
	public string Kind
	{
		get;
	}


	/// <summary>Gets or sets the type of a function: <see cref="SCALAR"/>, <see cref="INLINE"/> or <see cref="TABLE"/>; NULL for
	///          procedures.</summary>
	public string? FunctionType
	{
		get; set;
	}


	/// <summary>Gets or sets the parameters.</summary>
	public List<SqlServerRoutineParameter> Parameters
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the result type of a scalar function, for example <c>int</c>.</summary>
	public string ReturnType
	{
		get; set;
	} = "int";


	/// <summary>Gets or sets the table variable of a table function, for example <c>@result</c>.</summary>
	public string ReturnVariable
	{
		get; set;
	} = "@result";


	/// <summary>Gets or sets the columns of the table of a table function, as they are written in SQL between the
	///          parentheses.</summary>
	public string ReturnTable
	{
		get; set;
	} = "id int";


	/// <summary>Gets or sets the security context (<c>EXECUTE AS</c>): <c>CALLER</c>, <c>OWNER</c>, <c>SELF</c> or a user
	///          name in single quotes; NULL for none (the caller).</summary>
	public string? ExecuteAs
	{
		get; set;
	}


	/// <summary>Gets or sets if a function is bound to the schema of the objects it uses (<c>SCHEMABINDING</c>).</summary>
	public bool SchemaBinding
	{
		get; set;
	}


	/// <summary>Gets or sets if a scalar function returns NULL without running when an argument is NULL
	///          (<c>RETURNS NULL ON NULL INPUT</c>).</summary>
	public bool ReturnsNullOnNullInput
	{
		get; set;
	}


	/// <summary>Gets or sets if a procedure is compiled at each call (<c>RECOMPILE</c>).</summary>
	public bool Recompile
	{
		get; set;
	}


	/// <summary>Gets or sets the other options after <c>WITH</c>, separated by commas, for example <c>INLINE = OFF</c>; NULL
	///          for none.</summary>
	public string? OtherOptions
	{
		get; set;
	}


	/// <summary>Gets or sets if a procedure is created for replication (<c>FOR REPLICATION</c>).</summary>
	public bool ForReplication
	{
		get; set;
	}


	/// <summary>Gets or sets the body: the statements after <c>AS</c>.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the permissions on the routine.</summary>
	public List<SqlServerPermission> Permissions
	{
		get; set;
	} = [];


	/// <summary>Gets the users and roles that permissions can be granted to.</summary>
	public IReadOnlyList<string> Principals
	{
		get; private set;
	} = [];


	/// <summary>Gets why the routine cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the statement as SQL Server stores it, NULL for a new routine or if it cannot be read.</summary>
	public string? StoredSource
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}


	/// <summary>Gets the permissions that can be granted on the routine, depending on its kind and function type.</summary>
	public IReadOnlyList<string> AvailablePermissions
	{
		get { return ((FunctionType is INLINE or TABLE) ? TablePermissions : RoutinePermissions); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new routine with a template body.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind: <see cref="PROCEDURE"/> or <see cref="FUNCTION"/>.</param>
	/// <param name="principals">Users and roles that permissions can be granted to, NULL for none.</param>
	/// <returns>Returns the definition.</returns>
	public static SqlServerRoutineDefinition CreateNew(string? database, string schema, string name, string kind, IReadOnlyList<string>? principals = null)
	{
		SqlServerRoutineDefinition rval = new(database, schema, name, kind) { Principals = (principals ?? []) };
		if(kind == FUNCTION)
		{
			rval.Parameters.Add(new SqlServerRoutineParameter("@value", "int"));
			rval.Body = GetTemplateBody(SCALAR);
		}
		else { rval.Body = GetTemplateBody(null); }

		return rval;
	}


	/// <summary>Gets the body that a new routine starts with.</summary>
	/// <param name="functionType">Function type, NULL for a procedure.</param>
	/// <returns>Returns the body.</returns>
	public static string GetTemplateBody(string? functionType)
	{
		return functionType switch
		{
			SCALAR => "BEGIN\n    RETURN @value;\nEND",
			INLINE => "RETURN\n(\n    SELECT 1 AS id\n)",
			TABLE => "BEGIN\n    INSERT INTO @result (id) VALUES (1);\n    RETURN;\nEND",
			_ => "BEGIN\n    SET NOCOUNT ON;\nEND"
		};
	}


	/// <summary>Reads the users and roles of a database that permissions can be granted to.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<IReadOnlyList<string>> LoadPrincipalsAsync(ICatalog catalog, string? database, CancellationToken cancellationToken = default)
	{
		return await SqlServerPermission._LoadPrincipalsAsync(SqlServerDefinitions._Catalog(catalog), database, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the definition of a routine from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such procedure or function.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerRoutineDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync(database, "SELECT o.type, m.definition, o.is_ms_shipped FROM sys.all_objects o LEFT JOIN sys.all_sql_modules m ON m.object_id = o.object_id " +
														"WHERE o.type IN ('P', 'PC', 'X', 'RF', 'FN', 'IF', 'TF', 'FS', 'FT', 'AF') AND o.schema_id = SCHEMA_ID(" +
														SqlServerCatalog._Literal(schema) + ") AND o.name = " + SqlServerCatalog._Literal(name), cancellationToken).ConfigureAwait(false))
						  .FirstOrDefault();
		if(row is null) { return null; }

		string type = (SqlServerCatalog._String(row[0])?.Trim() ?? "P");
		SqlServerRoutineDefinition rval = new(database, schema, name, (type is "P" or "PC" or "X" or "RF") ? PROCEDURE : FUNCTION)
		{
			FunctionType = type switch { "FN" or "FS" => SCALAR, "IF" => INLINE, "TF" or "FT" => TABLE, _ => null },
			Principals = await SqlServerPermission._LoadPrincipalsAsync(c, database, cancellationToken).ConfigureAwait(false),
			Permissions = await SqlServerPermission._LoadAsync(c, database, SqlServerCatalog._Qualify(schema, name), cancellationToken).ConfigureAwait(false)
		};
		if(type is "PC" or "FS" or "FT" or "AF" or "X")
		{
			rval.ReadOnlyReason = "sqlserver:routine.readonly.clr".LookUp("The routine is implemented in an assembly (CLR) or as extended procedure.");
		}
		else if(SqlServerCatalog._String(row[1]) is not string text)
		{
			rval.ReadOnlyReason = "sqlserver:routine.readonly.encrypted".LookUp("The routine is encrypted; its definition cannot be read.");
		}
		else
		{
			rval.StoredSource = text.Trim();
			if(!rval._Parse(text)) { rval.ReadOnlyReason = "sqlserver:routine.readonly.parse".LookUp("The definition of the routine cannot be read; change it with a script."); }
			else if(SqlServerCatalog._Bool(row[2])) { rval.ReadOnlyReason = "sqlserver:routine.readonly.system".LookUp("The routine belongs to SQL Server."); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a text at the commas outside of parentheses.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the parts, trimmed, without empty parts.</returns>
	private static List<string> _SplitTopLevel(string text)
	{
		List<SqlToken> tokens = SqlServerDefinitions._Tokens(text);
		List<string> rval = [];
		int start = 0, depth = 0;
		foreach(SqlToken i in tokens)
		{
			string t = i.GetText(text);
			if(t == "(") { depth++; }
			else if(t == ")") { depth--; }
			else if((t == ",") && (depth == 0))
			{
				rval.Add(text[start..i.Start].Trim());
				start = (i.Start + 1);
			}
		}
		rval.Add(text[start..].Trim());
		return rval.Where(m => m.Length > 0).ToList();
	}


	/// <summary>Reads a parameter.</summary>
	/// <param name="text">Text of the parameter, for example <c>@a int = 1 OUTPUT</c>.</param>
	/// <returns>Returns the parameter, NULL if the text cannot be read.</returns>
	private static SqlServerRoutineParameter? _ReadParameter(string text)
	{
		List<SqlToken> tokens = SqlServerDefinitions._Tokens(text);
		if((tokens.Count < 2) || (!tokens[0].GetText(text).StartsWith('@'))) { return null; }

		int i = 1;
		if(SqlServerDefinitions._Word(tokens, text, i) == "AS") { i++; }
		if(i >= tokens.Count) { return null; }

		int typeStart = tokens[i].Start, typeEnd = typeStart, depth = 0, defaultStart = -1, defaultEnd = -1;
		bool output = false, readOnly = false;
		for(; i < tokens.Count; i++)
		{
			string t = tokens[i].GetText(text), w = t.ToUpperInvariant();
			if(t == "(") { depth++; }
			else if(t == ")") { depth--; }

			if((depth == 0) && (w is "OUT" or "OUTPUT")) { output = true; continue; }
			if((depth == 0) && (w == "READONLY")) { readOnly = true; continue; }
			if((depth == 0) && (t == "=") && (defaultStart < 0)) { defaultStart = ((i + 1 < tokens.Count) ? tokens[i + 1].Start : text.Length); continue; }
			if(output || readOnly) { return null; }

			int end = (tokens[i].Start + tokens[i].Length);
			if(defaultStart >= 0) { defaultEnd = end; }
			else { typeEnd = end; }
		}
		if((typeEnd <= typeStart) || ((defaultStart >= 0) && (defaultEnd < 0))) { return null; }

		return new SqlServerRoutineParameter(tokens[0].GetText(text), text[typeStart..typeEnd].Trim())
		{
			Default = ((defaultStart < 0) ? null : text[defaultStart..defaultEnd].Trim()),
			Output = output,
			ReadOnly = readOnly
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statement of the routine into its parts.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns TRUE if the statement has been read, otherwise returns FALSE.</returns>
	private bool _Parse(string text)
	{
		if((_SqlServerModule._Read(text) is not _SqlServerModule m) || (m.Kind != Kind)) { return false; }

		List<SqlToken> tk = m.Tokens;
		int i = m.Index;
		string word(int n) => m._Word(n);
		string token(int n) => ((n < tk.Count) ? tk[n].GetText(text) : string.Empty);
		int end(int n) => (tk[n].Start + tk[n].Length);

		// parameters
		string parameters = string.Empty;
		if(token(i) == "(")
		{
			m.Index = i;
			if(m._ReadParentheses() is not string inner) { return false; }
			parameters = inner;
			i = m.Index;
		}
		else if(Kind == FUNCTION) { return false; }
		else if(token(i).StartsWith('@'))
		{
			int start = tk[i].Start, stop = start, depth = 0;
			for(; i < tk.Count; i++)
			{
				string t = token(i);
				if(t == "(") { depth++; }
				else if(t == ")") { depth--; }
				else if((depth == 0) && (word(i) is "WITH" or "FOR" or "AS")) { break; }
				stop = end(i);
			}
			parameters = text[start..stop];
		}
		Parameters = [];
		foreach(string p in _SplitTopLevel(parameters))
		{
			if(_ReadParameter(p) is not SqlServerRoutineParameter parameter) { return false; }
			Parameters.Add(parameter);
		}

		// result of a function
		if(Kind == FUNCTION)
		{
			if(word(i++) != "RETURNS") { return false; }
			if(word(i) == "TABLE")
			{
				FunctionType = INLINE;
				i++;
			}
			else if(token(i).StartsWith('@') && (word(i + 1) == "TABLE"))
			{
				FunctionType = TABLE;
				ReturnVariable = token(i);
				m.Index = (i + 2);
				if(m._ReadParentheses() is not string columns) { return false; }
				ReturnTable = columns;
				i = m.Index;
			}
			else
			{
				FunctionType = SCALAR;
				if(i >= tk.Count) { return false; }
				int start = tk[i].Start, stop = start, depth = 0;
				for(; i < tk.Count; i++)
				{
					string t = token(i);
					if(t == "(") { depth++; }
					else if(t == ")") { depth--; }
					else if((depth == 0) && (word(i) is "WITH" or "AS" or "BEGIN")) { break; }
					stop = end(i);
				}
				if(stop <= start) { return false; }
				ReturnType = text[start..stop].Trim();
			}
		}

		// options
		ExecuteAs = null;
		SchemaBinding = ReturnsNullOnNullInput = Recompile = ForReplication = false;
		List<string> other = [];
		if(word(i) == "WITH")
		{
			i++;
			while(true)
			{
				string w = word(i);
				if((w is "EXECUTE" or "EXEC") && (word(i + 1) == "AS") && (i + 2 < tk.Count))
				{
					ExecuteAs = token(i + 2);
					i += 3;
				}
				else if((w == "RETURNS") && (word(i + 1) == "NULL") && (word(i + 2) == "ON") && (word(i + 3) == "NULL") && (word(i + 4) == "INPUT"))
				{
					ReturnsNullOnNullInput = true;
					i += 5;
				}
				else if((w == "CALLED") && (word(i + 1) == "ON") && (word(i + 2) == "NULL") && (word(i + 3) == "INPUT")) { i += 4; }
				else if(w == "SCHEMABINDING") { SchemaBinding = true; i++; }
				else if(w == "RECOMPILE") { Recompile = true; i++; }
				else if((w.Length > 0) && (token(i + 1) == "=") && (i + 2 < tk.Count))
				{
					other.Add(token(i) + " = " + token(i + 2));
					i += 3;
				}
				else if((w.Length > 0) && char.IsLetter(w[0]) && (w is not ("AS" or "BEGIN" or "RETURN" or "FOR")))
				{
					other.Add(token(i));
					i++;
				}
				else { return false; }

				if(token(i) != ",") { break; }
				i++;
			}
		}
		OtherOptions = ((other.Count == 0) ? null : string.Join(", ", other));

		if((Kind == PROCEDURE) && (word(i) == "FOR") && (word(i + 1) == "REPLICATION"))
		{
			ForReplication = true;
			i += 2;
		}

		// body
		if(word(i) == "AS") { i++; }
		else if(Kind == PROCEDURE) { return false; }
		if(i >= tk.Count) { return false; }

		Body = text[tk[i].Start..].Trim();
		return true;
	}


	/// <summary>Gets the options after <c>WITH</c>.</summary>
	/// <returns>Returns the options.</returns>
	private List<string> _GetOptions()
	{
		List<string> rval = [];
		if(Kind == FUNCTION)
		{
			if(SchemaBinding) { rval.Add("SCHEMABINDING"); }
			if(ReturnsNullOnNullInput && (FunctionType == SCALAR)) { rval.Add("RETURNS NULL ON NULL INPUT"); }
		}
		else if(Recompile) { rval.Add("RECOMPILE"); }
		if(!string.IsNullOrWhiteSpace(ExecuteAs)) { rval.Add("EXECUTE AS " + ExecuteAs.Trim()); }
		if(!string.IsNullOrWhiteSpace(OtherOptions)) { rval.Add(OtherOptions.Trim()); }

		return rval;
	}


	/// <summary>Gets the statement that creates the routine.</summary>
	/// <param name="createOrAlter">Determines if the statement starts with <c>CREATE OR ALTER</c>, otherwise with
	///                             <c>CREATE</c>.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(bool createOrAlter)
	{
		System.Text.StringBuilder rval = new((createOrAlter ? "CREATE OR ALTER " : "CREATE ") + Kind + " " + QualifiedName);
		List<string> parameters = Parameters.Select(m => m.GetText()).ToList();
		if(Kind == FUNCTION)
		{
			rval.Append((parameters.Count == 0) ? " ()" : ("\n(\n" + string.Concat(parameters.Select((m, n) => "    " + m + ((n < (parameters.Count - 1)) ? ",\n" : "\n"))) + ")"));
			rval.Append(FunctionType switch
			{
				INLINE => "\nRETURNS TABLE",
				TABLE => ("\nRETURNS " + ReturnVariable.Trim() + " TABLE\n(\n    " + ReturnTable.Trim().ReplaceLineEndings("\n") + "\n)"),
				_ => ("\nRETURNS " + ReturnType.Trim())
			});
		}
		else if(parameters.Count > 0) { rval.Append("\n" + string.Join(",\n", parameters.Select(m => "    " + m))); }

		List<string> options = _GetOptions();
		if(options.Count > 0) { rval.Append("\nWITH " + string.Join(", ", options)); }
		if((Kind == PROCEDURE) && ForReplication) { rval.Append("\nFOR REPLICATION"); }

		rval.Append("\nAS\n" + Body.Trim());
		return rval.ToString();
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables of the text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, params (string Name, object? Value)[] variables)
	{
		return SqlServerDefinitions._Error("routine", key, text, variables);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition, with copies of the parameters and permissions.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerRoutineDefinition Clone()
	{
		SqlServerRoutineDefinition rval = (SqlServerRoutineDefinition) MemberwiseClone();
		rval.Parameters = Parameters.Select(m => m.Clone()).ToList();
		rval.Permissions = [.. Permissions];
		return rval;
	}


	/// <summary>Gets the statement that creates the routine as the definition describes it, as it is shown in the
	///          editor.</summary>
	/// <returns>Returns the statement with <c>CREATE OR ALTER</c>.</returns>
	public string GetSource()
	{
		return _GetCreateStatement(true);
	}


	/// <summary>Gets if the definition is a change between scalar, inline and table function, which needs the function to
	///          be dropped and created again.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns TRUE if the function is created again, otherwise returns FALSE.</returns>
	public bool IsRecreated(SqlServerRoutineDefinition? original)
	{
		return ((original is not null) && (Kind == FUNCTION) && (FunctionType != original.FunctionType));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerRoutineDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The routine needs a name of at most 128 characters."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		foreach(SqlServerRoutineParameter i in Parameters)
		{
			if((i.Name.Length < 2) || (i.Name[0] != '@') || (i.Name.Trim() != i.Name) || i.Name.Contains(' ')) { return _Error("parametername", "The name of a parameter starts with @, for example @id."); }
			if(!names.Add(i.Name)) { return _Error("parametertwice", "The parameter $name is there twice.", ("name", i.Name)); }
			if(string.IsNullOrWhiteSpace(i.DataType)) { return _Error("parametertype", "The parameter $name needs a data type.", ("name", i.Name)); }
			if(i.Output && (Kind == FUNCTION)) { return _Error("output", "Parameters of functions cannot be OUTPUT."); }
		}
		if(Kind == FUNCTION)
		{
			if((FunctionType == SCALAR) && string.IsNullOrWhiteSpace(ReturnType)) { return _Error("returntype", "The function needs a result type."); }
			if(FunctionType == TABLE)
			{
				if((ReturnVariable.Trim().Length < 2) || (ReturnVariable.Trim()[0] != '@')) { return _Error("returnvariable", "The table variable starts with @, for example @result."); }
				if(string.IsNullOrWhiteSpace(ReturnTable)) { return _Error("returntable", "The table of the function needs its columns."); }
			}
		}
		if(string.IsNullOrWhiteSpace(Body)) { return _Error("body", "The routine needs a body."); }
		if(SqlServerLanguage.Instance.Split("SELECT 1\n" + Body).Count(m => m.Text.Trim().Length > 0) > 1)
		{
			return _Error("batch", "The body must be one batch, without GO.");
		}
		foreach(SqlServerPermission i in Permissions)
		{
			if(string.IsNullOrWhiteSpace(i.Principal) || string.IsNullOrWhiteSpace(i.Permission)) { return _Error("permission", "A permission needs a user or role and a permission."); }
		}
		if(Permissions.GroupBy(m => (m.Principal.ToUpperInvariant(), m.Permission.Trim().ToUpperInvariant())).FirstOrDefault(m => m.Count() > 1) is { } twice)
		{
			return _Error("permissiontwice", "The permission $permission of $principal is there twice.", ("permission", twice.Key.Item2), ("principal", twice.First().Principal));
		}
		return null;
	}


	/// <summary>Gets the statements that create the routine or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	/// <remarks>An existing routine is changed with <c>CREATE OR ALTER</c>; a renamed one is created under the new name with
	///          its permissions before the old one is dropped (a change of the case only is made with <c>sp_rename</c>). A
	///          function that changes its type is dropped and created again, with its permissions.</remarks>
	public IReadOnlyList<string> GetStatements(SqlServerRoutineDefinition? original)
	{
		List<string> rval = [];
		string drop = ("DROP " + Kind + " ");
		if(original is null)
		{
			rval.Add(_GetCreateStatement(false));
			rval.AddRange(SqlServerPermission._GetStatements(QualifiedName, [], Permissions));
		}
		else if(string.Equals(Name, original.Name, StringComparison.OrdinalIgnoreCase) && (Name != original.Name))
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(original.QualifiedName) + ", " + SqlServerCatalog._Literal(Name) + ", N'OBJECT'");
			rval.Add(_GetCreateStatement(true));
			rval.AddRange(SqlServerPermission._GetStatements(QualifiedName, original.Permissions, Permissions));
		}
		else if(Name != original.Name)
		{
			rval.Add(_GetCreateStatement(false));
			rval.AddRange(SqlServerPermission._GetStatements(QualifiedName, [], Permissions));
			rval.Add(drop + original.QualifiedName);
		}
		else if(IsRecreated(original))
		{
			rval.Add(drop + original.QualifiedName);
			rval.Add(_GetCreateStatement(false));
			rval.AddRange(SqlServerPermission._GetStatements(QualifiedName, [], Permissions));
		}
		else
		{
			if(_GetCreateStatement(true) != original._GetCreateStatement(true)) { rval.Add(_GetCreateStatement(true)); }
			rval.AddRange(SqlServerPermission._GetStatements(QualifiedName, original.Permissions, Permissions));
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
