namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class implements the root item of an Oracle catalog: the database (or pluggable database) of the connection.</summary>
/// <remarks><para>It is named after the service name, the net service name or the connection. Its properties are read from the
///          session context (<c>SYS_CONTEXT('USERENV', …)</c>), which every user can read.</para>
///          <para>Its children are the schemas (<see cref="OracleSchemaItem"/>): the current schema, the
///          other schemas that own objects the user may see, the schemas that Oracle maintains (<see cref="CatalogItemFlag.SYSTEM"/>)
///          and the public synonyms (<see cref="OracleSchemaItem.PUBLIC"/>).</para></remarks>
public sealed class OracleServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal OracleServerItem(OracleCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the database.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the container if the connection switches to one, the service name for Easy Connect, the net service
	///          name for a TNS alias, otherwise the name of the connection.</returns>
	private static string _GetName(OracleProvider provider)
	{
		if(provider.HostProvider is null)
		{
			if(provider.Container.Trim().Length > 0) { return provider.Container.Trim(); }
			if((provider.ConnectionType == OracleConnectionType.EASY_CONNECT) && (provider.ServiceName.Trim().Length > 0)) { return provider.ServiceName.Trim(); }
			if((provider.ConnectionType == OracleConnectionType.TNS_ALIAS) && (provider.TnsAlias.Trim().Length > 0)) { return provider.TnsAlias.Trim(); }
		}
		return provider.Name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the schemas.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the current schema (with the flag <see cref="CatalogItemFlag.CURRENT"/>), the other schemas with objects,
	///          the schema of the session user, the schemas that Oracle maintains and the public synonyms.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSchemasAsync(CancellationToken cancellationToken)
	{
		(string current, string user) = await Catalog._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		List<object?[]> rows = await Catalog._QueryAsync("SELECT u.username, u.oracle_maintained FROM all_users u WHERE u.username = :s OR u.username = :u " +
														 "OR EXISTS (SELECT 1 FROM all_objects o WHERE o.owner = u.username) ORDER BY u.username",
														 cancellationToken, ("s", current), ("u", user)).ConfigureAwait(false);

		List<(int Order, ICatalogItem Item)> rval = [];
		foreach(object?[] i in rows)
		{
			string name = OracleCatalog._String(i[0])!;
			if(name == OracleSchemaItem.PUBLIC) { continue; }

			bool system = OracleCatalog._Bool(i[1]), self = (name == current);
			CatalogItemFlag flags = (self ? CatalogItemFlag.CURRENT : (CatalogItemFlag.ON_DEMAND | (system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE)));
			rval.Add((self ? 0 : (system ? 2 : 1), new OracleSchemaItem(Catalog, this, name, flags, (name == user))));
		}
		rval.Add((3, new OracleSchemaItem(Catalog, this, OracleSchemaItem.PUBLIC, CatalogItemFlag.NONE)));
		return rval.OrderBy(m => m.Order).Select(m => m.Item).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OracleCatalog Catalog
	{
		get { return (OracleCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the containers of the container database that the session can switch to.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the containers.</returns>
	public Task<OracleContainers> LoadContainersAsync(CancellationToken cancellationToken = default)
	{
		return Catalog.UseConnectionAsync((m, n) => OracleContainers._ReadAsync(m, n), cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The database is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	/// <remarks>The children are the schemas.</remarks>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return _LoadSchemasAsync(cancellationToken);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return await Catalog.UseConnectionAsync(async (m, n) =>
		{
			List<CatalogProperty> rval = [];

			await using DbCommand cmd = m.CreateCommand();
			cmd.CommandText = "SELECT SYS_CONTEXT('USERENV', 'DB_NAME'), SYS_CONTEXT('USERENV', 'CON_NAME'), SYS_CONTEXT('USERENV', 'INSTANCE_NAME'), " +
							  "SYS_CONTEXT('USERENV', 'SERVICE_NAME'), SYS_CONTEXT('USERENV', 'SESSION_USER'), SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA'), " +
							  "(SELECT version_full FROM product_component_version WHERE product LIKE 'Oracle%' AND ROWNUM = 1) FROM DUAL";
			await using DbDataReader re = await cmd.ExecuteReaderAsync(n).ConfigureAwait(false);
			if(!await re.ReadAsync(n).ConfigureAwait(false)) { return rval; }

			string? text(int i) { return (re.IsDBNull(i) ? null : Convert.ToString(re.GetValue(i))); }
			void add(string key, string symbol, string label, string? value)
			{
				if(!string.IsNullOrEmpty(value)) { rval.Add(new(key, symbol.LookUp(label), value)); }
			}

			add("version", "oracle:property.version", "Version", (OracleRecognizer.GetProduct(text(6)) ?? text(6)));
			add("database", "oracle:property.database", "Database", text(0));
			add("container", "oracle:property.container", "Container", text(1));
			add("instance", "oracle:property.instance", "Instance", text(2));
			add("service", "oracle:property.service", "Service", text(3));
			add("user", "oracle:property.user", "User", text(4));
			add("schema", "oracle:property.schema", "Current schema", text(5));
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}
}
