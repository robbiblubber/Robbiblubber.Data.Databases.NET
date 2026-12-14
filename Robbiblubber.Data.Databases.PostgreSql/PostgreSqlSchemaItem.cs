namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;



/// <summary>This class represents a schema of a PostgreSQL database in the catalog.</summary>
/// <remarks><para>A schema has folders for tables, views, materialized views, foreign tables, sequences, functions, trigger
///          functions, procedures, aggregates, types, domains, collations, operators and text search objects. Objects that belong
///          to an extension are not shown.</para>
///          <para>The schemas <c>pg_catalog</c> and <c>information_schema</c> and their objects have the flag
///          <see cref="CatalogItemFlag.SYSTEM"/>. The current schema of the catalog connection has the flag
///          <see cref="CatalogItemFlag.CURRENT"/>; its objects do not.</para></remarks>
public sealed class PostgreSqlSchemaItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folders in display order.</summary>
	private readonly IReadOnlyList<CatalogFolder> _Folders;

	/// <summary>Folders by the kind of their items.</summary>
	private readonly Dictionary<CatalogKind, CatalogFolder> _FoldersByKind = new();


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="name">Name.</param>
	/// <param name="flags">Flags.</param>
	internal PostgreSqlSchemaItem(PostgreSqlCatalog catalog, ICatalogItem parent, long oid, string name, CatalogItemFlag flags): base(catalog, parent, name, CatalogKind.Schema, true, flags)
	{
		Oid = oid;

		List<CatalogFolder> folders = [_Add("databases:folder.tables", "Tables", CatalogKind.Table, (m, n) => _LoadRelationsAsync(m, "'r', 'p'", n)),
									   _Add("databases:folder.views", "Views", CatalogKind.View, (m, n) => _LoadRelationsAsync(m, "'v'", n)),
									   _Add("databases:folder.mviews", "Materialized Views", CatalogKind.MaterializedView, (m, n) => _LoadRelationsAsync(m, "'m'", n)),
									   _Add("postgresql:folder.foreigntables", "Foreign Tables", PostgreSqlKinds.ForeignTable, (m, n) => _LoadRelationsAsync(m, "'f'", n)),
									   _Add("databases:folder.sequences", "Sequences", CatalogKind.Sequence,
											(m, n) => _PostgreSqlObjects._LoadSequencesAsync(catalog, m, Oid, Name, _ObjectFlags, n))];
		foreach((string Symbol, string Text, CatalogKind Kind) i in new[] { ("databases:folder.functions", "Functions", CatalogKind.Function),
																			 ("postgresql:folder.triggerfunctions", "Trigger Functions", PostgreSqlKinds.TriggerFunction),
																			 ("databases:folder.procedures", "Procedures", CatalogKind.Procedure),
																			 ("postgresql:folder.aggregates", "Aggregates", PostgreSqlKinds.Aggregate) })
		{
			CatalogKind kind = i.Kind;
			folders.Add(_Add(i.Symbol, i.Text, kind, (m, n) => _PostgreSqlObjects._LoadRoutinesAsync(catalog, m, Oid, Name, kind, _ObjectFlags, n)));
		}
		folders.Add(_Add("databases:folder.types", "Types", CatalogKind.UserDefinedType, (m, n) => _PostgreSqlObjects._LoadTypesAsync(catalog, m, Oid, Name, _ObjectFlags, n)));
		folders.Add(_Add("postgresql:folder.domains", "Domains", PostgreSqlKinds.Domain, (m, n) => _PostgreSqlObjects._LoadDomainsAsync(catalog, m, Oid, Name, _ObjectFlags, n)));
		folders.Add(_Add("postgresql:folder.collations", "Collations", PostgreSqlKinds.Collation, (m, n) => _PostgreSqlObjects._LoadCollationsAsync(catalog, m, Oid, Name, _ObjectFlags, n)));
		folders.Add(_Add("postgresql:folder.operators", "Operators", PostgreSqlKinds.Operator, (m, n) => _PostgreSqlObjects._LoadOperatorsAsync(catalog, m, Oid, Name, _ObjectFlags, n)));

		List<ICatalogItem> tsFolders = new();
		CatalogFolder textSearch = new(catalog, this, "postgresql:folder.textsearch", "Text Search", (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(tsFolders));
		foreach((string Symbol, string Text, CatalogKind Kind) i in new[] { ("postgresql:folder.tsconfigs", "Configurations", PostgreSqlKinds.TextSearchConfiguration),
																			 ("postgresql:folder.tsdictionaries", "Dictionaries", PostgreSqlKinds.TextSearchDictionary),
																			 ("postgresql:folder.tsparsers", "Parsers", PostgreSqlKinds.TextSearchParser),
																			 ("postgresql:folder.tstemplates", "Templates", PostgreSqlKinds.TextSearchTemplate) })
		{
			CatalogKind kind = i.Kind;
			CatalogFolder folder = new(catalog, textSearch, i.Symbol, i.Text, (m, n) => _PostgreSqlObjects._LoadTextSearchAsync(catalog, m, Oid, Name, kind, _ObjectFlags, n), contentKind: kind);
			_FoldersByKind[kind] = folder;
			tsFolders.Add(folder);
		}
		folders.Add(textSearch);

		_Folders = folders;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the flags that the objects of the schema take over from it: all flags of the schema except
	///          <see cref="CatalogItemFlag.CURRENT"/>, which marks only the schema itself.</summary>
	private CatalogItemFlag _ObjectFlags
	{
		get { return (Flags & ~CatalogItemFlag.CURRENT); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if items of a kind are in the folders of a schema.</summary>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE if items of the kind are in the folders of a schema, otherwise returns FALSE.</returns>
	internal static bool _IsSchemaKind(CatalogKind kind)
	{
		return (kind == CatalogKind.Table) || (kind == CatalogKind.View) || (kind == CatalogKind.MaterializedView) || (kind == PostgreSqlKinds.ForeignTable) ||
			   (kind == CatalogKind.Sequence) || (kind == CatalogKind.Function) || (kind == PostgreSqlKinds.TriggerFunction) || (kind == CatalogKind.Procedure) ||
			   (kind == PostgreSqlKinds.Aggregate) || (kind == CatalogKind.UserDefinedType) || (kind == PostgreSqlKinds.Domain) || (kind == PostgreSqlKinds.Collation) ||
			   (kind == PostgreSqlKinds.Operator) || (kind == PostgreSqlKinds.TextSearchConfiguration) || (kind == PostgreSqlKinds.TextSearchDictionary) ||
			   (kind == PostgreSqlKinds.TextSearchParser) || (kind == PostgreSqlKinds.TextSearchTemplate);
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
	private CatalogFolder _Add(string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load)
	{
		CatalogFolder rval = new(Catalog, this, symbol, text, load, contentKind: kind);
		_FoldersByKind[kind] = rval;
		return rval;
	}


	/// <summary>Loads relations of the schema.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="kinds">Relation kinds of <c>pg_class</c> as SQL list, for example <c>'r', 'p'</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the relations.</returns>
	/// <remarks>Partitions are not loaded; they are shown in the folder of their partitioned table.</remarks>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRelationsAsync(CatalogFolder folder, string kinds, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.oid::bigint, c.relname::text, c.relkind::text, " +
														 "EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conrelid = c.oid AND k.contype = 'f') " +
														 "FROM pg_class c WHERE c.relnamespace = @o::oid AND c.relkind IN (" + kinds + ") AND NOT c.relispartition " +
														 "AND " + _PostgreSqlObjects._NotInExtension("pg_class", "c") + " ORDER BY c.relname",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new PostgreSqlTableItem(catalog, folder, PostgreSqlCatalog._Long(m[0]), Name, PostgreSqlCatalog._String(m[1])!,
																	   PostgreSqlCatalog._String(m[2])!, PostgreSqlCatalog._Bool(m[3]), _ObjectFlags)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds an object of the schema in the folder for its kind.</summary>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	/// <remarks>Partitions are found in the partitions folders of their partitioned tables.</remarks>
	internal async ValueTask<ICatalogItem?> _FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken)
	{
		if(!_FoldersByKind.TryGetValue(kind, out CatalogFolder? folder)) { return null; }

		IReadOnlyList<ICatalogItem> items = await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false);
		ICatalogItem? rval = items.FirstOrDefault(m => (m.Kind == kind) && string.Equals(m.QualifiedName, qualifiedName, StringComparison.Ordinal));
		if((rval is not null) || (kind != CatalogKind.Table)) { return rval; }

		List<object?[]> chain = await ((PostgreSqlCatalog) Catalog)._QueryAsync("WITH RECURSIVE a(oid, depth) AS (SELECT c.oid, 0 FROM pg_class c " +
																				"WHERE c.oid = to_regclass(@n) AND c.relispartition AND c.relnamespace = @o::oid " +
																				"UNION ALL SELECT i.inhparent, a.depth + 1 FROM a JOIN pg_inherits i ON i.inhrelid = a.oid) " +
																				"SELECT oid::bigint FROM a ORDER BY depth DESC", cancellationToken,
																				("n", qualifiedName), ("o", Oid)).ConfigureAwait(false);
		foreach(object?[] i in chain)
		{
			long oid = PostgreSqlCatalog._Long(i[0]);
			PostgreSqlTableItem? table = items.OfType<PostgreSqlTableItem>().FirstOrDefault(m => m.Oid == oid);
			if(table is null) { return null; }
			if(string.Equals(table.QualifiedName, qualifiedName, StringComparison.Ordinal)) { return table; }
			if(table._PartitionFolder is not CatalogFolder partitions) { return null; }
			items = await partitions.GetChildrenAsync(cancellationToken).ConfigureAwait(false);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return PostgreSqlCatalog._Quote(Name); }
	}


	/// <inheritdoc/>
	/// <remarks>The folders are invalidated as well, so their objects are loaded again.</remarks>
	public override void Invalidate()
	{
		base.Invalidate();

		foreach(CatalogFolder i in _Folders) { i.Invalidate(); }
		foreach(CatalogFolder i in _FoldersByKind.Values) { i.Invalidate(); }
	}


	/// <inheritdoc/>
	/// <remarks>Schemas are dropped ("Drop" if they are empty, "Drop Cascade" with their objects); system schemas have no
	///          actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return _PostgreSqlActions._Drop("DROP SCHEMA " + QualifiedName, _PostgreSqlActions._Objects("pg_namespace", Oid));
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(_Folders);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		object?[]? row = (await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT pg_get_userbyid(n.nspowner)::text, obj_description(n.oid, 'pg_namespace') FROM pg_namespace n " +
																		  "WHERE n.oid = @o::oid", cancellationToken, ("o", Oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		StringBuilder rval = new StringBuilder("CREATE SCHEMA ").Append((Name == "public") ? "IF NOT EXISTS " : string.Empty).Append(QualifiedName)
							 .Append(" AUTHORIZATION ").Append(PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(row[0]) ?? "CURRENT_USER")).Append(";\n");
		return rval.Append(_PostgreSqlObjects._Comment("SCHEMA", QualifiedName, PostgreSqlCatalog._String(row[1]))).ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		object?[]? row = (await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT pg_get_userbyid(n.nspowner)::text, obj_description(n.oid, 'pg_namespace'), " +
																		  "n.nspname = ANY (current_schemas(false)) FROM pg_namespace n WHERE n.oid = @o::oid",
																		  cancellationToken, ("o", Oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return []; }

		return [_PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(row[0])),
				_PostgreSqlObjects._Property("onsearchpath", "On search path", PostgreSqlCatalog._Bool(row[2])),
				_PostgreSqlObjects._Property("comment", "Comment", PostgreSqlCatalog._String(row[1]))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>System schemas cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER SCHEMA " + QualifiedName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
