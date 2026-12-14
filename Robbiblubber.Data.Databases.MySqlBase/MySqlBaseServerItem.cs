namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class represents the server of a connection of the MySQL family in the catalog.</summary>
/// <remarks><para>The name is the host of the connection; the children are the databases of the server. The system databases
///          (<c>information_schema</c>, <c>mysql</c>, <c>performance_schema</c> and <c>sys</c>) are marked with
///          <see cref="CatalogItemFlag.SYSTEM"/>, all databases except the default database with
///          <see cref="CatalogItemFlag.ON_DEMAND"/>.</para>
///          <para>The server is not part of qualified names.</para></remarks>
public class MySqlBaseServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the system databases.</summary>
	private static readonly HashSet<string> _SystemDatabases = new(["information_schema", "mysql", "performance_schema", "sys"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	public MySqlBaseServerItem(MySqlBaseCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the server item.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the host of the connection.</returns>
	private static string _GetName(MySqlBaseProvider provider)
	{
		DbConnectionStringBuilder cs = new() { ConnectionString = provider.ConnectionString };
		foreach(string i in new[] { "server", "host", "data source", "datasource", "address", "addr", "network address" })
		{
			if(cs.TryGetValue(i, out object? value) && (Convert.ToString(value) is string s) && (s.Trim().Length > 0)) { return s.Trim(); }
		}
		return "localhost";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a database is a system database.</summary>
	/// <param name="name">Name of the database.</param>
	/// <returns>Returns TRUE for <c>information_schema</c>, <c>mysql</c>, <c>performance_schema</c> and <c>sys</c>.</returns>
	internal static bool _IsSystemDatabase(string name)
	{
		return _SystemDatabases.Contains(name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MySqlBaseCatalog Catalog
	{
		get { return (MySqlBaseCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns an empty string: the server is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the product and version, the text the server reports, the user and the default database.</remarks>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		object?[] row = (await Catalog._QueryAsync("SELECT VERSION(), CURRENT_USER(), @@version_comment, @@character_set_server, @@collation_server",
												   cancellationToken).ConfigureAwait(false))[0];
		MySqlBaseServerFeatures features = Catalog.Features;

		return [new CatalogProperty("product", "mysqlbase:property.product".LookUp("Product"), features.ToString()),
				new CatalogProperty("version", "mysqlbase:property.version".LookUp("Version"), MySqlBaseCatalog._String(row[0])),
				new CatalogProperty("versioncomment", "mysqlbase:property.versioncomment".LookUp("Version comment"), MySqlBaseCatalog._String(row[2])),
				new CatalogProperty("user", "mysqlbase:property.user".LookUp("User"), MySqlBaseCatalog._String(row[1])),
				new CatalogProperty("defaultdatabase", "mysqlbase:property.defaultdatabase".LookUp("Default database"),
									((Catalog.DefaultDatabase.Length == 0) ? null : Catalog.DefaultDatabase)),
				new CatalogProperty("characterset", "mysqlbase:property.characterset".LookUp("Character set"), MySqlBaseCatalog._String(row[3])),
				new CatalogProperty("collation", "mysqlbase:property.collation".LookUp("Collation"), MySqlBaseCatalog._String(row[4]))];
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<IReadOnlyList<ICatalogItem>>(async (cn, ct) =>
		{
			List<ICatalogItem> rval = [];
			await using DbCommand cmd = cn.CreateCommand();
			cmd.CommandText = "SELECT SCHEMA_NAME FROM information_schema.SCHEMATA ORDER BY SCHEMA_NAME";

			await using DbDataReader re = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
			while(await re.ReadAsync(ct).ConfigureAwait(false))
			{
				string name = re.GetString(0);
				CatalogItemFlag flags = (_IsSystemDatabase(name) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);
				flags |= (string.Equals(name, Catalog.DefaultDatabase, StringComparison.Ordinal) ? CatalogItemFlag.CURRENT : CatalogItemFlag.ON_DEMAND);
				rval.Add(new MySqlBaseDatabaseItem(Catalog, this, name, flags));
			}
			return rval;
		}, cancellationToken);
	}
}
