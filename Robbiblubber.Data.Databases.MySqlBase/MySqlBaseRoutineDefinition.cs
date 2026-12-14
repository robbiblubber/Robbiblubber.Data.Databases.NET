namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class describes a stored function or procedure of a server of the MySQL family, for the routine editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new routine. The parameters and
///          the result type are read from <c>SHOW CREATE</c>, so they keep character sets and collations.</para>
///          <para><see cref="GetStatements"/> changes the comment, the data access and the security with <c>ALTER FUNCTION</c> or
///          <c>ALTER PROCEDURE</c>. Other changes create the routine again: MariaDB replaces it with <c>CREATE OR REPLACE</c>,
///          MySQL drops it and creates it again. Routines that are created again lose the privileges that were granted on
///          them.</para>
///          <para>Routines whose definition the user may not see are read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class MySqlBaseRoutineDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The routine contains SQL, but neither reads nor writes data.</summary>
	public const string CONTAINS_SQL = "CONTAINS SQL";

	/// <summary>The routine contains no SQL.</summary>
	public const string NO_SQL = "NO SQL";

	/// <summary>The routine reads data.</summary>
	public const string READS_SQL_DATA = "READS SQL DATA";

	/// <summary>The routine changes data.</summary>
	public const string MODIFIES_SQL_DATA = "MODIFIES SQL DATA";

	/// <summary>The routine runs with the privileges of its definer.</summary>
	public const string DEFINER = "DEFINER";

	/// <summary>The routine runs with the privileges of the user who calls it.</summary>
	public const string INVOKER = "INVOKER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kinds of data access.</summary>
	public static readonly IReadOnlyList<string> DATA_ACCESS = [CONTAINS_SQL, NO_SQL, READS_SQL_DATA, MODIFIES_SQL_DATA];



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
	/// <param name="function">Determines if the routine is a function; otherwise it is a procedure.</param>
	public MySqlBaseRoutineDefinition(MySqlBaseCatalog catalog, string database, string name, bool function)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Name = name;
		IsFunction = function;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a function or procedure from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="function">Determines if a function is read; otherwise a procedure is read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such routine.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseRoutineDefinition?> LoadAsync(ICatalog catalog, string database, string name, bool function, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		string type = (function ? "FUNCTION" : "PROCEDURE");
		object?[]? row = (await c._QueryAsync("SELECT DTD_IDENTIFIER, ROUTINE_DEFINITION, IS_DETERMINISTIC, SQL_DATA_ACCESS, SECURITY_TYPE, ROUTINE_COMMENT, DEFINER " +
											  "FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @d AND ROUTINE_NAME = @n AND ROUTINE_TYPE = @t",
											  cancellationToken, ("d", database), ("n", name), ("t", type)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		MySqlBaseRoutineDefinition rval = new(c, database, name, function)
		{
			Returns = (function ? (MySqlBaseCatalog._String(row[0]) ?? string.Empty) : string.Empty),
			Body = (MySqlBaseCatalog._String(row[1]) ?? string.Empty),
			IsDeterministic = MySqlBaseCatalog._Bool(row[2]),
			DataAccess = (MySqlBaseCatalog._String(row[3]) ?? CONTAINS_SQL).ToUpperInvariant(),
			Security = (MySqlBaseCatalog._String(row[4]) ?? DEFINER).ToUpperInvariant(),
			Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[5])),
			Definer = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[6]))
		};

		string? create = null;
		try { create = await c._ShowCreateAsync(type, c._Qualify(database, name), 2, cancellationToken).ConfigureAwait(false); }
		catch(System.Data.Common.DbException) {}

		if((create is null) || (row[1] is null) || (!rval._Parse(create)))
		{
			rval.Parameters.Clear();
			List<object?[]> parameters = await c._QueryAsync("SELECT PARAMETER_MODE, PARAMETER_NAME, DTD_IDENTIFIER FROM information_schema.PARAMETERS " +
															 "WHERE SPECIFIC_SCHEMA = @d AND SPECIFIC_NAME = @n AND ROUTINE_TYPE = @t AND ORDINAL_POSITION > 0 ORDER BY ORDINAL_POSITION",
															 cancellationToken, ("d", database), ("n", name), ("t", type)).ConfigureAwait(false);
			foreach(object?[] i in parameters)
			{
				rval.Parameters.Add(new MySqlBaseRoutineParameter((MySqlBaseCatalog._String(i[1]) ?? string.Empty), (MySqlBaseCatalog._String(i[2]) ?? string.Empty),
																  (function ? null : MySqlBaseCatalog._String(i[0])?.ToUpperInvariant())));
			}
			if((create is null) || (row[1] is null))
			{
				rval.ReadOnlyReason = "mysqlbase:routine.readonly.privilege".LookUp("You may not see the definition of the routine; only its definer and users with the privilege SHOW_ROUTINE or SELECT on mysql.proc may.");
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:routine.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null)
	{
		return ("mysqlbase:routine.error." + key).LookUp(text, ("name", name ?? string.Empty));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the parameters and the result type from the result of <c>SHOW CREATE</c>.</summary>
	/// <param name="create">Statement.</param>
	/// <returns>Returns TRUE if the statement could be read, otherwise FALSE.</returns>
	private bool _Parse(string create)
	{
		string keyword = (IsFunction ? " FUNCTION " : " PROCEDURE ");
		int pos = create.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
		if(pos < 0) { return false; }

		pos += keyword.Length;
		_MySqlBaseDefinitions._ReadQualifiedName(create, ref pos);
		while((pos < create.Length) && char.IsWhiteSpace(create[pos])) { pos++; }
		if((pos >= create.Length) || (create[pos] != '(')) { return false; }

		int end = _MySqlBaseDefinitions._FindClosing(create, pos);
		if(end < 0) { return false; }

		Parameters.Clear();
		foreach(string i in _MySqlBaseDefinitions._SplitList(create[(pos + 1)..end]))
		{
			string text = i.Trim();
			string? mode = null;
			if(!IsFunction)
			{
				mode = MySqlBaseRoutineParameter.IN;
				foreach(string j in new[] { MySqlBaseRoutineParameter.INOUT, MySqlBaseRoutineParameter.OUT, MySqlBaseRoutineParameter.IN })
				{
					if(text.StartsWith(j + " ", StringComparison.OrdinalIgnoreCase) || text.StartsWith(j + "\t", StringComparison.OrdinalIgnoreCase))
					{
						mode = j;
						text = text[j.Length..].TrimStart();
						break;
					}
				}
			}
			int k = 0;
			string name = _MySqlBaseDefinitions._ReadName(text, ref k);
			Parameters.Add(new MySqlBaseRoutineParameter(name, text[k..].Trim(), mode));
		}

		if(IsFunction)
		{
			string rest = create[(end + 1)..].TrimStart();
			if(rest.StartsWith("RETURNS", StringComparison.OrdinalIgnoreCase))
			{
				rest = rest[7..].TrimStart();
				int n = rest.IndexOf('\n');
				Returns = ((n < 0) ? rest : rest[..n]).Trim();
			}
		}
		return true;
	}


	/// <summary>Gets the statement that creates the routine.</summary>
	/// <param name="replace">Determines if <c>CREATE OR REPLACE</c> is written.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreate(bool replace)
	{
		string rval = ("CREATE " + (replace ? "OR REPLACE " : string.Empty) + _MySqlBaseDefinitions._GetDefinerClause(Definer) + _Keyword + " " + QualifiedName + "(" +
					   string.Join(", ", Parameters.Select(m => m._ToSql(_Catalog._Quote, !IsFunction))) + ")");
		if(IsFunction) { rval += ("\n    RETURNS " + Returns.Trim()); }
		if(IsDeterministic) { rval += "\n    DETERMINISTIC"; }

		string access = DataAccess.Trim().ToUpperInvariant();
		if(access != CONTAINS_SQL) { rval += ("\n    " + access); }
		if(Security.Trim().ToUpperInvariant() == INVOKER) { rval += "\n    SQL SECURITY INVOKER"; }
		if(Comment is not null) { rval += ("\n    COMMENT " + MySqlBaseCatalog._Literal(Comment)); }
		return (rval + "\n" + _MySqlBaseDefinitions._TrimStatement(Body));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keyword: <c>FUNCTION</c> or <c>PROCEDURE</c>.</summary>
	private string _Keyword
	{
		get { return (IsFunction ? "FUNCTION" : "PROCEDURE"); }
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


	/// <summary>Gets if the routine is a function; otherwise it is a procedure.</summary>
	public bool IsFunction
	{
		get;
	}


	/// <summary>Gets the parameters.</summary>
	public List<MySqlBaseRoutineParameter> Parameters
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the result type of a function as it is written in SQL; empty for procedures.</summary>
	public string Returns
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the body, for example <c>BEGIN … END</c> or <c>RETURN x + 1</c>.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the routine always returns the same result for the same arguments.</summary>
	public bool IsDeterministic
	{
		get; set;
	}


	/// <summary>Gets or sets the data access, one of <see cref="DATA_ACCESS"/>.</summary>
	public string DataAccess
	{
		get; set;
	} = CONTAINS_SQL;


	/// <summary>Gets or sets whose privileges the routine runs with: <see cref="DEFINER"/> or <see cref="INVOKER"/>.</summary>
	public string Security
	{
		get; set;
	} = DEFINER;


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets the definer as <c>user@host</c>; NULL for the current user.</summary>
	public string? Definer
	{
		get; set;
	}


	/// <summary>Gets why the routine cannot be changed with the editor, NULL if it can.</summary>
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
	public MySqlBaseRoutineDefinition Clone()
	{
		MySqlBaseRoutineDefinition rval = (MySqlBaseRoutineDefinition) MemberwiseClone();
		rval.Parameters = Parameters.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets if the changes create the routine again.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns TRUE if the routine is created again; FALSE if it is new, unchanged or changed with ALTER.</returns>
	/// <remarks>MySQL ignores <c>COMMENT ''</c> in ALTER, so a MySQL routine whose comment is removed is created again.</remarks>
	public bool IsRecreated(MySqlBaseRoutineDefinition? original)
	{
		if(original is null) { return false; }

		MySqlBaseRoutineDefinition altered = Clone();
		altered.Comment = original.Comment;
		altered.DataAccess = original.DataAccess;
		altered.Security = original.Security;
		if((Comment is null) && (original.Comment is not null) && (_Catalog.Features.Flavor == MySqlBaseFlavor.MYSQL)) { return true; }
		return ((Name.Trim() != original.Name) || (altered._GetCreate(false) != original._GetCreate(false)));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseRoutineDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The routine needs a name."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		foreach(MySqlBaseRoutineParameter i in Parameters)
		{
			if(string.IsNullOrWhiteSpace(i.Name)) { return _Error("parametername", "A parameter has no name."); }
			if(!names.Add(i.Name.Trim())) { return _Error("duplicate", "The routine has the parameter $name twice.", i.Name.Trim()); }
			if(string.IsNullOrWhiteSpace(i.Type)) { return _Error("parametertype", "The parameter $name has no data type.", i.Name.Trim()); }
			if((!IsFunction) && ((i.Mode ?? MySqlBaseRoutineParameter.IN).Trim().ToUpperInvariant() is not (MySqlBaseRoutineParameter.IN or MySqlBaseRoutineParameter.OUT or MySqlBaseRoutineParameter.INOUT)))
			{
				return _Error("mode", "The mode of $name is IN, OUT or INOUT.", i.Name.Trim());
			}
		}

		if(IsFunction && string.IsNullOrWhiteSpace(Returns)) { return _Error("returns", "The function needs a result type."); }
		if(!DATA_ACCESS.Contains(DataAccess.Trim().ToUpperInvariant())) { return _Error("access", "The data access is CONTAINS SQL, NO SQL, READS SQL DATA or MODIFIES SQL DATA."); }
		if(Security.Trim().ToUpperInvariant() is not (DEFINER or INVOKER)) { return _Error("security", "The security is DEFINER or INVOKER."); }
		if(string.IsNullOrWhiteSpace(_MySqlBaseDefinitions._TrimStatement(Body))) { return _Error("body", "Enter the body of the routine."); }
		return _MySqlBaseDefinitions._GetDefinerError(Definer);
	}


	/// <summary>Gets the statements that create the routine or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseRoutineDefinition? original)
	{
		if(original is null) { return [_GetCreate(false)]; }

		if(IsRecreated(original))
		{
			if((_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) && (Name.Trim() == original.Name)) { return [_GetCreate(true)]; }
			return ["DROP " + _Keyword + " " + original.QualifiedName, _GetCreate(false)];
		}

		List<string> parts = [];
		if(Comment != original.Comment) { parts.Add("COMMENT " + MySqlBaseCatalog._Literal(Comment ?? string.Empty)); }
		if(DataAccess.Trim().ToUpperInvariant() != original.DataAccess.Trim().ToUpperInvariant()) { parts.Add(DataAccess.Trim().ToUpperInvariant()); }
		if(Security.Trim().ToUpperInvariant() != original.Security.Trim().ToUpperInvariant()) { parts.Add("SQL SECURITY " + Security.Trim().ToUpperInvariant()); }
		if(parts.Count == 0) { return []; }

		return ["ALTER " + _Keyword + " " + original.QualifiedName + " " + string.Join(" ", parts)];
	}
}
