namespace Robbiblubber.Data.Databases.Remote;

using System.Data;
using System.Text;

using Robbiblubber.Data.Remote;
using Robbiblubber.Localization;



/// <summary>This class represents a table or view of a remote connection in the catalog.</summary>
/// <remarks>Tables have folders for columns, constraints (primary and foreign keys), indexes and the foreign keys of other tables
///          that reference them; views have a folder for columns.</remarks>
public sealed class RemoteTableItem: CatalogItemBase, ITableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of the drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object.</summary>
	private readonly _RemoteObject _Object;

	/// <summary>Determines if qualified names contain the catalog.</summary>
	private readonly bool _QualifyCatalog;

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for views.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Folder of the referencing foreign keys, NULL for views.</summary>
	private readonly CatalogFolder? _ReferencedBy;

	/// <summary>Keys, NULL until they have been read.</summary>
	private _Keys? _KeyInfo = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="o">Object.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	internal RemoteTableItem(RemoteCatalog catalog, ICatalogItem parent, _RemoteObject o, bool qualifyCatalog):
			 base(catalog, parent, o.Name, (o.IsView ? CatalogKind.View : CatalogKind.Table), true, (o.IsSystem ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		_Object = o;
		_QualifyCatalog = qualifyCatalog;
		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(!o.IsView)
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
			_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads foreign keys from rows of <see cref="RemoteMetadata.FOREIGN_KEYS"/> or
	///          <see cref="RemoteMetadata.EXPORTED_KEYS"/>.</summary>
	/// <param name="rows">Rows.</param>
	/// <returns>Returns the foreign keys, ordered by name.</returns>
	private static List<_ForeignKey> _ReadForeignKeys(IEnumerable<DataRow> rows)
	{
		List<_ForeignKey> rval = [];
		List<DataRow> current = [];

		void flush()
		{
			if(current.Count == 0) { return; }

			DataRow f = current[0];
			rval.Add(new(RemoteCatalog._Text(f, "FK_NAME"), RemoteCatalog._Text(f, "FKTABLE_CAT"), RemoteCatalog._Text(f, "FKTABLE_SCHEM"), RemoteCatalog._Text(f, "FKTABLE_NAME") ?? string.Empty,
						 current.Select(m => RemoteCatalog._Text(m, "FKCOLUMN_NAME") ?? string.Empty).ToList(),
						 RemoteCatalog._Text(f, "PKTABLE_CAT"), RemoteCatalog._Text(f, "PKTABLE_SCHEM"), RemoteCatalog._Text(f, "PKTABLE_NAME") ?? string.Empty,
						 current.Select(m => RemoteCatalog._Text(m, "PKCOLUMN_NAME") ?? string.Empty).ToList(),
						 RemoteCatalog._Number(f, "UPDATE_RULE"), RemoteCatalog._Number(f, "DELETE_RULE")));
			current.Clear();
		}

		// rows are ordered by the referenced table and KEY_SEQ; a key starts with KEY_SEQ 1 or with another name
		foreach(DataRow i in rows)
		{
			if((current.Count > 0) && ((RemoteCatalog._Number(i, "KEY_SEQ") == 1) ||
									   !string.Equals(RemoteCatalog._Text(i, "FK_NAME"), RemoteCatalog._Text(current[0], "FK_NAME"), StringComparison.Ordinal) ||
									   !string.Equals(RemoteCatalog._Text(i, "FKTABLE_NAME"), RemoteCatalog._Text(current[0], "FKTABLE_NAME"), StringComparison.Ordinal)))
			{
				flush();
			}
			current.Add(i);
		}
		flush();

		return rval.OrderBy(m => m.Name ?? m.Table, StringComparer.OrdinalIgnoreCase).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a row of a metadata result belongs to the table.</summary>
	/// <remarks>Restrictions are patterns, so rows of other tables can be returned when the name contains <c>_</c> or
	///          <c>%</c>.</remarks>
	/// <param name="row">Row.</param>
	/// <param name="prefix">Prefix of the columns, for example <c>FK</c> for <c>FKTABLE_NAME</c>.</param>
	/// <returns>Returns TRUE if the row belongs to the table, otherwise FALSE.</returns>
	private bool _IsOwn(DataRow row, string prefix = "")
	{
		return (string.Equals(RemoteCatalog._Text(row, prefix + "TABLE_NAME"), _Object.Name, StringComparison.Ordinal) &&
				((_Object.Schema is null) || string.Equals(RemoteCatalog._Text(row, prefix + "TABLE_SCHEM"), _Object.Schema, StringComparison.Ordinal)) &&
				((_Object.Catalog is null) || string.Equals(RemoteCatalog._Text(row, prefix + "TABLE_CAT"), _Object.Catalog, StringComparison.Ordinal)));
	}


	/// <summary>Gets the restrictions for the table.</summary>
	/// <param name="more">Further restrictions.</param>
	/// <returns>Returns the restrictions.</returns>
	private string?[] _Restrictions(params string?[] more)
	{
		return [_Object.Catalog, _Object.Schema, _Object.Name, ..more];
	}


	/// <summary>Gets the primary key and the foreign keys; reads them on first access.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the keys.</returns>
	private async Task<_Keys> _GetKeysAsync(CancellationToken cancellationToken)
	{
		if(_KeyInfo is not null) { return _KeyInfo; }
		if(_Object.IsView) { return (_KeyInfo = new([], null, [])); }

		DataTable pkRows = await Catalog._GetSchemaAsync(RemoteMetadata.PRIMARY_KEYS, _Restrictions(), cancellationToken).ConfigureAwait(false);
		List<DataRow> pk = pkRows.Rows.Cast<DataRow>().Where(m => _IsOwn(m)).OrderBy(m => RemoteCatalog._Number(m, "KEY_SEQ") ?? 0).ToList();

		DataTable fkRows = await Catalog._GetSchemaAsync(RemoteMetadata.FOREIGN_KEYS, _Restrictions(), cancellationToken).ConfigureAwait(false);
		List<_ForeignKey> fks = _ReadForeignKeys(fkRows.Rows.Cast<DataRow>().Where(m => _IsOwn(m, "FK")));

		return (_KeyInfo = new(pk.Select(m => RemoteCatalog._Text(m, "COLUMN_NAME")).OfType<string>().ToList(),
							   pk.Select(m => RemoteCatalog._Text(m, "PK_NAME")).FirstOrDefault(m => m is not null), fks));
	}


	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		DataTable rows = await Catalog._GetSchemaAsync(RemoteMetadata.COLUMNS, _Restrictions((string?) null), cancellationToken).ConfigureAwait(false);
		_Keys keys = await _GetKeysAsync(cancellationToken).ConfigureAwait(false);

		HashSet<string> unique = new(StringComparer.OrdinalIgnoreCase);
		if(_Indexes is not null)
		{
			foreach(RemoteIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<RemoteIndexItem>().Where(m => m.IsUnique && (m.Columns.Count == 1)))
			{
				unique.Add(i.Columns[0]);
			}
		}

		List<ICatalogItem> rval = [];
		foreach(DataRow i in rows.Rows.Cast<DataRow>().Where(m => _IsOwn(m)).OrderBy(m => RemoteCatalog._Number(m, "ORDINAL_POSITION") ?? 0))
		{
			string? name = RemoteCatalog._Text(i, "COLUMN_NAME");
			if(name is null) { continue; }

			CatalogItemFlag flags = CatalogItemFlag.NONE;
			if(keys.PrimaryKey.Contains(name, StringComparer.OrdinalIgnoreCase)) { flags |= CatalogItemFlag.PRIMARY_KEY; }
			if(unique.Contains(name)) { flags |= CatalogItemFlag.UNIQUE; }
			if(RemoteCatalog._Number(i, "NULLABLE") == 0) { flags |= CatalogItemFlag.NOT_NULL; }
			if(string.Equals(RemoteCatalog._Text(i, "IS_AUTOINCREMENT"), "YES", StringComparison.OrdinalIgnoreCase) ||
			   string.Equals(RemoteCatalog._Text(i, "IS_GENERATEDCOLUMN"), "YES", StringComparison.OrdinalIgnoreCase)) { flags |= CatalogItemFlag.GENERATED; }

			string? refTable = null, refColumn = null;
			_ForeignKey? fk = keys.ForeignKeys.FirstOrDefault(m => m.Columns.Contains(name, StringComparer.OrdinalIgnoreCase));
			if(fk is not null)
			{
				flags |= CatalogItemFlag.FOREIGN_KEY;
				refTable = _QualifyReferenced(fk);
				refColumn = fk.ReferencedColumns[fk.Columns.FindIndex(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase))];
			}

			rval.Add(new RemoteColumnItem(Catalog, folder, this, name, (rval.Count + 1), RemoteColumnItem._GetDataType(i, "COLUMN_SIZE", "DECIMAL_DIGITS"),
										  RemoteColumnItem._GetDefault(i), flags, RemoteCatalog._Text(i, "REMARKS"), refTable, refColumn));
		}
		return rval;
	}


	/// <summary>Loads the constraints: primary key and foreign keys.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the constraints.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		_Keys keys = await _GetKeysAsync(cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = [];

		if(keys.PrimaryKey.Count > 0) { rval.Add(new RemoteConstraintItem(Catalog, folder, this, CatalogConstraintType.PRIMARY_KEY, keys.PrimaryKeyName, keys.PrimaryKey, null, [], null, null)); }
		foreach(_ForeignKey i in keys.ForeignKeys)
		{
			rval.Add(new RemoteConstraintItem(Catalog, folder, this, CatalogConstraintType.FOREIGN_KEY, i.Name, i.Columns, _QualifyReferenced(i), i.ReferencedColumns, i.UpdateRule, i.DeleteRule));
		}
		return rval;
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		DataTable rows = await Catalog._GetSchemaAsync(RemoteMetadata.INDEXES, _Restrictions("false"), cancellationToken).ConfigureAwait(false);
		_Keys keys = await _GetKeysAsync(cancellationToken).ConfigureAwait(false);

		return rows.Rows.Cast<DataRow>().Where(m => _IsOwn(m) && (RemoteCatalog._Text(m, "INDEX_NAME") is not null) && (RemoteCatalog._Number(m, "TYPE") != 0))
				   .GroupBy(m => RemoteCatalog._Text(m, "INDEX_NAME")!, StringComparer.OrdinalIgnoreCase)
				   .OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
				   .Select(m =>
				   {
					   List<DataRow> parts = m.OrderBy(n => RemoteCatalog._Number(n, "ORDINAL_POSITION") ?? 0).ToList();
					   List<string> columns = parts.Select(n => RemoteCatalog._Text(n, "COLUMN_NAME")).OfType<string>().ToList();
					   bool unique = (RemoteCatalog._Bool(parts[0], "NON_UNIQUE") == false);
					   bool primary = (unique && (keys.PrimaryKey.Count > 0) && columns.SequenceEqual(keys.PrimaryKey, StringComparer.OrdinalIgnoreCase));

					   return (ICatalogItem) new RemoteIndexItem(Catalog, folder, this, m.Key, unique, primary, columns,
																 parts.Select(n => string.Equals(RemoteCatalog._Text(n, "ASC_OR_DESC"), "D", StringComparison.OrdinalIgnoreCase)).ToList(),
																 RemoteCatalog._Text(parts[0], "FILTER_CONDITION"));
				   })
				   .ToList();
	}


	/// <summary>Loads the foreign keys of other tables that reference the table.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		DataTable rows = await Catalog._GetSchemaAsync(RemoteMetadata.EXPORTED_KEYS, _Restrictions(), cancellationToken).ConfigureAwait(false);

		return _ReadForeignKeys(rows.Rows.Cast<DataRow>().Where(m => _IsOwn(m, "PK")))
			   .Select(m => (ICatalogItem) new RemoteReferenceItem(Catalog, folder, m.Table, Catalog._Qualify((_QualifyCatalog ? m.Catalog : null), m.Schema, m.Table),
																   m.Name, m.Columns, m.ReferencedColumns))
			   .ToList();
	}


	/// <summary>Gets the qualified name of the table a foreign key references.</summary>
	/// <param name="fk">Foreign key.</param>
	/// <returns>Returns the qualified name.</returns>
	private string _QualifyReferenced(_ForeignKey fk)
	{
		return Catalog._Qualify((_QualifyCatalog ? fk.ReferencedCatalog : null), fk.ReferencedSchema, fk.ReferencedTable);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new RemoteCatalog Catalog
	{
		get { return (RemoteCatalog) base.Catalog; }
	}


	/// <summary>Gets the catalog name, NULL if the database has no catalogs.</summary>
	public string? CatalogName
	{
		get { return _Object.Catalog; }
	}


	/// <summary>Gets the schema name, NULL if the database has no schemas.</summary>
	public string? SchemaName
	{
		get { return _Object.Schema; }
	}


	/// <summary>Gets the table type as the host reports it, for example <c>TABLE</c> or <c>VIEW</c>.</summary>
	public string TableType
	{
		get { return _Object.Type; }
	}


	/// <summary>Gets the remarks, NULL if there are none.</summary>
	public string? Remarks
	{
		get { return _Object.Remarks; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify((_QualifyCatalog ? _Object.Catalog : null), _Object.Schema, Name); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return ("SELECT * FROM " + QualifiedName); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_KeyInfo = null;
		_Columns.Invalidate();
		_Constraints?.Invalidate();
		_Indexes?.Invalidate();
		_ReferencedBy?.Invalidate();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		if(_Object.IsView) { return Task.FromResult<IReadOnlyList<ICatalogItem>>([_Columns]); }
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([_Columns, _Constraints!, _Indexes!, _ReferencedBy!]);
	}


	/// <inheritdoc/>
	/// <remarks>For tables, a <c>CREATE TABLE</c> statement built from the metadata, followed by the indexes; for views, the
	///          columns as comments, because the metadata does not contain the query.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<RemoteColumnItem> cols = (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<RemoteColumnItem>().ToList();
		ISqlLanguage lang = Catalog._Language;
		StringBuilder rval = new();

		if(_Object.IsView)
		{
			rval.Append("-- ").Append("remote:definition.view".LookUp("View $NAME. The host does not report its query.", ("NAME", QualifiedName))).Append('\n');
			foreach(RemoteColumnItem i in cols) { rval.Append("--   ").Append(lang.QuoteIdentifier(i.Name)).Append(' ').Append(i.DataType).Append('\n'); }
			return rval.ToString();
		}

		List<string> lines = cols.Select(m => "    " + lang.QuoteIdentifier(m.Name) + " " + m.DataType + (m.Flags.HasFlag(CatalogItemFlag.NOT_NULL) ? " NOT NULL" : string.Empty) +
											   ((m.Default is null) ? string.Empty : (" DEFAULT " + m.Default))).ToList();
		foreach(RemoteConstraintItem i in (await _Constraints!.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<RemoteConstraintItem>())
		{
			lines.Add("    " + i._GetDefinition());
		}
		rval.Append("CREATE TABLE ").Append(QualifiedName).Append("\n(\n").Append(string.Join(",\n", lines)).Append("\n);\n");

		foreach(RemoteIndexItem i in (await _Indexes!.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<RemoteIndexItem>())
		{
			if(i.IsPrimaryKey) { continue; }
			rval.Append(i._GetDefinition()).Append('\n');
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), _Object.Type),
									  new("columns", "databases:property.columns".LookUp("Columns"), cols.Count)];

		if(_Object.Remarks is not null) { rval.Add(new("remarks", "remote:property.remarks".LookUp("Remarks"), _Object.Remarks)); }
		return rval;
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		if(_Object.IsView) { return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP VIEW " + m.QualifiedName)]; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => "DROP TABLE " + m.QualifiedName),
				new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM),
									 m => "DELETE FROM " + m.QualifiedName)];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsUpdatable
	{
		get { return (!_Object.IsView); }
	}


	/// <inheritdoc/>
	/// <remarks>NULL until the keys have been read, for example with the columns.</remarks>
	public bool? HasForeignKeys
	{
		get
		{
			if(_Object.IsView) { return false; }
			return ((_KeyInfo is null) ? null : (_KeyInfo.ForeignKeys.Count > 0));
		}
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>The primary key; without one, the first unique index whose columns are all not null.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> pk = (await _GetKeysAsync(cancellationToken).ConfigureAwait(false)).PrimaryKey;
		if(pk.Count > 0) { return pk; }
		if(_Indexes is null) { return []; }

		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		foreach(RemoteIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<RemoteIndexItem>())
		{
			if((!i.IsUnique) || (i.Columns.Count == 0)) { continue; }
			if(i.Columns.All(m => cols.Any(n => string.Equals(n.Name, m, StringComparison.OrdinalIgnoreCase) && n.Flags.HasFlag(CatalogItemFlag.NOT_NULL)))) { return i.Columns; }
		}
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ForeignKey                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This record describes a foreign key.</summary>
	/// <param name="Name">Name, NULL if the database does not report one.</param>
	/// <param name="Catalog">Catalog of the referencing table.</param>
	/// <param name="Schema">Schema of the referencing table.</param>
	/// <param name="Table">Referencing table.</param>
	/// <param name="Columns">Referencing columns.</param>
	/// <param name="ReferencedCatalog">Catalog of the referenced table.</param>
	/// <param name="ReferencedSchema">Schema of the referenced table.</param>
	/// <param name="ReferencedTable">Referenced table.</param>
	/// <param name="ReferencedColumns">Referenced columns.</param>
	/// <param name="UpdateRule">Rule on update (<c>java.sql.DatabaseMetaData.importedKey…</c>), NULL if not known.</param>
	/// <param name="DeleteRule">Rule on delete, NULL if not known.</param>
	private sealed record _ForeignKey(string? Name, string? Catalog, string? Schema, string Table, List<string> Columns, string? ReferencedCatalog,
									  string? ReferencedSchema, string ReferencedTable, List<string> ReferencedColumns, long? UpdateRule, long? DeleteRule);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Keys                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This record holds the keys of a table.</summary>
	/// <param name="PrimaryKey">Columns of the primary key, empty if there is none.</param>
	/// <param name="PrimaryKeyName">Name of the primary key, NULL if not known.</param>
	/// <param name="ForeignKeys">Foreign keys.</param>
	private sealed record _Keys(IReadOnlyList<string> PrimaryKey, string? PrimaryKeyName, List<_ForeignKey> ForeignKeys);
}
