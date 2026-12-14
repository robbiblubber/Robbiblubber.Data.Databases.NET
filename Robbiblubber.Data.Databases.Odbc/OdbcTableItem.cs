namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class implements a table or view of an ODBC catalog.</summary>
/// <remarks><para>Columns come from the catalog function <c>SQLColumns</c>, indexes of tables from <c>SQLStatistics</c>.
///          <c>SQLPrimaryKeys</c> is not available without calling the driver directly, and the key information of results
///          (<see cref="CommandBehavior.KeyInfo"/>) crashes some drivers; so the primary key is the unique index with the
///          usual name of a primary key (<see cref="_IsPrimaryKeyName"/>). Without one, the columns of a unique index whose
///          columns are NOT NULL identify the rows (<see cref="GetKeyColumnsAsync"/>).</para>
///          <para>The definition is built from the columns and the key; it shows the structure, not the exact DDL of the
///          DBMS.</para></remarks>
public sealed class OdbcTableItem: CatalogItemBase, ITableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of dropping.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object as reported by the driver.</summary>
	private readonly _OdbcObject _Object;

	/// <summary>Determines if names are qualified with the catalog.</summary>
	private readonly bool _QualifyCatalog;

	/// <summary>Columns folder.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Indexes folder, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Columns of the primary key, NULL if they have not been read.</summary>
	private IReadOnlyList<string>? _PrimaryKey = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="o">Object as reported by the driver.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	internal OdbcTableItem(OdbcCatalog catalog, ICatalogItem parent, _OdbcObject o, bool qualifyCatalog):
		base(catalog, parent, o.Name, (o.IsView ? CatalogKind.View : CatalogKind.Table), true, (o.IsSystem ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		_Object = o;
		_QualifyCatalog = qualifyCatalog;
		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(!o.IsView) { _Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if the name of a unique index is the name of a primary key.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE for <c>PRIMARY</c> (MySQL, MariaDB), <c>…_pkey</c> (PostgreSQL) and <c>PK_…</c> (SQL Server,
	///          Access and many naming conventions).</returns>
	internal static bool _IsPrimaryKeyName(string name)
	{
		return (string.Equals(name, "PRIMARY", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "PrimaryKey", StringComparison.OrdinalIgnoreCase) ||
				name.EndsWith("_pkey", StringComparison.OrdinalIgnoreCase) || name.StartsWith("PK_", StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Reads the columns of the primary key.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns, empty if the driver does not report a key.</returns>
	private async Task<IReadOnlyList<string>> _GetPrimaryKeyAsync(CancellationToken cancellationToken)
	{
		if(_PrimaryKey is not null) { return _PrimaryKey; }
		if(_Indexes is null) { return (_PrimaryKey = []); }

		OdbcIndexItem? pk = (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OdbcIndexItem>()
							.FirstOrDefault(m => m.IsUnique && (m.Columns.Count > 0) && _IsPrimaryKeyName(m.Name));
		return (_PrimaryKey = (pk?.Columns ?? []));
	}


	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in the order of the table.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		DataTable rows = await Catalog._GetSchemaAsync("Columns", [_Object.Catalog, _Object.Schema, _Object.Name, null], cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> pk = await _GetPrimaryKeyAsync(cancellationToken).ConfigureAwait(false);
		HashSet<string> unique = [];
		if(_Indexes is not null)
		{
			foreach(OdbcIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OdbcIndexItem>().Where(m => m.IsUnique && (m.Columns.Count == 1)))
			{
				unique.Add(i.Columns[0]);
			}
		}

		List<ICatalogItem> rval = [];
		foreach(DataRow i in rows.Rows.Cast<DataRow>().OrderBy(m => OdbcCatalog._Number(m, "ORDINAL_POSITION") ?? 0))
		{
			string? name = OdbcCatalog._Text(i, "COLUMN_NAME");
			if(name is null) { continue; }

			CatalogItemFlag flags = CatalogItemFlag.NONE;
			if(pk.Contains(name, StringComparer.OrdinalIgnoreCase)) { flags |= CatalogItemFlag.PRIMARY_KEY; }
			if(unique.Contains(name)) { flags |= CatalogItemFlag.UNIQUE; }
			if(OdbcCatalog._Number(i, "NULLABLE") == 0) { flags |= CatalogItemFlag.NOT_NULL; }

			rval.Add(new OdbcColumnItem(Catalog, folder, this, name, (rval.Count + 1), OdbcColumnItem._GetDataType(i), OdbcColumnItem._GetDefault(i), flags,
										OdbcCatalog._Text(i, "REMARKS")));
		}
		return rval;
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes, ordered by name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		DataTable rows = await Catalog._GetSchemaAsync("Indexes", [_Object.Catalog, _Object.Schema, _Object.Name, null], cancellationToken).ConfigureAwait(false);

		return rows.Rows.Cast<DataRow>().Where(m => (OdbcCatalog._Text(m, "INDEX_NAME") is not null) && (OdbcCatalog._Number(m, "TYPE") != 0))
				   .GroupBy(m => OdbcCatalog._Text(m, "INDEX_NAME")!, StringComparer.OrdinalIgnoreCase)
				   .OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
				   .Select(m => (ICatalogItem) new OdbcIndexItem(Catalog, folder, this, m.Key, (OdbcCatalog._Number(m.First(), "NON_UNIQUE") == 0),
																 m.OrderBy(n => OdbcCatalog._Number(n, "ORDINAL_POSITION") ?? 0)
																  .Select(n => OdbcCatalog._Text(n, "COLUMN_NAME")).OfType<string>().ToList()))
				   .ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OdbcCatalog Catalog
	{
		get { return (OdbcCatalog) base.Catalog; }
	}


	/// <summary>Gets the name of the ODBC catalog, NULL if the driver reports none.</summary>
	public string? CatalogName
	{
		get { return _Object.Catalog; }
	}


	/// <summary>Gets the name of the schema, NULL if the driver reports none.</summary>
	public string? SchemaName
	{
		get { return _Object.Schema; }
	}


	/// <summary>Gets the type as the driver reports it, for example <c>TABLE</c> or <c>VIEW</c>.</summary>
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
		_PrimaryKey = null;
		_Columns.Invalidate();
		_Indexes?.Invalidate();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>((_Indexes is null) ? [_Columns] : [_Columns, _Indexes]);
	}


	/// <inheritdoc/>
	/// <remarks>Built from the columns and the primary key: <c>CREATE TABLE</c> for tables, a comment with the columns for
	///          views.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<OdbcColumnItem> cols = (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OdbcColumnItem>().ToList();
		ISqlLanguage lang = Catalog._Language;
		StringBuilder rval = new();

		if(_Object.IsView)
		{
			rval.Append("-- ").Append("odbc:definition.view".LookUp("View $NAME. The driver does not report its query.", ("NAME", QualifiedName))).Append('\n');
			foreach(OdbcColumnItem i in cols) { rval.Append("--   ").Append(lang.QuoteIdentifier(i.Name)).Append(' ').Append(i.DataType).Append('\n'); }
			return rval.ToString();
		}

		IReadOnlyList<string> pk = await _GetPrimaryKeyAsync(cancellationToken).ConfigureAwait(false);
		List<string> lines = cols.Select(m => "    " + lang.QuoteIdentifier(m.Name) + " " + m.DataType + (m.Flags.HasFlag(CatalogItemFlag.NOT_NULL) ? " NOT NULL" : string.Empty) +
											   ((m.Default is null) ? string.Empty : (" DEFAULT " + m.Default))).ToList();
		if(pk.Count > 0) { lines.Add("    PRIMARY KEY (" + string.Join(", ", pk.Select(lang.QuoteIdentifier)) + ")"); }

		rval.Append("CREATE TABLE ").Append(QualifiedName).Append("\n(\n").Append(string.Join(",\n", lines)).Append("\n);\n");
		if(_Indexes is not null)
		{
			foreach(OdbcIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OdbcIndexItem>())
			{
				if(i.Columns.SequenceEqual(pk, StringComparer.OrdinalIgnoreCase) && i.IsUnique) { continue; }
				rval.Append(i._GetDefinition()).Append('\n');
			}
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), _Object.Type),
									  new("columns", "databases:property.columns".LookUp("Columns"), cols.Count)];
		if(_Object.Remarks is not null) { rval.Add(new("remarks", "odbc:property.remarks".LookUp("Remarks"), _Object.Remarks)); }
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
	/// <remarks>Tables are updatable; whether a view is, the driver does not say.</remarks>
	public bool IsUpdatable
	{
		get { return (!_Object.IsView); }
	}


	/// <inheritdoc/>
	/// <remarks>ODBC reports foreign keys only with <c>SQLForeignKeys</c>, which is not used, so they are unknown.</remarks>
	public bool? HasForeignKeys
	{
		get { return null; }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>The primary key, otherwise the columns of a unique index whose columns are all NOT NULL.</remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> pk = await _GetPrimaryKeyAsync(cancellationToken).ConfigureAwait(false);
		if(pk.Count > 0) { return pk; }
		if(_Indexes is null) { return []; }

		IReadOnlyList<IColumnItem> cols = await GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		foreach(OdbcIndexItem i in (await _Indexes.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<OdbcIndexItem>())
		{
			if((!i.IsUnique) || (i.Columns.Count == 0)) { continue; }
			if(i.Columns.All(m => cols.Any(n => string.Equals(n.Name, m, StringComparison.OrdinalIgnoreCase) && n.Flags.HasFlag(CatalogItemFlag.NOT_NULL)))) { return i.Columns; }
		}
		return [];
	}
}
