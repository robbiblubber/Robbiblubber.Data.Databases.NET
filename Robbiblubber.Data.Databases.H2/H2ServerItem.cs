namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Localization;



/// <summary>This class represents the database of an H2 connection in the catalog.</summary>
/// <remarks>The name is <c>H2</c> with the version, or the name of the connection before the first connection. The children are
///          the schemas: <c>PUBLIC</c> first, <c>INFORMATION_SCHEMA</c> last and loaded on demand.</remarks>
public sealed class H2ServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal H2ServerItem(H2Catalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the item.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the name.</returns>
	private static string _GetName(RemoteProviderBase provider)
	{
		string? version = provider.DbmsVersion?.Trim();
		if(string.IsNullOrEmpty(version)) { return provider.Name; }

		int n = version.IndexOf(' ');
		return ("H2 " + ((n > 0) ? version[..n] : version));
	}


	/// <summary>Gets the JDBC URL of a provider without secrets.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the URL, NULL if it cannot be determined.</returns>
	private static string? _GetTarget(RemoteProviderBase provider)
	{
		try
		{
			return new RemoteConnectionStringBuilder(provider.ConnectionString).Target;
		}
		catch(Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_H2Row> schemas = await Catalog._GetSchemasAsync(cancellationToken).ConfigureAwait(false);
		string? current = await Catalog._GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false);

		return schemas.Select(m => m._Text("SCHEMA_NAME")).OfType<string>()
					  .OrderBy(m => (H2Catalog._IsSystemSchema(m) ? 2 : ((m == "PUBLIC") ? 0 : 1))).ThenBy(m => m, StringComparer.Ordinal)
					  .Select(m => (ICatalogItem) new H2SchemaItem(Catalog, this, m, schemas.First(n => n._Text("SCHEMA_NAME") == m), (m == current)))
					  .ToList();
	}


	/// <inheritdoc/>
	/// <remarks>URL, version, path of the database file, mode of compatibility and the process of the host.</remarks>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		RemoteProviderBase p = Catalog.Provider;
		List<CatalogProperty> rval = [];

		if(_GetTarget(p) is string target) { rval.Add(new("target", "h2:property.url".LookUp("URL"), target)); }
		if(!string.IsNullOrWhiteSpace(p.DbmsVersion)) { rval.Add(new("version", "h2:property.version".LookUp("Version"), p.DbmsVersion.Trim())); }

		List<_H2Row> rows = await Catalog._QueryAsync("SELECT DATABASE_PATH() AS PATH, CURRENT_USER AS USR, " +
													  "(SELECT SETTING_VALUE FROM INFORMATION_SCHEMA.SETTINGS WHERE SETTING_NAME = 'MODE') AS MODE",
													  cancellationToken).ConfigureAwait(false);
		if(rows.Count > 0)
		{
			rval.Add(new("path", "h2:property.path".LookUp("Database file"), (rows[0]._Text("PATH") ?? "h2:property.inmemory".LookUp("(in memory)"))));
			if(rows[0]._Text("USR") is string user) { rval.Add(new("user", "h2:property.user".LookUp("User"), user)); }
			if(rows[0]._Text("MODE") is string mode) { rval.Add(new("mode", "h2:property.mode".LookUp("Compatibility mode"), mode)); }
		}
		return rval;
	}
}
