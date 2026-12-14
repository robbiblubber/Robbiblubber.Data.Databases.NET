namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents a schema of an Oracle database in the catalog.</summary>
/// <remarks><para>A schema has folders for tables, views, materialized views, sequences, synonyms, functions, procedures,
///          packages, types, triggers, database links and other objects. Other objects are objects of types the catalog only
///          shows with their definition (<see cref="OracleKinds.Object"/>), for example Java sources, scheduler jobs or
///          queues.</para>
///          <para>The schema <see cref="PUBLIC"/> stands for the public synonyms and only has the folder for synonyms; public
///          synonyms of objects of schemas that Oracle maintains and of local objects the user cannot access have the flag
///          <see cref="CatalogItemFlag.SYSTEM"/>.</para>
///          <para>The names of the objects of most folders are read with one query when the first of these folders is opened.
///          Objects whose status is not <c>VALID</c> have the flag <see cref="CatalogItemFlag.INVALID"/>; for packages and types
///          the status of the body counts as well.</para></remarks>
public sealed class OracleSchemaItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the schema of the public synonyms.</summary>
	public const string PUBLIC = "PUBLIC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types that have folders of their own or belong to other objects.</summary>
	private static readonly HashSet<string> _KnownTypes = new(["TABLE", "TABLE PARTITION", "TABLE SUBPARTITION", "INDEX", "INDEX PARTITION", "INDEX SUBPARTITION",
															  "LOB", "LOB PARTITION", "LOB SUBPARTITION", "VIEW", "MATERIALIZED VIEW", "SEQUENCE", "SYNONYM", "FUNCTION",
															  "PROCEDURE", "PACKAGE", "PACKAGE BODY", "TYPE", "TYPE BODY", "TRIGGER", "DATABASE LINK", "ROLLBACK SEGMENT",
															  "UNDEFINED", "NON-EXISTENT", "CLUSTER", "JAVA DATA"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folders in display order.</summary>
	private readonly IReadOnlyList<CatalogFolder> _Folders;

	/// <summary>Folders by the kind of their items.</summary>
	private readonly Dictionary<CatalogKind, CatalogFolder> _FoldersByKind = [];

	/// <summary>Lock for the object list.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the object list (name, type, status), NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Objects = null;

	/// <summary>Folders that have been loaded since the schema has been invalidated.</summary>
	private readonly HashSet<CatalogFolder> _Loaded = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Server item.</param>
	/// <param name="name">Name of the schema; <see cref="PUBLIC"/> for the public synonyms.</param>
	/// <param name="flags">Flags: <see cref="CatalogItemFlag.SYSTEM"/> for schemas that Oracle maintains,
	///                     <see cref="CatalogItemFlag.ON_DEMAND"/> for schemas whose objects the auto completion only reads on
	///                     demand.</param>
	/// <param name="isSessionUser">Determines if the schema is the schema of the session user.</param>
	internal OracleSchemaItem(OracleCatalog catalog, ICatalogItem parent, string name, CatalogItemFlag flags, bool isSessionUser = false):
							  base(catalog, parent, name, CatalogKind.Schema, true, flags)
	{
		IsSessionUser = isSessionUser;
		if(IsPublic)
		{
			_Folders = [_Add("databases:folder.synonyms", "Synonyms", CatalogKind.Synonym, _LoadSynonymsAsync)];
			return;
		}

		_Folders = [_Add("databases:folder.tables", "Tables", CatalogKind.Table, _LoadTablesAsync),
					_Add("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadRelationsAsync(m, "VIEW", CatalogKind.View, n)),
					_Add("databases:folder.mviews", "Materialized Views", CatalogKind.MaterializedView, (m, n) => _LoadRelationsAsync(m, "MATERIALIZED VIEW", CatalogKind.MaterializedView, n)),
					_Add("databases:folder.sequences", "Sequences", CatalogKind.Sequence, (m, n) => _LoadObjectsAsync(m, "SEQUENCE", CatalogKind.Sequence, n)),
					_Add("databases:folder.synonyms", "Synonyms", CatalogKind.Synonym, _LoadSynonymsAsync),
					_Add("databases:folder.functions", "Functions", CatalogKind.Function, (m, n) => _LoadObjectsAsync(m, "FUNCTION", CatalogKind.Function, n)),
					_Add("databases:folder.procedures", "Procedures", CatalogKind.Procedure, (m, n) => _LoadObjectsAsync(m, "PROCEDURE", CatalogKind.Procedure, n)),
					_Add("oracle:folder.packages", "Packages", CatalogKind.Package, (m, n) => _LoadObjectsAsync(m, "PACKAGE", CatalogKind.Package, n)),
					_Add("databases:folder.types", "Types", CatalogKind.UserDefinedType, (m, n) => _LoadObjectsAsync(m, "TYPE", CatalogKind.UserDefinedType, n)),
					_Add("databases:folder.triggers", "Triggers", CatalogKind.Trigger, _LoadTriggersAsync),
					_Add("oracle:folder.dblinks", "Database Links", OracleKinds.DatabaseLink, _LoadDatabaseLinksAsync),
					_Add("oracle:folder.other", "Other Objects", OracleKinds.Object, _LoadOtherAsync)];
		if(isSessionUser)
		{
			_Folders = [.. _Folders, _Add("oracle:folder.recyclebin", "Recycle Bin", OracleKinds.RecycledObject, _LoadRecycleBinAsync, CatalogItemFlag.ON_DEMAND)];
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of an object type.</summary>
	/// <param name="objectType">Object type of <c>ALL_OBJECTS</c>.</param>
	/// <returns>Returns the kind; <see cref="OracleKinds.Object"/> for types without kind of their own.</returns>
	internal static CatalogKind _GetKind(string objectType)
	{
		return objectType switch
		{
			"TABLE" => CatalogKind.Table,
			"VIEW" => CatalogKind.View,
			"MATERIALIZED VIEW" => CatalogKind.MaterializedView,
			"SEQUENCE" => CatalogKind.Sequence,
			"SYNONYM" => CatalogKind.Synonym,
			"FUNCTION" => CatalogKind.Function,
			"PROCEDURE" => CatalogKind.Procedure,
			"PACKAGE" or "PACKAGE BODY" => CatalogKind.Package,
			"TYPE" or "TYPE BODY" => CatalogKind.UserDefinedType,
			"TRIGGER" => CatalogKind.Trigger,
			"INDEX" => CatalogKind.Index,
			"DATABASE LINK" => OracleKinds.DatabaseLink,
			_ => OracleKinds.Object
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a folder and registers it for its kind.</summary>
	/// <param name="symbol">Locale symbol.</param>
	/// <param name="text">Default text.</param>
	/// <param name="kind">Kind of the items.</param>
	/// <param name="load">Function that loads the items.</param>
	/// <param name="flags">Flags of the folder.</param>
	/// <returns>Returns the folder.</returns>
	/// <remarks>The folders share the object list of the schema. A folder that loads again (it has been invalidated, for
	///          example after an object has been dropped) reads the object list again; the folders that load for the first time use
	///          the current one.</remarks>
	private CatalogFolder _Add(string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load,
							   CatalogItemFlag flags = CatalogItemFlag.NONE)
	{
		CatalogFolder rval = new(Catalog, this, symbol, text, (m, n) =>
		{
			lock(_Lock)
			{
				if(!_Loaded.Add(m)) { _Objects = null; }
			}
			return load(m, n);
		}, flags, kind);
		_FoldersByKind[kind] = rval;
		return rval;
	}


	/// <summary>Gets the object list of the schema.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, type and status of the objects; objects that Oracle has generated, objects in the recycle bin and
	///          partitions are left out.</returns>
	private Task<List<object?[]>> _GetObjectsAsync(CancellationToken cancellationToken)
	{
		Task<List<object?[]>> rval;

		lock(_Lock)
		{
			if((_Objects is null) || _Objects.IsFaulted || _Objects.IsCanceled)
			{
				_Objects = Catalog._QueryAsync("SELECT object_name, object_type, status FROM all_objects WHERE owner = :o AND subobject_name IS NULL AND generated = 'N' " +
											   "AND object_name NOT LIKE 'BIN$%' ORDER BY object_name", CancellationToken.None, ("o", Name));
			}
			rval = _Objects;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Gets the flags of an object.</summary>
	/// <param name="valid">Determines if the object is valid.</param>
	/// <returns>Returns the flags: <see cref="CatalogItemFlag.SYSTEM"/> of the schema, <see cref="CatalogItemFlag.INVALID"/> for
	///          objects that are not valid.</returns>
	private CatalogItemFlag _GetFlags(bool valid)
	{
		return ((Flags & CatalogItemFlag.SYSTEM) | (valid ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID));
	}


	/// <summary>Gets the objects of a type from the object list.</summary>
	/// <param name="objectType">Object type.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names and whether the objects are valid; for packages and types, the body has to be valid as well.</returns>
	private async Task<List<(string Name, bool Valid)>> _GetObjectsAsync(string objectType, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		string body = (objectType + " BODY");
		HashSet<string> invalid = new(rows.Where(m => (OracleCatalog._String(m[1]) is string t) && ((t == objectType) || (t == body)) && (OracleCatalog._String(m[2]) != "VALID"))
										  .Select(m => OracleCatalog._String(m[0])!), StringComparer.Ordinal);

		return rows.Where(m => OracleCatalog._String(m[1]) == objectType).Select(m => OracleCatalog._String(m[0])!).Select(m => (m, !invalid.Contains(m))).ToList();
	}


	/// <summary>Loads the tables of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables; nested tables, overflow segments of index-organized tables, secondary tables, tables in the
	///          recycle bin and the tables of materialized views are left out.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTablesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT t.table_name, CASE WHEN EXISTS (SELECT 1 FROM all_constraints c WHERE c.owner = t.owner AND c.table_name = t.table_name " +
														 "AND c.constraint_type = 'R') THEN 1 ELSE 0 END, t.partitioned FROM all_tables t WHERE t.owner = :o AND t.nested = 'NO' AND t.secondary = 'N' " +
														 "AND t.dropped = 'NO' AND (t.iot_type IS NULL OR t.iot_type = 'IOT') AND NOT EXISTS (SELECT 1 FROM all_mviews v " +
														 "WHERE v.owner = t.owner AND v.container_name = t.table_name) ORDER BY t.table_name", cancellationToken, ("o", Name)).ConfigureAwait(false);

		return rows.Select(m => (ICatalogItem) new OracleTableItem(Catalog, folder, this, OracleCatalog._String(m[0])!, CatalogKind.Table, OracleCatalog._Bool(m[1]),
																   (Flags & CatalogItemFlag.SYSTEM), OracleCatalog._Bool(m[2]))).ToList();
	}


	/// <summary>Loads the views or materialized views of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="objectType">Object type: <c>VIEW</c> or <c>MATERIALIZED VIEW</c>.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the views.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRelationsAsync(CatalogFolder folder, string objectType, CatalogKind kind, CancellationToken cancellationToken)
	{
		return (await _GetObjectsAsync(objectType, cancellationToken).ConfigureAwait(false))
			   .Select(m => (ICatalogItem) new OracleTableItem(Catalog, folder, this, m.Name, kind, false, _GetFlags(m.Valid))).ToList();
	}


	/// <summary>Loads the sequences, functions, procedures, packages or types of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="objectType">Object type.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadObjectsAsync(CatalogFolder folder, string objectType, CatalogKind kind, CancellationToken cancellationToken)
	{
		return (await _GetObjectsAsync(objectType, cancellationToken).ConfigureAwait(false))
			   .Select(m => (ICatalogItem) new OracleObjectItem(Catalog, folder, kind, Name, m.Name, objectType, _GetFlags(m.Valid))).ToList();
	}


	/// <summary>Loads the synonyms of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the synonyms.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSynonymsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT s.synonym_name, s.table_owner, s.table_name, s.db_link, u.oracle_maintained, " +
														 "(SELECT MIN(o.object_type) KEEP (DENSE_RANK FIRST ORDER BY DECODE(o.object_type, 'MATERIALIZED VIEW', 0, 1)) " +
														 "FROM all_objects o WHERE o.owner = s.table_owner AND o.object_name = s.table_name AND o.subobject_name IS NULL " +
														 "AND o.object_type NOT IN ('PACKAGE BODY', 'TYPE BODY', 'INDEX', 'LOB')) FROM all_synonyms s " +
														 "LEFT JOIN all_users u ON u.username = s.table_owner WHERE s.owner = :o ORDER BY s.synonym_name",
														 cancellationToken, ("o", Name)).ConfigureAwait(false);
		HashSet<string> invalid = IsPublic ? [] : new((await _GetObjectsAsync(cancellationToken).ConfigureAwait(false))
													  .Where(m => (OracleCatalog._String(m[1]) == "SYNONYM") && (OracleCatalog._String(m[2]) != "VALID"))
													  .Select(m => OracleCatalog._String(m[0])!), StringComparer.Ordinal);

		List<ICatalogItem> rval = [];
		foreach(object?[] i in rows)
		{
			string name = OracleCatalog._String(i[0])!;
			CatalogItemFlag flags = _GetFlags(!invalid.Contains(name));
			if(IsPublic && (OracleCatalog._Bool(i[4]) || ((i[3] is null or DBNull) && (i[5] is null or DBNull)))) { flags |= CatalogItemFlag.SYSTEM; }

			rval.Add(new OracleSynonymItem(Catalog, folder, this, name, OracleCatalog._String(i[1]), OracleCatalog._String(i[2]) ?? string.Empty, OracleCatalog._String(i[3]), flags,
										   OracleCatalog._String(i[5]), (OracleCatalog._String(i[3]) is null)));
		}
		return rval;
	}


	/// <summary>Loads the triggers of the schema: the triggers of its tables and views as well as its schema and database
	///          triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers; disabled and invalid triggers have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<(string Name, bool Valid)> valid = await _GetObjectsAsync("TRIGGER", cancellationToken).ConfigureAwait(false);
		List<object?[]> rows = await Catalog._QueryAsync("SELECT trigger_name, status FROM all_triggers WHERE owner = :o ORDER BY trigger_name", cancellationToken, ("o", Name)).ConfigureAwait(false);

		return rows.Select(m => (ICatalogItem) OracleObjectItem._Trigger(Catalog, folder, Name, OracleCatalog._String(m[0])!, OracleCatalog._Bool(m[1]),
																		 valid.FirstOrDefault(n => n.Name == OracleCatalog._String(m[0])).Valid, (Flags & CatalogItemFlag.SYSTEM)))
				   .ToList();
	}


	/// <summary>Loads the database links of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the database links.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadDatabaseLinksAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT db_link, username, host, created FROM all_db_links WHERE owner = :o ORDER BY db_link", cancellationToken, ("o", Name)).ConfigureAwait(false);

		return rows.Select(m => (ICatalogItem) new OracleObjectItem(Catalog, folder, OracleKinds.DatabaseLink, Name, OracleCatalog._String(m[0])!, "DATABASE LINK", (Flags & CatalogItemFlag.SYSTEM))
		{
			_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("username", "oracle:property.username".LookUp("User name"), OracleCatalog._String(m[1])),
																				 new CatalogProperty("host", "oracle:property.host".LookUp("Host"), OracleCatalog._String(m[2])),
																				 new CatalogProperty("created", "oracle:property.created".LookUp("Created"), m[3])])
		}).ToList();
	}


	/// <summary>Loads the objects in the recycle bin of the session user.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the dropped objects, shown with their original names and types, the objects dropped last first.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRecycleBinAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Catalog._QueryAsync("SELECT object_name, original_name, type, droptime, can_undrop, can_purge, ts_name, space, partition_name " +
														 "FROM user_recyclebin ORDER BY droptime DESC, original_name", cancellationToken).ConfigureAwait(false);

		return rows.Select(m =>
		{
			string name = OracleCatalog._String(m[0])!, original = (OracleCatalog._String(m[1]) ?? name), type = (OracleCatalog._String(m[2]) ?? string.Empty);
			bool undrop = OracleCatalog._Bool(m[4]), purge = OracleCatalog._Bool(m[5]);
			List<CatalogProperty> properties = [new("original", "oracle:property.original".LookUp("Original name"), original),
												new("type", "databases:property.type".LookUp("Type"), type),
												new("dropped", "oracle:property.dropped".LookUp("Dropped"), m[3]),
												new("partition", "oracle:property.partition".LookUp("Partition"), m[8]),
												new("tablespace", "oracle:property.tablespace".LookUp("Tablespace"), m[6]),
												new("space", "oracle:property.space".LookUp("Space (blocks)"), m[7]),
												new("undrop", "oracle:property.undrop".LookUp("Can be restored"), undrop),
												new("purge", "oracle:property.purge".LookUp("Can be purged"), purge)];
			return (ICatalogItem) new OracleDictionaryItem(Catalog, folder, OracleKinds.RecycledObject, name, CatalogItemFlag.NONE, properties, displayName: original + " (" + type + ")",
														   actions: _OracleActions._ForRecycled(Catalog._Quote(name), type, undrop, purge));
		}).ToList();
	}


	/// <summary>Loads the other objects of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects of the types without folder of their own, ordered by type and name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadOtherAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);

		return rows.Where(m => !_KnownTypes.Contains(OracleCatalog._String(m[1]) ?? string.Empty))
				   .OrderBy(m => OracleCatalog._String(m[1]), StringComparer.Ordinal).ThenBy(m => OracleCatalog._String(m[0]), StringComparer.Ordinal)
				   .Select(m => (ICatalogItem) new OracleObjectItem(Catalog, folder, OracleKinds.Object, Name, OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!,
																	_GetFlags(OracleCatalog._String(m[2]) == "VALID"))).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the folders of kinds of objects.</summary>
	/// <param name="kinds">Kinds.</param>
	/// <returns>Returns the folders that the schema has.</returns>
	internal IReadOnlyList<CatalogFolder> _GetFolders(params CatalogKind[] kinds)
	{
		return kinds.Select(m => _FoldersByKind.GetValueOrDefault(m)).OfType<CatalogFolder>().ToList();
	}


	/// <summary>Finds an object of the schema in the folder for its kind.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	internal async ValueTask<ICatalogItem?> _FindAsync(string name, CatalogKind kind, CancellationToken cancellationToken)
	{
		if(!_FoldersByKind.TryGetValue(kind, out CatalogFolder? folder)) { return null; }
		return (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => (m.Kind == kind) && string.Equals(m.Name, name, StringComparison.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OracleCatalog Catalog
	{
		get { return (OracleCatalog) base.Catalog; }
	}


	/// <summary>Gets if the item stands for the public synonyms.</summary>
	public bool IsPublic
	{
		get { return (Name == PUBLIC); }
	}


	/// <summary>Gets if the schema is the schema of the session user, whose objects can be renamed with <c>RENAME</c>.</summary>
	public bool IsSessionUser
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The schema of the public synonyms is <c>PUBLIC</c>, without quotes.</remarks>
	public override string QualifiedName
	{
		get { return (IsPublic ? PUBLIC : Catalog._Quote(Name)); }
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
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(_Folders);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		if(IsPublic)
		{
			object? count = (await Catalog._QueryAsync("SELECT COUNT(*) FROM all_synonyms WHERE owner = 'PUBLIC'", cancellationToken).ConfigureAwait(false))[0][0];
			return [new CatalogProperty("synonyms", "oracle:property.synonyms".LookUp("Synonyms"), OracleCatalog._Long(count))];
		}

		object?[]? row = (await Catalog._QueryAsync("SELECT u.created, u.oracle_maintained, (SELECT COUNT(*) FROM all_objects o WHERE o.owner = u.username) FROM all_users u WHERE u.username = :o",
													cancellationToken, ("o", Name)).ConfigureAwait(false)).FirstOrDefault();
		string current = await Catalog.GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false);
		if(row is null) { return []; }

		return [new CatalogProperty("created", "oracle:property.created".LookUp("Created"), row[0]),
				new CatalogProperty("maintained", "oracle:property.maintained".LookUp("Maintained by Oracle"), OracleCatalog._Bool(row[1])),
				new CatalogProperty("current", "oracle:property.currentschema".LookUp("Current schema"), (Name == current)),
				new CatalogProperty("objects", "oracle:property.objects".LookUp("Objects"), OracleCatalog._Long(row[2]))];
	}
}
