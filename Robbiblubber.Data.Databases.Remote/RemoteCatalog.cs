namespace Robbiblubber.Data.Databases.Remote;

using System.Data;
using System.Data.Common;
using System.Globalization;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;



/// <summary>This class implements the generic catalog of the remote providers.</summary>
/// <remarks><para>The catalog uses the metadata of the host (<see cref="RemoteMetadata"/>), which follows
///          <c>java.sql.DatabaseMetaData</c>: catalogs, schemas, tables and views, columns, primary and foreign keys, indexes,
///          procedures and functions. Hosts without metadata show an empty catalog.</para>
///          <para>The root item is the server (<see cref="RemoteServerItem"/>). Below it are the catalogs (databases) if the database
///          has several, then the schemas if it has any, then folders for tables, views, procedures and functions.</para></remarks>
public class RemoteCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of system catalogs and schemas.</summary>
	private static readonly HashSet<string> _SYSTEM_CONTAINERS = new(["information_schema", "performance_schema", "mysql", "sys", "pg_catalog", "pg_toast",
																	  "SYSCAT", "SYSCS_DIAG", "SYSCS_UTIL", "SYSFUN", "SYSIBM", "SYSPROC", "SYSSTAT", "SQLJ",
																	  "NULLID"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the objects.</summary>
	private readonly SemaphoreSlim _ObjectsLock = new(1, 1);

	/// <summary>Tables and views, NULL until they have been read.</summary>
	private IReadOnlyList<_RemoteObject>? _Objects = null;

	/// <summary>Names of the catalogs.</summary>
	private IReadOnlyList<string> _CatalogNames = [];

	/// <summary>Names of the schemas with their catalogs.</summary>
	private IReadOnlyList<(string? Catalog, string Schema)> _SchemaNames = [];

	/// <summary>Objects that have been read for single catalogs or schemas.</summary>
	private readonly Dictionary<string, IReadOnlyList<_RemoteObject>> _ContainerObjects = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Routines that have been read, by catalog and schema.</summary>
	private readonly Dictionary<string, IReadOnlyList<_RemoteRoutine>> _Routines = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public RemoteCatalog(RemoteProviderBase provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a text value of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value, NULL if the column does not exist or the value is NULL or empty.</returns>
	internal static string? _Text(DataRow row, string column)
	{
		int n = _Column(row.Table, column);
		if((n < 0) || row.IsNull(n)) { return null; }

		string? rval = Convert.ToString(row[n], CultureInfo.InvariantCulture);
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}


	/// <summary>Gets a number value of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value, NULL if the column does not exist or the value is NULL or no number.</returns>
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


	/// <summary>Gets a boolean value of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value, NULL if the column does not exist or the value is NULL; numbers other than 0 and the texts
	///          <c>true</c> and <c>yes</c> are TRUE.</returns>
	internal static bool? _Bool(DataRow row, string column)
	{
		int n = _Column(row.Table, column);
		if((n < 0) || row.IsNull(n)) { return null; }

		return row[n] switch
		{
			bool b => b,
			string s => (s.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) || s.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) ||
						 (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l) && (l != 0))),
			_ => (_Number(row, column) is long v) ? (v != 0) : null
		};
	}


	/// <summary>Determines if a catalog or schema name is the name of a system catalog or schema.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE for system names, otherwise FALSE.</returns>
	internal static bool _IsSystem(string? name)
	{
		return ((name is not null) && (_SYSTEM_CONTAINERS.Contains(name) || name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase) ||
									   name.StartsWith("pg_temp", StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Reads a metadata collection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="collection">Collection, see <see cref="RemoteMetadata"/>.</param>
	/// <param name="restrictions">Restrictions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows; an empty table if the host does not support the collection.</returns>
	internal static async Task<DataTable> _ReadSchemaAsync(DbConnection connection, string collection, string?[] restrictions, CancellationToken cancellationToken)
	{
		try
		{
			return await connection.GetSchemaAsync(collection, restrictions, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (ex is DbException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException)
		{
			if((ex is RemoteDbException rex) && rex.IsTransportFailure) { throw; }
			return new DataTable(collection);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of a column, ignoring case.</summary>
	/// <param name="table">Table.</param>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the index, -1 if the column does not exist.</returns>
	private static int _Column(DataTable table, string column)
	{
		for(int i = 0; i < table.Columns.Count; i++)
		{
			if(string.Equals(table.Columns[i].ColumnName, column, StringComparison.OrdinalIgnoreCase)) { return i; }
		}
		return -1;
	}


	/// <summary>Gets the key of a container.</summary>
	/// <param name="catalog">Catalog name.</param>
	/// <param name="schema">Schema name.</param>
	/// <returns>Returns the key.</returns>
	private static string _Key(string? catalog, string? schema)
	{
		return ((catalog ?? string.Empty) + "\u0001" + (schema ?? "\u0002"));
	}


	/// <summary>Sorts objects by catalog, schema and name.</summary>
	/// <param name="objects">Objects.</param>
	/// <returns>Returns the sorted objects.</returns>
	private static IReadOnlyList<_RemoteObject> _Sort(IEnumerable<_RemoteObject> objects)
	{
		StringComparer c = StringComparer.OrdinalIgnoreCase;
		return objects.OrderBy(o => o.Catalog ?? string.Empty, c).ThenBy(o => o.Schema ?? string.Empty, c).ThenBy(o => o.Name, c).ToList();
	}


	/// <summary>Reads the tables and views of a metadata result.</summary>
	/// <param name="table">Rows of the collection <see cref="RemoteMetadata.TABLES"/>.</param>
	/// <param name="catalog">Catalog the objects must belong to, NULL for any.</param>
	/// <param name="schema">Schema the objects must belong to, NULL for any.</param>
	/// <returns>Returns the objects; other object types, such as indexes and sequences, are left out.</returns>
	private static IReadOnlyList<_RemoteObject> _ReadObjects(DataTable table, string? catalog = null, string? schema = null)
	{
		Dictionary<(string?, string?, string), _RemoteObject> rval = new();

		foreach(DataRow i in table.Rows)
		{
			string? name = _Text(i, "TABLE_NAME");
			if(name is null) { continue; }
			if((catalog is not null) && !string.Equals(_Text(i, "TABLE_CAT"), catalog, StringComparison.OrdinalIgnoreCase)) { continue; }
			if((schema is not null) && !string.Equals(_Text(i, "TABLE_SCHEM"), schema, StringComparison.OrdinalIgnoreCase)) { continue; }

			string type = (_Text(i, "TABLE_TYPE") ?? "TABLE").ToUpperInvariant();
			bool isView = type.Contains("VIEW", StringComparison.Ordinal);
			if((!isView) && (!type.Contains("TABLE", StringComparison.Ordinal))) { continue; }

			string? remarks = _Text(i, "REMARKS");
			if(string.Equals(remarks, type, StringComparison.OrdinalIgnoreCase)) { remarks = null; }
			_RemoteObject o = new(_Text(i, "TABLE_CAT"), _Text(i, "TABLE_SCHEM"), name, type, isView, type.StartsWith("SYSTEM", StringComparison.Ordinal), remarks);

			rval.TryAdd((o.Catalog, o.Schema, o.Name), o);
		}
		return _Sort(rval.Values);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the tables and views of a catalog or schema on their own.</summary>
	/// <param name="catalog">Catalog name, NULL for any.</param>
	/// <param name="schema">Schema name, NULL for any.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	private async Task<IReadOnlyList<_RemoteObject>> _GetContainerObjectsAsync(string? catalog, string? schema, CancellationToken cancellationToken)
	{
		string key = _Key(catalog, schema);
		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_ContainerObjects.TryGetValue(key, out IReadOnlyList<_RemoteObject>? cached)) { return cached; }

			DataTable rows = await _GetSchemaAsync(RemoteMetadata.TABLES, [catalog, schema, null, null], cancellationToken).ConfigureAwait(false);
			return (_ContainerObjects[key] = _ReadObjects(rows, catalog, schema));
		}
		finally { _ObjectsLock.Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the language of the provider.</summary>
	internal ISqlLanguage _Language
	{
		get { return Provider.Language; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a metadata collection on the catalog connection.</summary>
	/// <param name="collection">Collection, see <see cref="RemoteMetadata"/>.</param>
	/// <param name="restrictions">Restrictions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows; an empty table if the host does not support the collection.</returns>
	internal Task<DataTable> _GetSchemaAsync(string collection, string?[] restrictions, CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) => _ReadSchemaAsync(m, collection, restrictions, n), cancellationToken);
	}


	/// <summary>Gets all tables and views; reads them, the catalog names and the schema names on first access.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal async Task<IReadOnlyList<_RemoteObject>> _GetObjectsAsync(CancellationToken cancellationToken)
	{
		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_Objects is not null) { return _Objects; }

			_Objects = await UseConnectionAsync<IReadOnlyList<_RemoteObject>>(async (m, n) =>
			{
				DataTable catalogs = await _ReadSchemaAsync(m, RemoteMetadata.CATALOGS, [], n).ConfigureAwait(false);
				_CatalogNames = catalogs.Rows.Cast<DataRow>().Select(r => _Text(r, "TABLE_CAT")).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

				DataTable schemas = await _ReadSchemaAsync(m, RemoteMetadata.SCHEMAS, [null, null], n).ConfigureAwait(false);
				_SchemaNames = schemas.Rows.Cast<DataRow>().Where(r => _Text(r, "TABLE_SCHEM") is not null)
									  .Select(r => (_Text(r, "TABLE_CATALOG"), _Text(r, "TABLE_SCHEM")!)).Distinct().ToList();

				return _ReadObjects(await _ReadSchemaAsync(m, RemoteMetadata.TABLES, [null, null, null, null], n).ConfigureAwait(false));
			}, cancellationToken).ConfigureAwait(false);
			return _Objects;
		}
		finally { _ObjectsLock.Release(); }
	}


	/// <summary>Gets the tables and views of a catalog.</summary>
	/// <remarks>If the objects of all catalogs do not contain the catalog, it is read on its own; some drivers only report the
	///          current catalog without restriction.</remarks>
	/// <param name="catalog">Catalog name, NULL for objects without catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal async Task<IReadOnlyList<_RemoteObject>> _GetObjectsAsync(string? catalog, CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteObject> all = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		List<_RemoteObject> rval = all.Where(m => string.Equals(m.Catalog, catalog, StringComparison.OrdinalIgnoreCase)).ToList();
		if((rval.Count > 0) || (catalog is null)) { return rval; }

		return await _GetContainerObjectsAsync(catalog, null, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the tables and views of a schema.</summary>
	/// <param name="catalog">Catalog name, NULL for objects without catalog.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal async Task<IReadOnlyList<_RemoteObject>> _GetObjectsAsync(string? catalog, string schema, CancellationToken cancellationToken)
	{
		List<_RemoteObject> rval = (await _GetObjectsAsync(catalog, cancellationToken).ConfigureAwait(false))
								   .Where(m => string.Equals(m.Schema, schema, StringComparison.OrdinalIgnoreCase)).ToList();
		if(rval.Count > 0) { return rval; }

		return await _GetContainerObjectsAsync(catalog, schema, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the procedures and functions of a catalog or schema.</summary>
	/// <remarks>Functions come from the collection <see cref="RemoteMetadata.FUNCTIONS"/>; procedures from
	///          <see cref="RemoteMetadata.PROCEDURES"/>, without the ones that are functions. If the host reports no functions,
	///          procedures that return a result are taken as functions.</remarks>
	/// <param name="catalog">Catalog name, NULL for any.</param>
	/// <param name="schema">Schema name, NULL for any.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the routines, ordered by name.</returns>
	internal async Task<IReadOnlyList<_RemoteRoutine>> _GetRoutinesAsync(string? catalog, string? schema, CancellationToken cancellationToken)
	{
		string key = _Key(catalog, schema);
		await _ObjectsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(_Routines.TryGetValue(key, out IReadOnlyList<_RemoteRoutine>? cached)) { return cached; }

			DataTable functions = await _GetSchemaAsync(RemoteMetadata.FUNCTIONS, [catalog, schema, null], cancellationToken).ConfigureAwait(false);
			DataTable procedures = await _GetSchemaAsync(RemoteMetadata.PROCEDURES, [catalog, schema, null], cancellationToken).ConfigureAwait(false);

			Dictionary<string, _RemoteRoutine> rval = new(StringComparer.OrdinalIgnoreCase);
			foreach(DataRow i in functions.Rows)
			{
				string? name = _Text(i, "FUNCTION_NAME");
				if(name is null) { continue; }

				rval.TryAdd(name, new(_Text(i, "FUNCTION_CAT") ?? catalog, _Text(i, "FUNCTION_SCHEM") ?? schema, name, true, _Text(i, "REMARKS")));
			}

			bool hasFunctions = (rval.Count > 0);
			foreach(DataRow i in procedures.Rows)
			{
				string? name = _Text(i, "PROCEDURE_NAME");
				if(name is null) { continue; }

				int n = name.LastIndexOf(';');
				if((n > 0) && int.TryParse(name[(n + 1)..], out _)) { name = name[..n]; }
				if(rval.ContainsKey(name)) { continue; }

				bool function = ((!hasFunctions) && (_Number(i, "PROCEDURE_TYPE") == 2));
				rval[name] = new(_Text(i, "PROCEDURE_CAT") ?? catalog, _Text(i, "PROCEDURE_SCHEM") ?? schema, name, function, _Text(i, "REMARKS"));
			}

			return (_Routines[key] = rval.Values.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList());
		}
		finally { _ObjectsLock.Release(); }
	}


	/// <summary>Gets the names of the schemas of a catalog.</summary>
	/// <param name="catalog">Catalog name.</param>
	/// <returns>Returns the names.</returns>
	internal IEnumerable<string> _GetSchemaNames(string? catalog)
	{
		return _SchemaNames.Where(m => (m.Catalog is null) || string.Equals(m.Catalog, catalog, StringComparison.OrdinalIgnoreCase)).Select(m => m.Schema);
	}


	/// <summary>Gets the names of the catalogs.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names.</returns>
	internal async Task<IReadOnlyList<string>> _GetCatalogNamesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteObject> all = await _GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		return _CatalogNames.Concat(all.Select(m => m.Catalog).OfType<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}


	/// <summary>Gets the current catalog of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name, NULL if the host does not report one.</returns>
	internal Task<string?> _GetCurrentCatalogAsync(CancellationToken cancellationToken)
	{
		return UseConnectionAsync<string?>((m, n) => Task.FromResult(string.IsNullOrEmpty(m.Database) ? null : m.Database), cancellationToken);
	}


	/// <summary>Gets the qualified name of an object.</summary>
	/// <param name="catalog">Catalog name, NULL to leave it out.</param>
	/// <param name="schema">Schema name, NULL to leave it out.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name with quoted parts.</returns>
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
	public new RemoteProviderBase Provider
	{
		get { return (RemoteProviderBase) base.Provider; }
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
		return [new RemoteServerItem(this)];
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		_Objects = null;
		_CatalogNames = [];
		_SchemaNames = [];
		_ContainerObjects.Clear();
		_Routines.Clear();
		_ResetItems();
		base.Invalidate();
	}
}
