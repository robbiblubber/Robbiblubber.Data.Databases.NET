namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Data.Common;
using System.Globalization;



/// <summary>This class implements the catalog of an ODBC connection.</summary>
/// <remarks><para>The objects are read with the catalog functions of ODBC (<see cref="DbConnection.GetSchema(string, string?[])"/>:
///          <c>Tables</c>, <c>Views</c>, <c>Columns</c>, <c>Indexes</c>, <c>Procedures</c>), so the catalog works with every
///          driver that implements them. The root item is the server (<see cref="OdbcServerItem"/>); below it follow the
///          catalogs as databases, if the driver reports more than one, then the schemas, if the driver reports any, and the
///          folders of the objects.</para>
///          <para>Names are qualified with the parts the driver reports: the catalog only if there are several, the schema if there
///          is one. Primary keys are read with the key information of the driver (<see cref="CommandBehavior.KeyInfo"/>);
///          foreign keys are not known.</para></remarks>
public class OdbcCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of catalogs and schemas of the system, compared case-insensitively.</summary>
	private static readonly HashSet<string> _SYSTEM_CONTAINERS = new(["information_schema", "performance_schema", "mysql", "sys", "pg_catalog", "pg_toast",
																	  "INFORMATION_SCHEMA", "sqlite_temp_master"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for <see cref="_Objects"/>.</summary>
	private readonly SemaphoreSlim _ObjectsLock = new(1, 1);

	/// <summary>Tables and views, NULL if they have not been read.</summary>
	private IReadOnlyList<_OdbcObject>? _Objects = null;

	/// <summary>Catalogs as the driver lists them (<c>SQL_ALL_CATALOGS</c>), empty if it does not.</summary>
	private IReadOnlyList<string> _CatalogNames = [];

	/// <summary>Schemas as the driver lists them (<c>SQL_ALL_SCHEMAS</c>) with their catalog, empty if it does not.</summary>
	private IReadOnlyList<(string? Catalog, string Schema)> _SchemaNames = [];

	/// <summary>Tables and views of catalogs or schemas that were read one by one, by catalog or by catalog and schema.</summary>
	private readonly Dictionary<string, IReadOnlyList<_OdbcObject>> _CatalogObjects = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public OdbcCatalog(OdbcProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a text value of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column name, compared case-insensitively.</param>
	/// <returns>Returns the value, NULL if the column is missing or the value is NULL or empty.</returns>
	internal static string? _Text(DataRow row, string column)
	{
		int n = _Column(row.Table, column);
		if((n < 0) || row.IsNull(n)) { return null; }

		string? rval = Convert.ToString(row[n], CultureInfo.InvariantCulture);
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}


	/// <summary>Gets a number of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column name, compared case-insensitively.</param>
	/// <returns>Returns the value, NULL if the column is missing or the value is NULL or no number.</returns>
	internal static long? _Number(DataRow row, string column)
	{
		int n = _Column(row.Table, column);
		if((n < 0) || row.IsNull(n)) { return null; }

		try
		{
			return Convert.ToInt64(row[n], CultureInfo.InvariantCulture);
		}
		catch(Exception ex) when (ex is FormatException or InvalidCastException or OverflowException) { return null; }
	}


	/// <summary>Gets if a catalog or schema belongs to the system.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE for system catalogs and schemas, otherwise returns FALSE.</returns>
	internal static bool _IsSystem(string? name)
	{
		return ((name is not null) && (_SYSTEM_CONTAINERS.Contains(name) || name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase) ||
									   name.StartsWith("pg_temp", StringComparison.OrdinalIgnoreCase)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds a column of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="column">Column name, compared case-insensitively; drivers differ in case.</param>
	/// <returns>Returns the index, -1 if the column is missing.</returns>
	private static int _Column(DataTable table, string column)
	{
		for(int i = 0; i < table.Columns.Count; i++)
		{
			if(string.Equals(table.Columns[i].ColumnName, column, StringComparison.OrdinalIgnoreCase)) { return i; }
		}
		return -1;
	}


	/// <summary>Reads the catalogs the driver lists (<c>SQLTables</c> with <c>SQL_ALL_CATALOGS</c>).</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns the names, empty if the driver does not list them.</returns>
	private static IReadOnlyList<string> _ReadCatalogNames(DbConnection connection)
	{
		try
		{
			DataTable table = connection.GetSchema("Tables", ["%", string.Empty, string.Empty]);
			return table.Rows.Cast<DataRow>().Where(m => _Text(m, "TABLE_NAME") is null).Select(m => _Text(m, "TABLE_CAT")).OfType<string>()
						.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}
		catch(Exception ex) when (ex is DbException or ArgumentException or InvalidOperationException or NotSupportedException) { return []; }
	}


	/// <summary>Reads the schemas the driver lists (<c>SQLTables</c> with <c>SQL_ALL_SCHEMAS</c>).</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns the schemas with their catalog, empty if the driver does not list them.</returns>
	private static IReadOnlyList<(string? Catalog, string Schema)> _ReadSchemaNames(DbConnection connection)
	{
		try
		{
			DataTable table = connection.GetSchema("Tables", [string.Empty, "%", string.Empty]);
			return table.Rows.Cast<DataRow>().Where(m => (_Text(m, "TABLE_NAME") is null) && (_Text(m, "TABLE_SCHEM") is not null))
						.Select(m => (_Text(m, "TABLE_CAT"), _Text(m, "TABLE_SCHEM")!)).Distinct().ToList();
		}
		catch(Exception ex) when (ex is DbException or ArgumentException or InvalidOperationException or NotSupportedException) { return []; }
	}


	/// <summary>Sorts objects by catalog, schema and name.</summary>
	/// <param name="objects">Objects.</param>
	/// <returns>Returns the sorted objects.</returns>
	private static IReadOnlyList<_OdbcObject> _Sort(IEnumerable<_OdbcObject> objects)
	{
		StringComparer c = StringComparer.OrdinalIgnoreCase;
		return objects.OrderBy(o => o.Catalog ?? string.Empty, c).ThenBy(o => o.Schema ?? string.Empty, c).ThenBy(o => o.Name, c).ToList();
	}


	/// <summary>Reads objects from a collection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="collection">Collection: <c>Tables</c> or <c>Views</c>.</param>
	/// <param name="view">Determines if the objects are views.</param>
	/// <param name="target">Target list.</param>
	/// <param name="restrictions">Restrictions (catalog, schema, name), NULL for none.</param>
	/// <param name="catalog">Catalog the rows must belong to, NULL for all; some drivers ignore the catalog restriction.</param>
	/// <param name="schema">Schema the rows must belong to, NULL for all.</param>
	private static void _ReadObjects(DbConnection connection, string collection, bool view, Dictionary<(string?, string?, string), _OdbcObject> target,
									 string?[]? restrictions = null, string? catalog = null, string? schema = null)
	{
		DataTable table;
		try
		{
			table = ((restrictions is null) ? connection.GetSchema(collection) : connection.GetSchema(collection, restrictions));
		}
		catch(Exception ex) when (ex is DbException or ArgumentException or InvalidOperationException or NotSupportedException) { return; }

		foreach(DataRow i in table.Rows)
		{
			string? name = _Text(i, "TABLE_NAME");
			if(name is null) { continue; }
			if((catalog is not null) && !string.Equals(_Text(i, "TABLE_CAT"), catalog, StringComparison.OrdinalIgnoreCase)) { continue; }
			if((schema is not null) && !string.Equals(_Text(i, "TABLE_SCHEM"), schema, StringComparison.OrdinalIgnoreCase)) { continue; }

			string type = (_Text(i, "TABLE_TYPE") ?? (view ? "VIEW" : "TABLE")).ToUpperInvariant();
			bool isView = (view || type.Contains("VIEW", StringComparison.Ordinal));
			string? remarks = _Text(i, "REMARKS");
			if(string.Equals(remarks, type, StringComparison.OrdinalIgnoreCase)) { remarks = null; }
			_OdbcObject o = new(_Text(i, "TABLE_CAT"), _Text(i, "TABLE_SCHEM"), name, type, isView, (type.StartsWith("SYSTEM", StringComparison.Ordinal)), remarks);

			(string?, string?, string) key = (o.Catalog, o.Schema, o.Name);
			if((!target.ContainsKey(key)) || isView) { target[key] = o; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the language of the connection.</summary>
	internal ISqlLanguage _Language
	{
		get { return Provider.Language; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a collection of the catalog functions.</summary>
	/// <param name="collection">Collection.</param>
	/// <param name="restrictions">Restrictions; the driver must support as many as given.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows; an empty table if the driver does not support the collection.</returns>
	internal Task<DataTable> _GetSchemaAsync(string collection, string?[] restrictions, CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) =>
		{
			try
			{
				return Task.FromResult(m.GetSchema(collection, restrictions));
			}
			catch(Exception ex) when (ex is DbException or ArgumentException or InvalidOperationException or NotSupportedException)
			{
				return Task.FromResult(new DataTable(collection));
			}
		}, cancellationToken);
	}


	/// <summary>Gets the tables and views.</summary>
	/// <remarks>Reads them without restriction and with the catalog and schema pattern <c>%</c>: some drivers (MariaDB on
	///          Windows, for example) report only the current catalog without restriction, others only the current
	///          schema.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects, ordered by catalog, schema and name.</returns>
	internal async Task<IReadOnlyList<_OdbcObject>> _GetObjectsAsync(CancellationToken cancellationToken)
	{
		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_Objects is not null) { return _Objects; }

			_Objects = await UseConnectionAsync<IReadOnlyList<_OdbcObject>>((m, n) =>
			{
				Dictionary<(string?, string?, string), _OdbcObject> rval = new();
				_ReadObjects(m, "Tables", false, rval);
				_ReadObjects(m, "Views", true, rval);
				_ReadObjects(m, "Tables", false, rval, ["%", null, null]);
				_ReadObjects(m, "Views", true, rval, ["%", null, null]);
				_ReadObjects(m, "Tables", false, rval, [null, "%", null]);
				_ReadObjects(m, "Views", true, rval, [null, "%", null]);
				_CatalogNames = _ReadCatalogNames(m);
				_SchemaNames = _ReadSchemaNames(m);

				return Task.FromResult(_Sort(rval.Values));
			}, cancellationToken).ConfigureAwait(false);
			return _Objects;
		}
		finally { _ObjectsLock.Release(); }
	}


	/// <summary>Gets the tables and views of a catalog.</summary>
	/// <remarks>If the objects read at first have none of the catalog, its objects are read with the catalog as
	///          restriction.</remarks>
	/// <param name="catalog">Catalog, NULL for objects without catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects, ordered by schema and name.</returns>
	internal async Task<IReadOnlyList<_OdbcObject>> _GetObjectsAsync(string? catalog, CancellationToken cancellationToken)
	{
		IReadOnlyList<_OdbcObject> all = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		List<_OdbcObject> rval = all.Where(m => string.Equals(m.Catalog, catalog, StringComparison.OrdinalIgnoreCase)).ToList();
		if((rval.Count > 0) || (catalog is null)) { return rval; }

		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_CatalogObjects.TryGetValue(catalog, out IReadOnlyList<_OdbcObject>? cached)) { return cached; }

			IReadOnlyList<_OdbcObject> read = await UseConnectionAsync<IReadOnlyList<_OdbcObject>>((m, n) =>
			{
				Dictionary<(string?, string?, string), _OdbcObject> objects = new();
				_ReadObjects(m, "Tables", false, objects, [catalog, null, null], catalog);
				_ReadObjects(m, "Views", true, objects, [catalog, null, null], catalog);
				return Task.FromResult(_Sort(objects.Values));
			}, cancellationToken).ConfigureAwait(false);
			return (_CatalogObjects[catalog] = read);
		}
		finally { _ObjectsLock.Release(); }
	}


	/// <summary>Gets the schemas the driver lists for a catalog.</summary>
	/// <remarks>Call <see cref="_GetObjectsAsync(CancellationToken)"/> first. Schemas listed without catalog belong to every
	///          catalog (drivers like psqlODBC only list the schemas of the current database).</remarks>
	/// <param name="catalog">Catalog, NULL if the driver uses none.</param>
	/// <returns>Returns the names.</returns>
	internal IEnumerable<string> _GetSchemaNames(string? catalog)
	{
		return _SchemaNames.Where(m => (m.Catalog is null) || string.Equals(m.Catalog, catalog, StringComparison.OrdinalIgnoreCase)).Select(m => m.Schema);
	}


	/// <summary>Gets the tables and views of a schema.</summary>
	/// <remarks>If the objects read at first have none of the schema, its objects are read with catalog and schema as
	///          restriction (psqlODBC on Windows, for example, reports only the current schema otherwise).</remarks>
	/// <param name="catalog">Catalog, NULL for objects without catalog.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects, ordered by name.</returns>
	internal async Task<IReadOnlyList<_OdbcObject>> _GetObjectsAsync(string? catalog, string schema, CancellationToken cancellationToken)
	{
		List<_OdbcObject> rval = (await _GetObjectsAsync(catalog, cancellationToken).ConfigureAwait(false))
								 .Where(m => string.Equals(m.Schema, schema, StringComparison.OrdinalIgnoreCase)).ToList();
		if(rval.Count > 0) { return rval; }

		string key = ((catalog ?? string.Empty) + "\u0001" + schema);
		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_CatalogObjects.TryGetValue(key, out IReadOnlyList<_OdbcObject>? cached)) { return cached; }

			IReadOnlyList<_OdbcObject> read = await UseConnectionAsync<IReadOnlyList<_OdbcObject>>((m, n) =>
			{
				Dictionary<(string?, string?, string), _OdbcObject> objects = new();
				_ReadObjects(m, "Tables", false, objects, [catalog, schema, null], catalog, schema);
				_ReadObjects(m, "Views", true, objects, [catalog, schema, null], catalog, schema);
				return Task.FromResult(_Sort(objects.Values));
			}, cancellationToken).ConfigureAwait(false);
			return (_CatalogObjects[key] = read);
		}
		finally { _ObjectsLock.Release(); }
	}


	/// <summary>Gets the names of the catalogs.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the catalogs the driver lists and those of the objects, empty if the driver uses no catalogs.</returns>
	internal async Task<IReadOnlyList<string>> _GetCatalogNamesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_OdbcObject> all = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		return _CatalogNames.Concat(all.Select(m => m.Catalog).OfType<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}


	/// <summary>Gets the current catalog of the connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, NULL if the driver reports none.</returns>
	internal Task<string?> _GetCurrentCatalogAsync(CancellationToken cancellationToken)
	{
		return UseConnectionAsync<string?>((m, n) => Task.FromResult(string.IsNullOrEmpty(m.Database) ? null : m.Database), cancellationToken);
	}


	/// <summary>Qualifies a name with the parts that the catalog uses.</summary>
	/// <param name="catalog">Catalog, NULL if it is not used.</param>
	/// <param name="schema">Schema, NULL if it is not used.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name, quoted where needed.</returns>
	internal string _Qualify(string? catalog, string? schema, string name)
	{
		List<string> parts = [];
		if(!string.IsNullOrEmpty(catalog)) { parts.Add(catalog); }
		if(!string.IsNullOrEmpty(schema)) { parts.Add(schema); }
		parts.Add(name);
		return string.Join(".", parts.Select(_Language.QuoteIdentifier));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public new OdbcProvider Provider
	{
		get { return (OdbcProvider) base.Provider; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.OrdinalIgnoreCase; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new OdbcServerItem(this)];
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		_Objects = null;
		_CatalogNames = [];
		_SchemaNames = [];
		_CatalogObjects.Clear();
		_ResetItems();
		base.Invalidate();
	}
}
