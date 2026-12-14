namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes an Oracle view, for the view editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new view. The view is
///          written with <c>CREATE OR REPLACE [FORCE] VIEW … AS</c> whenever its query or options change, so its privileges
///          and its triggers stay. Only views of the session user can be renamed (<c>RENAME</c>).</para>
///          <para>Oracle creates views with errors (with <c>FORCE</c>) and reports them in <c>ALL_ERRORS</c>; the catalog then
///          throws an <see cref="OracleCompilationException"/>.</para></remarks>
public sealed class OracleViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleViewDefinition(string owner, string name)
	{
		Owner = owner;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the query, without terminating semicolon.</summary>
	public string Query
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the view is created even if its tables do not exist or the user lacks privileges (<c>FORCE</c>).</summary>
	public bool Force
	{
		get; set;
	}


	/// <summary>Gets or sets if the view cannot be changed with DML (<c>WITH READ ONLY</c>).</summary>
	public bool ReadOnly
	{
		get; set;
	}


	/// <summary>Gets or sets if inserted and updated rows must be visible through the view (<c>WITH CHECK OPTION</c>).</summary>
	public bool CheckOption
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets if the view can be renamed: it belongs to the session user.</summary>
	public bool CanRename
	{
		get; private set;
	} = true;


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a view from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleViewDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT v.text, v.read_only, (SELECT MAX(k.constraint_type) FROM all_constraints k WHERE k.owner = v.owner " +
												   "AND k.table_name = v.view_name AND k.constraint_type IN ('O', 'V')), " +
												   "(SELECT t.comments FROM all_tab_comments t WHERE t.owner = v.owner AND t.table_name = v.view_name), " +
												   "SYS_CONTEXT('USERENV', 'SESSION_USER') FROM all_views v WHERE v.owner = :o AND v.view_name = :n",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		string query = (OracleCatalog._String(rows[0][0]) ?? string.Empty).Trim().TrimEnd(';').TrimEnd();
		string? constraint = OracleCatalog._String(rows[0][2]);
		string? suffix = ((constraint == "O") ? "WITH READ ONLY" : ((constraint == "V") ? "WITH CHECK OPTION" : null));
		if((suffix is not null) && query.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) { query = query[..^suffix.Length].TrimEnd(); }

		return new(owner, name)
		{
			Query = query,
			ReadOnly = ((OracleCatalog._String(rows[0][1]) == "Y") || (constraint == "O")),
			CheckOption = (constraint == "V"),
			Comment = OracleCatalog._String(rows[0][3]),
			CanRename = (OracleCatalog._String(rows[0][4]) == owner)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleViewDefinition Clone()
	{
		return (OracleViewDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleViewDefinition? original)
	{
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("view", "name", "The view needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name) && (!original.CanRename)) { return _OracleDefinitions._Error("view", "rename", "Only views of your own schema can be renamed."); }
		if(Query.Trim().TrimEnd(';').Trim().Length == 0) { return _OracleDefinitions._Error("view", "query", "The view needs a query."); }
		if(ReadOnly && CheckOption) { return _OracleDefinitions._Error("view", "readonlycheck", "A view is either read-only or has a check option."); }
		return null;
	}


	/// <summary>Gets the statements that create the view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>The view is renamed last, so a failing change leaves its name as it was.</remarks>
	public IReadOnlyList<string> GetStatements(OracleViewDefinition? original)
	{
		List<string> rval = [];
		string query = Query.Trim().TrimEnd(';').TrimEnd();
		string create = ("CREATE OR REPLACE " + (Force ? "FORCE " : string.Empty) + "VIEW " + QualifiedName + " AS\n" + query +
						 (ReadOnly ? "\nWITH READ ONLY" : (CheckOption ? "\nWITH CHECK OPTION" : string.Empty)));

		if(original is null)
		{
			rval.Add(create);
			if(Comment is not null) { rval.Add(_OracleDefinitions._Comment("TABLE " + QualifiedName, Comment)); }
			return rval;
		}

		if((query != original.Query.Trim()) || (Force != original.Force) || (ReadOnly != original.ReadOnly) || (CheckOption != original.CheckOption))
		{
			rval.Add(create.Replace("VIEW " + QualifiedName + " AS", "VIEW " + original.QualifiedName + " AS"));
		}
		if(Comment != original.Comment) { rval.Add(_OracleDefinitions._Comment("TABLE " + original.QualifiedName, Comment)); }
		if(Name != original.Name) { rval.Add("RENAME " + _OracleDefinitions._Quote(original.Name) + " TO " + _OracleDefinitions._Quote(Name)); }
		return rval;
	}
}
