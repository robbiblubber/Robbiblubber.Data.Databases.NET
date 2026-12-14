namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class represents an object of a catalog of the MySQL family without parts of its own: a function, procedure,
///          event, sequence, index, trigger or partition.</summary>
/// <remarks>The definition and the properties are read when they are requested.</remarks>
public sealed class MySqlBaseObjectItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Qualified name.</summary>
	private readonly string _QualifiedName;

	/// <summary>Function that reads the definition.</summary>
	private readonly Func<CancellationToken, Task<string?>> _Definition;

	/// <summary>Function that reads the properties.</summary>
	private readonly Func<CancellationToken, Task<IReadOnlyList<CatalogProperty>>> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="definition">Function that reads the definition.</param>
	/// <param name="properties">Function that reads the properties.</param>
	internal MySqlBaseObjectItem(MySqlBaseCatalog catalog, ICatalogItem parent, CatalogKind kind, string database, string name, string qualifiedName, CatalogItemFlag flags,
								 Func<CancellationToken, Task<string?>> definition, Func<CancellationToken, Task<IReadOnlyList<CatalogProperty>>> properties):
								 base(catalog, parent, name, kind, false, flags)
	{
		Database = database;
		_QualifiedName = qualifiedName;
		_Definition = definition;
		_Properties = properties;
	}


	/// <summary>Creates a new instance of this class with a definition and properties that are known.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="definition">Definition, NULL for none.</param>
	/// <param name="properties">Properties.</param>
	internal MySqlBaseObjectItem(MySqlBaseCatalog catalog, ICatalogItem parent, CatalogKind kind, string database, string name, string qualifiedName, CatalogItemFlag flags,
								 string? definition, IReadOnlyList<CatalogProperty> properties):
								 this(catalog, parent, kind, database, name, qualifiedName, flags, m => Task.FromResult(definition), m => Task.FromResult(properties))
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that renames the object.</summary>
	/// <param name="name">New name, quoted where necessary.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetRenameStatement(string name)
	{
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) Catalog;
		if(Kind == MySqlBaseKinds.Event) { return ("ALTER EVENT " + QualifiedName + " RENAME TO " + catalog._Quote(Database) + "." + name); }
		if(Kind == CatalogKind.Sequence) { return ("RENAME TABLE " + QualifiedName + " TO " + catalog._Quote(Database) + "." + name); }
		return ("ALTER TABLE " + ((CatalogSqlAction.GetOwner(this) as MySqlBaseTableItem)?.QualifiedName ?? string.Empty) + " RENAME INDEX " + MySqlBaseCatalog._Backtick(Name) + " TO " + name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the partitioning method of a partition, for example <c>RANGE COLUMNS</c>; NULL for other objects.</summary>
	internal string? _PartitionMethod
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the object can be renamed: events, sequences and indexes other than the primary key of user databases.</summary>
	private bool _CanRename
	{
		get
		{
			if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return false; }
			return ((Kind == MySqlBaseKinds.Event) || (Kind == CatalogKind.Sequence) || ((Kind == CatalogKind.Index) && (!Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)) &&
					(CatalogSqlAction.GetOwner(this) is MySqlBaseTableItem)));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return _QualifiedName; }
	}


	/// <inheritdoc/>
	/// <remarks>Objects are dropped ("Drop"). Events are enabled or disabled; indexes other than the primary key are made
	///          invisible or visible (MySQL) or ignored (MariaDB); partitions are truncated, analyzed, optimized, checked and rebuilt,
	///          and those of RANGE and LIST partitioning dropped. Objects of system databases have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MySqlBaseActions._ForObject(this);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return _Definition(cancellationToken);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return _Properties(cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Events (<c>ALTER EVENT … RENAME TO</c>), sequences (<c>RENAME TABLE</c>) and indexes other than the primary key
	///          (<c>RENAME INDEX</c>) can be renamed; routines, triggers and partitions cannot, and neither can objects of system
	///          databases.</remarks>
	public bool CanRename
	{
		get { return _CanRename; }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_MySqlBaseActions._GetRenameStatements(this, name, m => _GetRenameStatement(m)));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _MySqlBaseActions._RenameAsync(this, name, cancellationToken);
	}
}
