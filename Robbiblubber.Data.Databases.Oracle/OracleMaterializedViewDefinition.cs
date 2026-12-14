namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes an Oracle materialized view, for the materialized view editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new materialized view.
///          The refresh and query rewrite are changed with <c>ALTER MATERIALIZED VIEW</c>. A changed query or build mode needs a
///          new materialized view: it is dropped and created again, so its data is built again and its privileges are lost
///          (<see cref="NeedsRebuild"/>). Materialized views cannot be renamed.</para></remarks>
public sealed class OracleMaterializedViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Refresh method that refreshes fast if possible, otherwise completely (the default).</summary>
	public const string FORCE = "FORCE";

	/// <summary>Refresh method that applies the changes of the logs.</summary>
	public const string FAST = "FAST";

	/// <summary>Refresh method that runs the query again.</summary>
	public const string COMPLETE = "COMPLETE";

	/// <summary>Refresh method of materialized views that are never refreshed.</summary>
	public const string NEVER = "NEVER";

	/// <summary>Refresh mode on request (<c>DBMS_MVIEW.REFRESH</c> or the action Refresh).</summary>
	public const string DEMAND = "DEMAND";

	/// <summary>Refresh mode at the commit of a transaction that changes the tables.</summary>
	public const string COMMIT = "COMMIT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleMaterializedViewDefinition(string owner, string name)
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


	/// <summary>Gets or sets the refresh method: <see cref="FORCE"/>, <see cref="FAST"/>, <see cref="COMPLETE"/> or
	///          <see cref="NEVER"/>.</summary>
	public string RefreshMethod
	{
		get; set;
	} = FORCE;


	/// <summary>Gets or sets the refresh mode: <see cref="DEMAND"/> or <see cref="COMMIT"/>.</summary>
	public string RefreshMode
	{
		get; set;
	} = DEMAND;


	/// <summary>Gets or sets if the data is built when the materialized view is created (<c>BUILD IMMEDIATE</c>), not at the
	///          first refresh (<c>BUILD DEFERRED</c>).</summary>
	public bool BuildImmediate
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the optimizer may use the materialized view for queries on its tables (<c>ENABLE QUERY
	///          REWRITE</c>).</summary>
	public bool QueryRewrite
	{
		get; set;
	}


	/// <summary>Gets or sets the tablespace, NULL for the default tablespace of the owner.</summary>
	public string? Tablespace
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the time of the last refresh, NULL if it has never been refreshed.</summary>
	public DateTime? LastRefresh
	{
		get; private set;
	}


	/// <summary>Gets the state of the data: <c>FRESH</c>, <c>STALE</c>, <c>UNUSABLE</c> and so on, NULL for a new materialized
	///          view.</summary>
	public string? Staleness
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a materialized view from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such materialized view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleMaterializedViewDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT m.query, m.refresh_method, m.refresh_mode, m.build_mode, m.rewrite_enabled, m.last_refresh_date, m.staleness, " +
												   "(SELECT t.comments FROM all_mview_comments t WHERE t.owner = m.owner AND t.mview_name = m.mview_name), " +
												   "(SELECT t.tablespace_name FROM all_tables t WHERE t.owner = m.owner AND t.table_name = m.container_name) " +
												   "FROM all_mviews m WHERE m.owner = :o AND m.mview_name = :n", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		object?[] row = rows[0];
		return new(owner, name)
		{
			Query = (OracleCatalog._String(row[0]) ?? string.Empty).Trim().TrimEnd(';').TrimEnd(),
			RefreshMethod = (OracleCatalog._String(row[1]) ?? FORCE),
			RefreshMode = ((OracleCatalog._String(row[2]) == COMMIT) ? COMMIT : DEMAND),
			BuildImmediate = (OracleCatalog._String(row[3]) != "DEFERRED"),
			QueryRewrite = (OracleCatalog._String(row[4]) == "Y"),
			LastRefresh = (row[5] as DateTime?),
			Staleness = OracleCatalog._String(row[6]),
			Comment = OracleCatalog._String(row[7]),
			Tablespace = OracleCatalog._String(row[8])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the refresh clause.</summary>
	/// <returns>Returns the clause, for example <c>REFRESH FAST ON COMMIT</c> or <c>NEVER REFRESH</c>.</returns>
	private string _GetRefresh()
	{
		return ((RefreshMethod == NEVER) ? "NEVER REFRESH" : ("REFRESH " + RefreshMethod + " ON " + RefreshMode));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleMaterializedViewDefinition Clone()
	{
		return (OracleMaterializedViewDefinition) MemberwiseClone();
	}


	/// <summary>Gets if the changes need a new materialized view: the query, the build mode or the tablespace have changed.</summary>
	/// <param name="original">Definition in the database, NULL for a new materialized view.</param>
	/// <returns>Returns TRUE if the materialized view is dropped and created again, otherwise returns FALSE.</returns>
	public bool NeedsRebuild(OracleMaterializedViewDefinition? original)
	{
		return ((original is not null) && ((Query.Trim().TrimEnd(';').TrimEnd() != original.Query.Trim()) || (BuildImmediate != original.BuildImmediate) ||
										   (!string.Equals(Tablespace, original.Tablespace, StringComparison.Ordinal))));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new materialized view.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleMaterializedViewDefinition? original)
	{
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("mview", "name", "The materialized view needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name)) { return _OracleDefinitions._Error("mview", "rename", "Materialized views cannot be renamed."); }
		if(Query.Trim().TrimEnd(';').Trim().Length == 0) { return _OracleDefinitions._Error("mview", "query", "The materialized view needs a query."); }
		if(RefreshMethod is not (FORCE or FAST or COMPLETE or NEVER)) { return _OracleDefinitions._Error("mview", "method", "The refresh method is FORCE, FAST, COMPLETE or NEVER."); }
		if(RefreshMode is not (DEMAND or COMMIT)) { return _OracleDefinitions._Error("mview", "mode", "The refresh mode is DEMAND or COMMIT."); }
		if((Tablespace is not null) && (!_OracleDefinitions._IsValidName(Tablespace))) { return _OracleDefinitions._Error("mview", "tablespace", "The tablespace is not valid."); }
		return null;
	}


	/// <summary>Gets the statements that create the materialized view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new materialized view.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(OracleMaterializedViewDefinition? original)
	{
		List<string> rval = [];

		if((original is null) || NeedsRebuild(original))
		{
			if(original is not null) { rval.Add("DROP MATERIALIZED VIEW " + original.QualifiedName); }
			rval.Add("CREATE MATERIALIZED VIEW " + QualifiedName +
					 ((Tablespace is null) ? string.Empty : ("\nTABLESPACE " + _OracleDefinitions._Quote(Tablespace))) +
					 "\nBUILD " + (BuildImmediate ? "IMMEDIATE" : "DEFERRED") + "\n" + _GetRefresh() +
					 (QueryRewrite ? "\nENABLE QUERY REWRITE" : string.Empty) + "\nAS\n" + Query.Trim().TrimEnd(';').TrimEnd());
			if((Comment is not null) || ((original?.Comment) is not null)) { rval.Add(_OracleDefinitions._Comment("MATERIALIZED VIEW " + QualifiedName, Comment)); }
			return rval;
		}

		if((RefreshMethod != original.RefreshMethod) || (RefreshMode != original.RefreshMode)) { rval.Add("ALTER MATERIALIZED VIEW " + QualifiedName + " " + _GetRefresh()); }
		if(QueryRewrite != original.QueryRewrite) { rval.Add("ALTER MATERIALIZED VIEW " + QualifiedName + (QueryRewrite ? " ENABLE" : " DISABLE") + " QUERY REWRITE"); }
		if(Comment != original.Comment) { rval.Add(_OracleDefinitions._Comment("MATERIALIZED VIEW " + QualifiedName, Comment)); }
		return rval;
	}
}
