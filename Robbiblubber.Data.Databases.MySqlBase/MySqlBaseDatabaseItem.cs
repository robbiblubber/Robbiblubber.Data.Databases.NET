namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class represents a database of a server of the MySQL family in the catalog.</summary>
/// <remarks><para>MySQL and MariaDB call databases schemas as well; qualified names have the form <c>database.table</c>.</para>
///          <para>A database has folders for tables, views, functions, procedures and events; on MariaDB also for sequences. The
///          names of all objects are read with one round trip when the first folder is opened.</para></remarks>
public class MySqlBaseDatabaseItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folders in display order.</summary>
	private readonly IReadOnlyList<CatalogFolder> _Folders;

	/// <summary>Folders by the kind of their items.</summary>
	private readonly Dictionary<CatalogKind, CatalogFolder> _FoldersByKind = new();

	/// <summary>Lock for the object list.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the object list, NULL if it has not been requested.</summary>
	/// <remarks>The result sets are the tables and views with their type, the tables with foreign keys, the routines and the
	///          events.</remarks>
	private Task<List<List<object?[]>>>? _Objects = null;

	/// <summary>Folders that have been loaded since the database has been invalidated.</summary>
	private readonly HashSet<CatalogFolder> _Loaded = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Server item.</param>
	/// <param name="name">Name of the database.</param>
	/// <param name="flags">Flags: <see cref="CatalogItemFlag.SYSTEM"/> for system databases, <see cref="CatalogItemFlag.ON_DEMAND"/>
	///                     for databases whose objects the auto completion only reads on demand.</param>
	public MySqlBaseDatabaseItem(MySqlBaseCatalog catalog, ICatalogItem parent, string name, CatalogItemFlag flags): base(catalog, parent, name, CatalogKind.Database, true, flags)
	{
		List<CatalogFolder> folders = [_Add("databases:folder.tables", "Tables", CatalogKind.Table, (m, n) => _LoadRelationsAsync(m, CatalogKind.Table, n)),
									   _Add("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadRelationsAsync(m, CatalogKind.View, n))];
		if(catalog.Features.SupportsSequences)
		{
			folders.Add(_Add("databases:folder.sequences", "Sequences", CatalogKind.Sequence, _LoadSequencesAsync));
		}
		folders.Add(_Add("databases:folder.functions", "Functions", CatalogKind.Function, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Function, n)));
		folders.Add(_Add("databases:folder.procedures", "Procedures", CatalogKind.Procedure, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Procedure, n)));
		folders.Add(_Add("mysqlbase:folder.events", "Events", MySqlBaseKinds.Event, _LoadEventsAsync));
		_Folders = folders;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a folder and registers it for its kind.</summary>
	/// <param name="symbol">Locale symbol.</param>
	/// <param name="text">Default text.</param>
	/// <param name="kind">Kind of the items.</param>
	/// <param name="load">Function that loads the items.</param>
	/// <returns>Returns the folder.</returns>
	/// <remarks>The folders share the object list of the database. A folder that loads again (it has been invalidated, for
	///          example after an object has been dropped) reads the object list again; the folders that load for the first time use
	///          the current one.</remarks>
	private CatalogFolder _Add(string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load)
	{
		CatalogFolder rval = new(Catalog, this, symbol, text, (m, n) =>
		{
			lock(_Lock)
			{
				if(!_Loaded.Add(m)) { _Objects = null; }
			}
			return load(m, n);
		}, contentKind: kind);
		_FoldersByKind[kind] = rval;
		return rval;
	}


	/// <summary>Gets the object list of the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result sets: tables and views, tables with foreign keys, routines, events.</returns>
	private Task<List<List<object?[]>>> _GetObjectsAsync(CancellationToken cancellationToken)
	{
		Task<List<List<object?[]>>> rval;

		lock(_Lock)
		{
			if((_Objects is null) || _Objects.IsFaulted || _Objects.IsCanceled)
			{
				_Objects = Catalog._QuerySetsAsync("SELECT TABLE_NAME, TABLE_TYPE FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d ORDER BY TABLE_NAME; " +
												   "SELECT DISTINCT TABLE_NAME FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA = @d; " +
												   "SELECT ROUTINE_NAME, ROUTINE_TYPE FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @d ORDER BY ROUTINE_NAME; " +
												   "SELECT EVENT_NAME, STATUS FROM information_schema.EVENTS WHERE EVENT_SCHEMA = @d ORDER BY EVENT_NAME",
												   CancellationToken.None, ("d", Name));
			}
			rval = _Objects;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Loads the tables or views of the database.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Table"/> or <see cref="CatalogKind.View"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables or views.</returns>
	/// <remarks>System-versioned tables are tables; the tables of <c>information_schema</c> (<c>SYSTEM VIEW</c>) are views.</remarks>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRelationsAsync(CatalogFolder folder, CatalogKind kind, CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		HashSet<string> foreignKeys = new(sets[1].Select(m => MySqlBaseCatalog._String(m[0]) ?? string.Empty), StringComparer.Ordinal);

		List<ICatalogItem> rval = new();
		foreach(object?[] i in sets[0])
		{
			string name = MySqlBaseCatalog._String(i[0])!, type = (MySqlBaseCatalog._String(i[1]) ?? string.Empty);
			if(MySqlBaseTableItem._GetKind(type) != kind) { continue; }

			rval.Add(new MySqlBaseTableItem(Catalog, folder, Name, name, type, foreignKeys.Contains(name), (Flags & CatalogItemFlag.SYSTEM)));
		}
		return rval;
	}


	/// <summary>Loads the sequences of the database (MariaDB).</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the sequences.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSequencesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);

		List<ICatalogItem> rval = new();
		foreach(object?[] i in sets[0])
		{
			if(MySqlBaseCatalog._String(i[1]) != "SEQUENCE") { continue; }

			string name = MySqlBaseCatalog._String(i[0])!, qualified = Catalog._Qualify(Name, name);
			rval.Add(new MySqlBaseObjectItem(Catalog, folder, CatalogKind.Sequence, Name, name, qualified, (Flags & CatalogItemFlag.SYSTEM),
											 async m => ((await Catalog._ShowCreateAsync("SEQUENCE", qualified, 1, m).ConfigureAwait(false)) is string sql) ? (sql.Trim() + ";\n") : null,
											 m => _LoadSequencePropertiesAsync(qualified, m)));
		}
		return rval;
	}


	/// <summary>Loads the properties of a sequence.</summary>
	/// <param name="qualifiedName">Qualified name of the sequence.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties.</returns>
	private async Task<IReadOnlyList<CatalogProperty>> _LoadSequencePropertiesAsync(string qualifiedName, CancellationToken cancellationToken)
	{
		object?[]? row = (await Catalog._QueryAsync("SELECT start_value, minimum_value, maximum_value, increment, cache_size, cycle_option, next_not_cached_value FROM " + qualifiedName,
													cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return []; }

		return [new CatalogProperty("start", "mysqlbase:property.start".LookUp("Start"), MySqlBaseCatalog._Long(row[0])),
				new CatalogProperty("minimum", "mysqlbase:property.minimum".LookUp("Minimum"), MySqlBaseCatalog._Long(row[1])),
				new CatalogProperty("maximum", "mysqlbase:property.maximum".LookUp("Maximum"), MySqlBaseCatalog._Long(row[2])),
				new CatalogProperty("increment", "mysqlbase:property.increment".LookUp("Increment"), MySqlBaseCatalog._Long(row[3])),
				new CatalogProperty("cache", "mysqlbase:property.cache".LookUp("Cache"), MySqlBaseCatalog._Long(row[4])),
				new CatalogProperty("cycle", "mysqlbase:property.cycle".LookUp("Cycle"), MySqlBaseCatalog._Bool(row[5])),
				new CatalogProperty("next", "mysqlbase:property.next".LookUp("Next value (not cached)"), MySqlBaseCatalog._Long(row[6]))];
	}


	/// <summary>Loads the functions or procedures of the database.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Function"/> or <see cref="CatalogKind.Procedure"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the routines.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRoutinesAsync(CatalogFolder folder, CatalogKind kind, CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		string keyword = ((kind == CatalogKind.Function) ? "FUNCTION" : "PROCEDURE");

		List<ICatalogItem> rval = new();
		foreach(object?[] i in sets[2])
		{
			if(MySqlBaseCatalog._String(i[1]) != keyword) { continue; }

			string name = MySqlBaseCatalog._String(i[0])!, qualified = Catalog._Qualify(Name, name);
			rval.Add(new MySqlBaseObjectItem(Catalog, folder, kind, Name, name, qualified, (Flags & CatalogItemFlag.SYSTEM),
											 async m => ((await Catalog._ShowCreateAsync(keyword, qualified, 2, m).ConfigureAwait(false)) is string sql) ? MySqlBaseCatalog._Statement(sql) : null,
											 m => _LoadRoutinePropertiesAsync(name, keyword, m)));
		}
		return rval;
	}


	/// <summary>Loads the properties of a routine.</summary>
	/// <param name="name">Name of the routine.</param>
	/// <param name="keyword">Type: <c>FUNCTION</c> or <c>PROCEDURE</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties.</returns>
	private async Task<IReadOnlyList<CatalogProperty>> _LoadRoutinePropertiesAsync(string name, string keyword, CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await Catalog._QuerySetsAsync("SELECT DTD_IDENTIFIER, IS_DETERMINISTIC, SQL_DATA_ACCESS, SECURITY_TYPE, DEFINER, CREATED, LAST_ALTERED, ROUTINE_COMMENT " +
																   "FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @d AND ROUTINE_NAME = @n AND ROUTINE_TYPE = @t; " +
																   "SELECT PARAMETER_MODE, PARAMETER_NAME, DTD_IDENTIFIER FROM information_schema.PARAMETERS " +
																   "WHERE SPECIFIC_SCHEMA = @d AND SPECIFIC_NAME = @n AND ROUTINE_TYPE = @t AND ORDINAL_POSITION > 0 ORDER BY ORDINAL_POSITION",
																   cancellationToken, ("d", Name), ("n", name), ("t", keyword)).ConfigureAwait(false);
		object?[]? row = sets[0].FirstOrDefault();
		if(row is null) { return []; }

		string parameters = string.Join(", ", sets[1].Select(m => (((MySqlBaseCatalog._String(m[0]) is string mode) ? (mode + " ") : string.Empty) +
																   Catalog._Quote(MySqlBaseCatalog._String(m[1]) ?? string.Empty) + " " + MySqlBaseCatalog._String(m[2])).Trim()));
		List<CatalogProperty> rval = [new CatalogProperty("parameters", "mysqlbase:property.parameters".LookUp("Parameters"), parameters)];
		if(keyword == "FUNCTION") { rval.Add(new CatalogProperty("returns", "mysqlbase:property.returns".LookUp("Returns"), MySqlBaseCatalog._String(row[0]))); }
		rval.Add(new CatalogProperty("deterministic", "mysqlbase:property.deterministic".LookUp("Deterministic"), MySqlBaseCatalog._Bool(row[1])));
		rval.Add(new CatalogProperty("dataaccess", "mysqlbase:property.dataaccess".LookUp("Data access"), MySqlBaseCatalog._String(row[2])));
		rval.Add(new CatalogProperty("security", "mysqlbase:property.security".LookUp("Security"), MySqlBaseCatalog._String(row[3])));
		rval.Add(new CatalogProperty("definer", "mysqlbase:property.definer".LookUp("Definer"), MySqlBaseCatalog._String(row[4])));
		rval.Add(new CatalogProperty("created", "mysqlbase:property.created".LookUp("Created"), row[5]));
		rval.Add(new CatalogProperty("altered", "mysqlbase:property.altered".LookUp("Last changed"), row[6]));
		rval.Add(new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), _NullIfEmpty(MySqlBaseCatalog._String(row[7]))));
		return rval;
	}


	/// <summary>Loads the events of the database.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the events; disabled events have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadEventsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);

		List<ICatalogItem> rval = new();
		foreach(object?[] i in sets[3])
		{
			string name = MySqlBaseCatalog._String(i[0])!, qualified = Catalog._Qualify(Name, name);
			CatalogItemFlag flags = ((Flags & CatalogItemFlag.SYSTEM) | ((MySqlBaseCatalog._String(i[1]) == "ENABLED") ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID));

			rval.Add(new MySqlBaseObjectItem(Catalog, folder, MySqlBaseKinds.Event, Name, name, qualified, flags,
											 async m => ((await Catalog._ShowCreateAsync("EVENT", qualified, 3, m).ConfigureAwait(false)) is string sql) ? MySqlBaseCatalog._Statement(sql) : null,
											 m => _LoadEventPropertiesAsync(name, m)));
		}
		return rval;
	}


	/// <summary>Loads the properties of an event.</summary>
	/// <param name="name">Name of the event.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties.</returns>
	private async Task<IReadOnlyList<CatalogProperty>> _LoadEventPropertiesAsync(string name, CancellationToken cancellationToken)
	{
		object?[]? row = (await Catalog._QueryAsync("SELECT EVENT_TYPE, EXECUTE_AT, INTERVAL_VALUE, INTERVAL_FIELD, STARTS, ENDS, STATUS, ON_COMPLETION, LAST_EXECUTED, DEFINER, " +
													"CREATED, LAST_ALTERED, EVENT_COMMENT FROM information_schema.EVENTS WHERE EVENT_SCHEMA = @d AND EVENT_NAME = @n",
													cancellationToken, ("d", Name), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return []; }

		string schedule = ((MySqlBaseCatalog._String(row[0]) == "RECURRING") ? ("EVERY " + MySqlBaseCatalog._String(row[2]) + " " + MySqlBaseCatalog._String(row[3]))
																			 : ("AT " + MySqlBaseCatalog._String(row[1])));
		return [new CatalogProperty("schedule", "mysqlbase:property.schedule".LookUp("Schedule"), schedule),
				new CatalogProperty("starts", "mysqlbase:property.starts".LookUp("Starts"), row[4]),
				new CatalogProperty("ends", "mysqlbase:property.ends".LookUp("Ends"), row[5]),
				new CatalogProperty("status", "mysqlbase:property.status".LookUp("Status"), MySqlBaseCatalog._String(row[6])),
				new CatalogProperty("oncompletion", "mysqlbase:property.oncompletion".LookUp("On completion"), MySqlBaseCatalog._String(row[7])),
				new CatalogProperty("lastexecuted", "mysqlbase:property.lastexecuted".LookUp("Last executed"), row[8]),
				new CatalogProperty("definer", "mysqlbase:property.definer".LookUp("Definer"), MySqlBaseCatalog._String(row[9])),
				new CatalogProperty("created", "mysqlbase:property.created".LookUp("Created"), row[10]),
				new CatalogProperty("altered", "mysqlbase:property.altered".LookUp("Last changed"), row[11]),
				new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), _NullIfEmpty(MySqlBaseCatalog._String(row[12])))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets NULL for an empty text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, NULL if it is NULL or empty.</returns>
	internal static string? _NullIfEmpty(string? text)
	{
		return (string.IsNullOrEmpty(text) ? null : text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds an object of the database in the folder for its kind.</summary>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	/// <remarks>Triggers are found through the table they belong to.</remarks>
	internal async ValueTask<ICatalogItem?> _FindAsync(string name, CatalogKind kind, CancellationToken cancellationToken)
	{
		if(kind == CatalogKind.Trigger)
		{
			object?[]? row = (await Catalog._QueryAsync("SELECT EVENT_OBJECT_TABLE FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = @d AND TRIGGER_NAME = @n",
														cancellationToken, ("d", Name), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
			if((row is null) || (await _FindAsync(MySqlBaseCatalog._String(row[0]) ?? string.Empty, CatalogKind.Table, cancellationToken).ConfigureAwait(false) is not MySqlBaseTableItem table))
			{
				return null;
			}
			return await table._FindTriggerAsync(name, cancellationToken).ConfigureAwait(false);
		}

		if(!_FoldersByKind.TryGetValue(kind, out CatalogFolder? folder)) { return null; }
		return (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => (m.Kind == kind) && string.Equals(m.Name, name, StringComparison.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MySqlBaseCatalog Catalog
	{
		get { return (MySqlBaseCatalog) base.Catalog; }
	}


	/// <summary>Gets if the database is the default database of the connection.</summary>
	public bool IsDefault
	{
		get { return string.Equals(Name, Catalog.DefaultDatabase, StringComparison.Ordinal); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Quote(Name); }
	}


	/// <inheritdoc/>
	/// <remarks>The folders are invalidated as well, and the object list is read again.</remarks>
	public override void Invalidate()
	{
		base.Invalidate();

		lock(_Lock)
		{
			_Objects = null;
			_Loaded.Clear();
		}
		foreach(CatalogFolder i in _Folders) { i.Invalidate(); }
	}


	/// <inheritdoc/>
	/// <remarks>User databases are dropped ("Drop"); system databases have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MySqlBaseActions._ForDatabase(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(_Folders);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>CREATE DATABASE</c> as <c>SHOW CREATE DATABASE</c> returns it.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string? sql = await Catalog._ShowCreateAsync("DATABASE", QualifiedName, 1, cancellationToken).ConfigureAwait(false);
		return ((sql is null) ? null : (sql.Trim() + ";\n"));
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<List<object?[]>> sets = await Catalog._QuerySetsAsync("SELECT DEFAULT_CHARACTER_SET_NAME, DEFAULT_COLLATION_NAME FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @d; " +
																   "SELECT COUNT(*), SUM(DATA_LENGTH + INDEX_LENGTH) FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d",
																   cancellationToken, ("d", Name)).ConfigureAwait(false);
		object?[]? row = sets[0].FirstOrDefault();
		if(row is null) { return []; }

		object?[] sizes = sets[1][0];
		return [new CatalogProperty("characterset", "mysqlbase:property.characterset".LookUp("Character set"), MySqlBaseCatalog._String(row[0])),
				new CatalogProperty("collation", "mysqlbase:property.collation".LookUp("Collation"), MySqlBaseCatalog._String(row[1])),
				new CatalogProperty("default", "mysqlbase:property.defaultdatabase".LookUp("Default database"), IsDefault),
				new CatalogProperty("tables", "mysqlbase:property.tables".LookUp("Tables and views"), MySqlBaseCatalog._Long(sizes[0])),
				new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), MySqlBaseCatalog._Long(sizes[1]))];
	}
}
