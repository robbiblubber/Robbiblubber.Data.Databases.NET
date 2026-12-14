namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class represents an index of an SQLite table.</summary>
/// <remarks>Indexes created for PRIMARY KEY and UNIQUE constraints are system objects and cannot be dropped; SQLite keeps no
///          statement for them, so their definition is built from their columns, with a comment on their origin.</remarks>
public sealed class SqliteIndexItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="unique">Determines if the index is unique.</param>
	/// <param name="origin">Origin: <c>c</c> for CREATE INDEX, <c>u</c> for a UNIQUE constraint, <c>pk</c> for a PRIMARY KEY.</param>
	/// <param name="partial">Determines if the index is partial.</param>
	/// <param name="columns">Column names.</param>
	internal SqliteIndexItem(SqliteCatalog catalog, ICatalogItem parent, SqliteTableItem table, string name, bool unique, string origin, bool partial,
							 IReadOnlyList<string> columns): base(catalog, parent, name, CatalogKind.Index, false,
								 ((origin == "c") ? CatalogItemFlag.NONE : CatalogItemFlag.SYSTEM) | (unique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE))
	{
		Table = table;
		IsUnique = unique;
		Origin = origin;
		IsPartial = partial;
		Columns = columns;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public SqliteTableItem Table
	{
		get;
	}


	/// <summary>Gets if the index is unique.</summary>
	public bool IsUnique
	{
		get;
	}


	/// <summary>Gets the origin: <c>c</c> for CREATE INDEX, <c>u</c> for a UNIQUE constraint, <c>pk</c> for a PRIMARY KEY.</summary>
	public string Origin
	{
		get;
	}


	/// <summary>Gets if the index is partial.</summary>
	public bool IsPartial
	{
		get;
	}


	/// <summary>Gets the column names in index order.</summary>
	/// <remarks>Columns of expression indexes have an empty name.</remarks>
	public IReadOnlyList<string> Columns
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Indexes are objects of the database, so the name is qualified with the database, not with the table.</remarks>
	public override string QualifiedName
	{
		get { return (Table.Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		List<object?[]> rows = await ((SqliteCatalog) Catalog)._QueryAsync("SELECT sql FROM " + Table.Database._QuotedSchema + ".sqlite_master WHERE type = 'index' AND name = @n",
																		  cancellationToken, ("@n", Name)).ConfigureAwait(false);

		string? rval = ((rows.Count == 0) ? null : SqliteCatalog._String(rows[0][0]));
		if((rval is not null) || (Origin == "c")) { return rval; }

		SqliteLanguage lang = SqliteLanguage.Instance;
		string comment = ((Origin == "pk") ? "sqlite:definition.autopk".LookUp("Created automatically by SQLite for the primary key of $TABLE.", ("TABLE", Table.Name))
										   : "sqlite:definition.autounique".LookUp("Created automatically by SQLite for a UNIQUE constraint of $TABLE.", ("TABLE", Table.Name)));
		return ("-- " + comment + "\n" + "CREATE " + (IsUnique ? "UNIQUE " : string.Empty) + "INDEX " + QualifiedName + " ON " + lang.QuoteIdentifier(Table.Name) +
				" (" + string.Join(", ", Columns.Select(lang.QuoteIdentifier)) + ");");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		string origin = Origin switch
		{
			"pk" => "sqlite:origin.pk".LookUp("Primary key"),
			"u" => "sqlite:origin.u".LookUp("Unique constraint"),
			_ => "sqlite:origin.c".LookUp("CREATE INDEX")
		};

		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), Table.Name),
																new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", Columns)),
																new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), IsUnique),
																new CatalogProperty("origin", "sqlite:property.origin".LookUp("Origin"), origin),
																new CatalogProperty("partial", "sqlite:property.partial".LookUp("Partial"), IsPartial)]);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		CatalogSqlAction reindex = new("reindex", "sqlite:action.reindex", "Rebuild", CatalogActionOption.NONE, m => "REINDEX " + m.QualifiedName);

		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return [reindex]; }
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "DROP INDEX " + m.QualifiedName), reindex];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Indexes that SQLite has created for constraints cannot be renamed. SQLite cannot rename indexes, so the index is dropped and
	///          created again with the new name.</remarks>
	public bool CanRename
	{
		get { return (Origin == "c"); }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		SqliteCatalog._CheckRename(this, name);
		if(name == Name) { return []; }

		string? sql = await GetDefinitionAsync(cancellationToken).ConfigureAwait(false);
		if(sql is null) { throw new InvalidOperationException("The index has no definition."); }

		return ["DROP INDEX " + QualifiedName, _SqliteDdl._ReplaceName(sql, "INDEX", name)];
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		await Catalog.ExecuteScriptAsync(statements, cancellationToken).ConfigureAwait(false);
	}
}