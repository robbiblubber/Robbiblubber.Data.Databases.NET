namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class represents a trigger of an SQLite table or view.</summary>
public sealed class SqliteTriggerItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition.</summary>
	private readonly string? _Sql;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name.</param>
	/// <param name="sql">Definition.</param>
	internal SqliteTriggerItem(SqliteCatalog catalog, ICatalogItem parent, SqliteTableItem table, string name, string? sql): base(catalog, parent, name, CatalogKind.Trigger, false)
	{
		Table = table;
		_Sql = sql;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table or view.</summary>
	public SqliteTableItem Table
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Triggers are objects of the database, so the name is qualified with the database, not with the table.</remarks>
	public override string QualifiedName
	{
		get { return (Table.Database._Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>The definition is read together with the trigger; it is up to date as long as the parent folder is.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Sql);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("table", "databases:property.table".LookUp("Table"), Table.Name)]);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "DROP TRIGGER " + m.QualifiedName)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>SQLite cannot rename triggers, so the trigger is dropped and created again with the new name.</remarks>
	public bool CanRename
	{
		get { return (_Sql is not null); }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		SqliteCatalog._CheckRename(this, name);
		if(name == Name) { return []; }

		string? sql = await GetDefinitionAsync(cancellationToken).ConfigureAwait(false);
		if(sql is null) { throw new InvalidOperationException("The trigger has no definition."); }

		return ["DROP TRIGGER " + QualifiedName, _SqliteDdl._ReplaceName(sql, "TRIGGER", name)];
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		await Catalog.ExecuteScriptAsync(statements, cancellationToken).ConfigureAwait(false);
	}
}