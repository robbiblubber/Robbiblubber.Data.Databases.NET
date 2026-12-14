namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a schema of a SQL Server database in the catalog.</summary>
/// <remarks><para>A schema has folders for tables, views, synonyms, sequences, procedures, functions, types and other objects; the
///          system schemas <c>sys</c> and <c>INFORMATION_SCHEMA</c> only have folders for views, procedures and functions. Other
///          objects are objects of rare kinds that the catalog shows with their properties and definition
///          (<see cref="SqlServerKinds.Object"/>): rules, defaults, queues, security policies and XML schema collections.</para>
///          <para>The folders take their objects from the lists of the database, so a schema needs no query of its own. Objects
///          that SQL Server ships (<c>is_ms_shipped</c>) have the flag <see cref="CatalogItemFlag.SYSTEM"/>.</para></remarks>
public sealed class SqlServerSchemaItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types that have folders of their own.</summary>
	private static readonly HashSet<string> _KnownTypes = new(["U", "ET", "V", "SN", "SO", "P", "PC", "X", "RF", "FN", "IF", "TF", "FS", "FT", "AF", "TT", "S", "IT"],
															  StringComparer.Ordinal);

	/// <summary>Types of procedures.</summary>
	private static readonly string[] _Procedures = ["P", "PC", "X", "RF"];

	/// <summary>Types of functions.</summary>
	private static readonly string[] _Functions = ["FN", "IF", "TF", "FS", "FT", "AF"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folders in display order.</summary>
	private readonly IReadOnlyList<CatalogFolder> _Folders;

	/// <summary>Folders by the kind of their items.</summary>
	private readonly Dictionary<CatalogKind, CatalogFolder> _FoldersByKind = [];

	/// <summary>Lock for the loaded folders.</summary>
	private readonly object _Lock = new();

	/// <summary>Folders that have been loaded since the schema has been invalidated.</summary>
	private readonly HashSet<CatalogFolder> _Loaded = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="schemaId">Schema ID.</param>
	/// <param name="owner">Owner, NULL if unknown.</param>
	/// <param name="flags">Flags.</param>
	internal SqlServerSchemaItem(SqlServerCatalog catalog, SqlServerDatabaseItem database, string name, long schemaId, string? owner, CatalogItemFlag flags):
								 base(catalog, database, name, CatalogKind.Schema, true, flags)
	{
		Database = database;
		SchemaId = schemaId;
		Owner = owner;

		if(IsSystemSchema)
		{
			_Folders = [_Add("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadRelationsAsync(m, CatalogKind.View, n)),
						_Add("databases:folder.procedures", "Procedures", CatalogKind.Procedure, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Procedure, _Procedures, n)),
						_Add("databases:folder.functions", "Functions", CatalogKind.Function, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Function, _Functions, n))];
			return;
		}

		_Folders = [_Add("databases:folder.tables", "Tables", CatalogKind.Table, (m, n) => _LoadRelationsAsync(m, CatalogKind.Table, n)),
					_Add("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadRelationsAsync(m, CatalogKind.View, n)),
					_Add("databases:folder.synonyms", "Synonyms", CatalogKind.Synonym, _LoadSynonymsAsync),
					_Add("databases:folder.sequences", "Sequences", CatalogKind.Sequence, _LoadSequencesAsync),
					_Add("databases:folder.procedures", "Procedures", CatalogKind.Procedure, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Procedure, _Procedures, n)),
					_Add("databases:folder.functions", "Functions", CatalogKind.Function, (m, n) => _LoadRoutinesAsync(m, CatalogKind.Function, _Functions, n)),
					_Add("databases:folder.types", "Types", CatalogKind.UserDefinedType, _LoadTypesAsync),
					_Add("sqlserver:folder.other", "Other Objects", SqlServerKinds.Object, _LoadOtherAsync)];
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
	/// <remarks>The folders take their objects from the lists of the database. A folder that loads again (it has been invalidated,
	///          for example after an object has been dropped) makes the database read its lists again.</remarks>
	private CatalogFolder _Add(string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load)
	{
		CatalogFolder rval = new(Catalog, this, symbol, text, (m, n) =>
		{
			bool again;
			lock(_Lock)
			{
				again = (!_Loaded.Add(m));
			}
			if(again) { Database._ResetLists(); }
			return load(m, n);
		}, contentKind: kind);
		_FoldersByKind[kind] = rval;
		return rval;
	}


	/// <summary>Gets the objects of the schema from the object list of the database.</summary>
	/// <param name="types">Object types.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of the objects.</returns>
	private async Task<List<object?[]>> _GetObjectsAsync(IReadOnlyCollection<string> types, CancellationToken cancellationToken)
	{
		return (await Database._GetObjectsAsync(cancellationToken).ConfigureAwait(false))
			   .Where(m => (SqlServerCatalog._Long(m[0]) == SchemaId) && types.Contains(SqlServerCatalog._String(m[2])?.Trim() ?? string.Empty)).ToList();
	}


	/// <summary>Gets the flags of an object.</summary>
	/// <param name="shipped">Determines if SQL Server ships the object.</param>
	/// <returns>Returns the flags: <see cref="CatalogItemFlag.SYSTEM"/> for objects of system schemas or databases and shipped
	///          objects.</returns>
	private CatalogItemFlag _GetFlags(object? shipped)
	{
		return ((Flags & CatalogItemFlag.SYSTEM) | (SqlServerCatalog._Bool(shipped) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE));
	}


	/// <summary>Loads the tables or views.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="kind">Kind: table or view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables or views.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRelationsAsync(CatalogFolder folder, CatalogKind kind, CancellationToken cancellationToken)
	{
		bool tables = (kind == CatalogKind.Table);
		List<object?[]> rows = await _GetObjectsAsync((tables ? ["U", "ET"] : ["V"]), cancellationToken).ConfigureAwait(false);
		Dictionary<long, object?[]> info = (tables ? (await Database._GetTablesAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(m => (SqlServerCatalog._Long(m[0]) ?? 0)) : []);

		return rows.Select(m =>
		{
			long id = (SqlServerCatalog._Long(m[3]) ?? 0);
			return (ICatalogItem) new SqlServerTableItem(Catalog, folder, this, SqlServerCatalog._String(m[1])!, kind, id, _GetFlags(m[4]), info.GetValueOrDefault(id));
		}).ToList();
	}


	/// <summary>Loads the synonyms.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the synonyms.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSynonymsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _GetObjectsAsync(["SN"], cancellationToken).ConfigureAwait(false);
		Dictionary<long, object?[]> targets = (await Database._GetSynonymsAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(m => (SqlServerCatalog._Long(m[0]) ?? 0));

		return rows.Select(m =>
		{
			long id = (SqlServerCatalog._Long(m[3]) ?? 0);
			object?[]? target = targets.GetValueOrDefault(id);
			return (ICatalogItem) new SqlServerSynonymItem(Catalog, folder, this, SqlServerCatalog._String(m[1])!, id, (SqlServerCatalog._String(target?[1]) ?? string.Empty),
														   SqlServerCatalog._String(target?[2])?.Trim(), _GetFlags(m[4]));
		}).ToList();
	}


	/// <summary>Loads the sequences.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the sequences.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSequencesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		return (await _GetObjectsAsync(["SO"], cancellationToken).ConfigureAwait(false)).Select(m =>
		{
			string name = SqlServerCatalog._String(m[1])!;
			long id = (SqlServerCatalog._Long(m[3]) ?? 0);
			Task<object?[]?> row(CancellationToken n) => _ReadSequenceAsync(id, n);

			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, CatalogKind.Sequence, Database, Name, name, "SO", _GetFlags(m[4]), id)
			{
				_Actions = _SqlServerActions._ForObject,
				_Rename = n => _SqlServerActions._SpRename(Database, SqlServerCatalog._Qualify(Name, name), n),
				_Properties = async n =>
				{
					object?[]? r = await row(n).ConfigureAwait(false);
					if(r is null) { return []; }
					return [new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), r[0]),
							new CatalogProperty("start", "sqlserver:property.start".LookUp("Start"), r[1]),
							new CatalogProperty("increment", "sqlserver:property.increment".LookUp("Increment"), r[2]),
							new CatalogProperty("minimum", "sqlserver:property.minimum".LookUp("Minimum"), r[3]),
							new CatalogProperty("maximum", "sqlserver:property.maximum".LookUp("Maximum"), r[4]),
							new CatalogProperty("cycle", "sqlserver:property.cycle".LookUp("Cycle"), SqlServerCatalog._Bool(r[5])),
							new CatalogProperty("cache", "sqlserver:property.cache".LookUp("Cache"), (SqlServerCatalog._Bool(r[6]) ? (SqlServerCatalog._String(r[7]) ?? "DEFAULT") : "NO CACHE")),
							new CatalogProperty("current", "sqlserver:property.currentvalue".LookUp("Current value"), r[8])];
				},
				_Definition = async n =>
				{
					object?[]? r = await row(n).ConfigureAwait(false);
					if(r is null) { return null; }
					return ("CREATE SEQUENCE " + SqlServerCatalog._Qualify(Name, name) + " AS " + SqlServerCatalog._String(r[0]) + "\n    START WITH " + SqlServerCatalog._String(r[1]) +
							"\n    INCREMENT BY " + SqlServerCatalog._String(r[2]) + "\n    MINVALUE " + SqlServerCatalog._String(r[3]) + "\n    MAXVALUE " + SqlServerCatalog._String(r[4]) +
							"\n    " + (SqlServerCatalog._Bool(r[5]) ? "CYCLE" : "NO CYCLE") + "\n    " +
							(SqlServerCatalog._Bool(r[6]) ? (((SqlServerCatalog._String(r[7]) is string cache) ? ("CACHE " + cache) : "CACHE")) : "NO CACHE") + ";\n");
				}
			};
		}).ToList();
	}


	/// <summary>Reads a sequence.</summary>
	/// <param name="id">Object ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns data type, start, increment, minimum, maximum, cycle, cached, cache size and current value; NULL if the
	///          sequence has not been found.</returns>
	private async Task<object?[]?> _ReadSequenceAsync(long id, CancellationToken cancellationToken)
	{
		return (await Database._QueryAsync("SELECT TYPE_NAME(s.user_type_id) + CASE WHEN TYPE_NAME(s.system_type_id) IN ('decimal', 'numeric') THEN '(' + CAST(s.precision AS varchar(3)) + ')' " +
										   "ELSE '' END, CONVERT(nvarchar(40), s.start_value), CONVERT(nvarchar(40), s.increment), CONVERT(nvarchar(40), s.minimum_value), " +
										   "CONVERT(nvarchar(40), s.maximum_value), s.is_cycling, s.is_cached, s.cache_size, CONVERT(nvarchar(40), s.current_value) " +
										   "FROM sys.sequences s WHERE s.object_id = " + id.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
	}


	/// <summary>Loads the procedures or functions.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="types">Object types.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the procedures or functions.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRoutinesAsync(CatalogFolder folder, CatalogKind kind, string[] types, CancellationToken cancellationToken)
	{
		return (await _GetObjectsAsync(types, cancellationToken).ConfigureAwait(false)).Select(m =>
		{
			long id = (SqlServerCatalog._Long(m[3]) ?? 0);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, kind, Database, Name, SqlServerCatalog._String(m[1])!, (SqlServerCatalog._String(m[2]) ?? "P").Trim(),
														  _GetFlags(m[4]), id)
			{
				_Actions = _SqlServerActions._ForObject,
				_Properties = n => _LoadSignatureAsync(id, (kind == CatalogKind.Function), n)
			};
		}).ToList();
	}


	/// <summary>Loads the signature of a procedure or function.</summary>
	/// <param name="id">Object ID.</param>
	/// <param name="function">Determines if the object is a function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties for the parameters and the return type.</returns>
	private async Task<IReadOnlyList<CatalogProperty>> _LoadSignatureAsync(long id, bool function, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await Database._QueryAsync("SELECT p.name, t.name, SCHEMA_NAME(t.schema_id), t.is_user_defined, p.max_length, p.precision, p.scale, p.is_output, " +
														  "p.has_default_value, p.parameter_id, p.is_readonly FROM sys.all_parameters p JOIN sys.types t ON t.user_type_id = p.user_type_id " +
														  "WHERE p.object_id = " + id.ToString(CultureInfo.InvariantCulture) + " ORDER BY p.parameter_id", cancellationToken).ConfigureAwait(false);
		string? returns = null;
		List<string> parameters = [];
		foreach(object?[] i in rows)
		{
			string type = SqlServerColumnItem._FormatType((SqlServerCatalog._String(i[1]) ?? string.Empty), SqlServerCatalog._String(i[2]), SqlServerCatalog._Bool(i[3]),
														  (SqlServerCatalog._Long(i[4]) ?? 0), (SqlServerCatalog._Long(i[5]) ?? 0), (SqlServerCatalog._Long(i[6]) ?? 0));
			if(SqlServerCatalog._Long(i[9]) == 0) { returns = type; continue; }

			parameters.Add(SqlServerCatalog._String(i[0]) + " " + type + (SqlServerCatalog._Bool(i[10]) ? " READONLY" : string.Empty) +
						   (SqlServerCatalog._Bool(i[8]) ? " = …" : string.Empty) + (SqlServerCatalog._Bool(i[7]) ? " OUTPUT" : string.Empty));
		}

		List<CatalogProperty> rval = [new CatalogProperty("parameters", "sqlserver:property.parameters".LookUp("Parameters"), ((parameters.Count == 0) ? null : string.Join(", ", parameters)))];
		if(function) { rval.Add(new CatalogProperty("returns", "sqlserver:property.returns".LookUp("Returns"), (returns ?? "TABLE"))); }
		return rval;
	}


	/// <summary>Loads the types.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the alias, table and CLR types.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTypesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = (await Database._GetTypesAsync(cancellationToken).ConfigureAwait(false)).Where(m => SqlServerCatalog._Long(m[0]) == SchemaId).ToList();

		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[1])!;
			bool table = SqlServerCatalog._Bool(m[3]), clr = SqlServerCatalog._Bool(m[10]);
			string? baseType = ((table || clr) ? null : SqlServerColumnItem._FormatType((SqlServerCatalog._String(m[4]) ?? string.Empty), null, false, (SqlServerCatalog._Long(m[5]) ?? 0),
																					   (SqlServerCatalog._Long(m[6]) ?? 0), (SqlServerCatalog._Long(m[7]) ?? 0)));
			bool nullable = SqlServerCatalog._Bool(m[8]);
			long? tableId = SqlServerCatalog._Long(m[9]);
			string typeText = (table ? "sqlserver:type.table".LookUp("Table type") : (clr ? "sqlserver:type.clr".LookUp("CLR type") : "sqlserver:type.alias".LookUp("Alias type")));

			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, CatalogKind.UserDefinedType, Database, Name, name, "TYPE", (Flags & CatalogItemFlag.SYSTEM))
			{
				_Actions = _SqlServerActions._ForObject,
				_Rename = (table || clr) ? null : (n => _SqlServerActions._SpRename(Database, SqlServerCatalog._Qualify(Name, name), n, "USERDATATYPE")),
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("type", "databases:property.type".LookUp("Type"), typeText),
																					 new CatalogProperty("basetype", "sqlserver:property.basetype".LookUp("Base type"), baseType),
																					 new CatalogProperty("nullable", "sqlserver:property.nullable".LookUp("Nullable"), (table ? null : nullable))]),
				_Definition = async n =>
				{
					if(clr) { return null; }
					if(!table) { return ("CREATE TYPE " + SqlServerCatalog._Qualify(Name, name) + " FROM " + baseType + (nullable ? " NULL" : " NOT NULL") + ";\n"); }
					if(tableId is null) { return null; }

					List<string> lines = await SqlServerTableItem._GetColumnLinesAsync(Database, tableId.Value, n).ConfigureAwait(false);
					return ("CREATE TYPE " + SqlServerCatalog._Qualify(Name, name) + " AS TABLE\n(\n    " + string.Join(",\n    ", lines) + "\n);\n");
				}
			};
		}).ToList();
	}


	/// <summary>Loads the objects of rare kinds and the XML schema collections.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects, ordered by type and name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadOtherAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<(string Type, ICatalogItem Item)> rval = [];
		foreach(object?[] i in (await Database._GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(m => SqlServerCatalog._Long(m[0]) == SchemaId))
		{
			string type = (SqlServerCatalog._String(i[2]) ?? string.Empty).Trim(), name = SqlServerCatalog._String(i[1])!;
			if(_KnownTypes.Contains(type)) { continue; }

			rval.Add((type, new SqlServerObjectItem(Catalog, folder, SqlServerKinds.Object, Database, Name, name, type, _GetFlags(i[4]), SqlServerCatalog._Long(i[3]))
			{
				_DisplayName = (name + " (" + SqlServerObjectItem._GetTypeText(type) + ")"),
				_Actions = _SqlServerActions._ForObject
			}));
		}
		foreach(object?[] i in (await Database._GetXmlCollectionsAsync(cancellationToken).ConfigureAwait(false)).Where(m => SqlServerCatalog._Long(m[0]) == SchemaId))
		{
			string name = SqlServerCatalog._String(i[1])!;
			rval.Add(("XML", new SqlServerObjectItem(Catalog, folder, SqlServerKinds.Object, Database, Name, name, "XML", (Flags & CatalogItemFlag.SYSTEM), SqlServerCatalog._Long(i[2]))
			{
				_DisplayName = (name + " (" + SqlServerObjectItem._GetTypeText("XML") + ")"),
				_Actions = _SqlServerActions._ForObject,
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("type", "databases:property.type".LookUp("Type"), SqlServerObjectItem._GetTypeText("XML")),
																					 new CatalogProperty("created", "sqlserver:property.created".LookUp("Created"), i[3]),
																					 new CatalogProperty("changed", "sqlserver:property.changed".LookUp("Last changed"), i[4])]),
				_Definition = async n =>
				{
					List<object?[]> rows = await Database._QueryAsync("SELECT CAST(XML_SCHEMA_NAMESPACE(" + SqlServerCatalog._Literal(Name) + ", " + SqlServerCatalog._Literal(name) +
																	  ") AS nvarchar(max))", n).ConfigureAwait(false);
					return ("CREATE XML SCHEMA COLLECTION " + SqlServerCatalog._Qualify(Name, name) + " AS\n" + SqlServerCatalog._Literal(SqlServerCatalog._String(rows.FirstOrDefault()?[0]) ?? string.Empty) +
							";\n");
				}
			}));
		}
		return rval.OrderBy(m => SqlServerObjectItem._GetTypeText(m.Type), StringComparer.Ordinal).ThenBy(m => m.Item.Name, StringComparer.OrdinalIgnoreCase).Select(m => m.Item).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the folders of kinds.</summary>
	/// <param name="kinds">Kinds.</param>
	/// <returns>Returns the folders that the schema has.</returns>
	internal IReadOnlyList<CatalogFolder> _GetFolders(params CatalogKind[] kinds)
	{
		return kinds.Select(m => _FoldersByKind.GetValueOrDefault(m)).OfType<CatalogFolder>().ToList();
	}


	/// <summary>Finds an object of the schema.</summary>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object, NULL if there is none. Names are compared ignoring the case; an exact match is preferred.</returns>
	internal async ValueTask<ICatalogItem?> _FindAsync(string name, CatalogKind kind, CancellationToken cancellationToken)
	{
		if(!_FoldersByKind.TryGetValue(kind, out CatalogFolder? folder)) { return null; }

		List<ICatalogItem> items = (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
								   .Where(m => (m.Kind == kind) && string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
		return (items.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.Ordinal)) ?? items.FirstOrDefault());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}


	/// <summary>Gets the database.</summary>
	public SqlServerDatabaseItem Database
	{
		get;
	}


	/// <summary>Gets the schema ID.</summary>
	public long SchemaId
	{
		get;
	}


	/// <summary>Gets the owner, NULL if unknown.</summary>
	public string? Owner
	{
		get;
	}


	/// <summary>Gets if the schema is <c>sys</c> or <c>INFORMATION_SCHEMA</c>.</summary>
	public bool IsSystemSchema
	{
		get { return (SchemaId is 3 or 4); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Database._Prefix + SqlServerCatalog._Quote(Name)); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		lock(_Lock)
		{
			_Loaded.Clear();
		}
		Database._ResetLists();
		foreach(CatalogFolder i in _Folders) { i.Invalidate(); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _SqlServerActions._ForSchema(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(_Folders);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(SchemaId < 5) { return Task.FromResult<string?>(null); }
		return Task.FromResult<string?>("CREATE SCHEMA " + SqlServerCatalog._Quote(Name) + ((Owner is null) ? string.Empty : (" AUTHORIZATION " + SqlServerCatalog._Quote(Owner))) + ";\n");
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<object?[]> objects = (await Database._GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(m => SqlServerCatalog._Long(m[0]) == SchemaId).ToList();
		string current = await Database._GetDefaultSchemaAsync(cancellationToken).ConfigureAwait(false);
		return [new CatalogProperty("owner", "sqlserver:property.owner".LookUp("Owner"), Owner),
				new CatalogProperty("default", "sqlserver:property.defaultschemaof".LookUp("Default schema of the user"), string.Equals(Name, current, StringComparison.OrdinalIgnoreCase)),
				new CatalogProperty("objects", "sqlserver:property.objects".LookUp("Objects"), objects.Count)];
	}
}
