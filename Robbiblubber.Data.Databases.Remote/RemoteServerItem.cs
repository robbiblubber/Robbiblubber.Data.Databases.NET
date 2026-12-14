namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Localization;



/// <summary>This class represents the server of a remote connection in the catalog.</summary>
/// <remarks>The name is the name and version of the DBMS as the host reports it, or the name of the connection before the first
///          connection.</remarks>
public sealed class RemoteServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal RemoteServerItem(RemoteCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes leading zeros from the parts of a version number.</summary>
	/// <param name="version">Version.</param>
	/// <returns>Returns the version; versions that are not dotted numbers are returned trimmed.</returns>
	internal static string _FormatVersion(string version)
	{
		string[] parts = version.Trim().Split('.');
		if(parts.Any(m => (m.Length == 0) || !m.All(char.IsAsciiDigit))) { return version.Trim(); }

		return string.Join(".", parts.Select(m => m.TrimStart('0') is { Length: > 0 } n ? n : "0"));
	}


	/// <summary>Gets the target of a provider without secrets.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the target, NULL if it cannot be determined.</returns>
	internal static string? _GetTarget(RemoteProviderBase provider)
	{
		try
		{
			return new RemoteConnectionStringBuilder(provider.ConnectionString).Target;
		}
		catch(Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
	}


	/// <summary>Gets the HTTP endpoint of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the endpoint, NULL if the provider starts a host program or the endpoint cannot be determined.</returns>
	internal static string? _GetEndpoint(RemoteProviderBase provider)
	{
		try
		{
			return new RemoteConnectionStringBuilder(provider.ConnectionString).Endpoint;
		}
		catch(Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the item.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the name.</returns>
	private static string _GetName(RemoteProviderBase provider)
	{
		if(string.IsNullOrWhiteSpace(provider.DbmsName)) { return provider.Name; }
		return (provider.DbmsName + (string.IsNullOrWhiteSpace(provider.DbmsVersion) ? string.Empty : (" " + _FormatVersion(provider.DbmsVersion)))).Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new RemoteCatalog Catalog
	{
		get { return (RemoteCatalog) base.Catalog; }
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
	/// <remarks>With several user catalogs, the catalogs: the current one first, system catalogs last and on demand. With one
	///          user catalog, its schemas or folders.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_RemoteObject> objects = await Catalog._GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		List<string> catalogs = (await Catalog._GetCatalogNamesAsync(cancellationToken).ConfigureAwait(false)).ToList();
		if(catalogs.Count <= 1) { return RemoteContainerItem._CreateContent(Catalog, this, catalogs.FirstOrDefault(), null, false, objects); }

		string? current = await Catalog._GetCurrentCatalogAsync(cancellationToken).ConfigureAwait(false);
		List<string> user = catalogs.Where(m => !RemoteCatalog._IsSystem(m)).ToList();
		if(user.Count == 1)
		{
			return RemoteContainerItem._CreateContent(Catalog, this, user[0], null, !string.Equals(user[0], current, StringComparison.OrdinalIgnoreCase), objects);
		}

		return catalogs.OrderBy(m => RemoteCatalog._IsSystem(m) ? 2 : (string.Equals(m, current, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
					   .ThenBy(m => m, StringComparer.OrdinalIgnoreCase)
					   .Select(m => (ICatalogItem) new RemoteContainerItem(Catalog, this, CatalogKind.Database, m, null, true,
																		   (RemoteCatalog._IsSystem(m) ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) :
																			(string.Equals(m, current, StringComparison.OrdinalIgnoreCase) ? CatalogItemFlag.NONE : CatalogItemFlag.ON_DEMAND))))
					   .ToList();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		RemoteProviderBase p = Catalog.Provider;
		List<CatalogProperty> rval = [];

		if(_GetEndpoint(p) is string endpoint) { rval.Add(new("endpoint", "remote:property.endpoint".LookUp("Endpoint"), endpoint)); }
		if(_GetTarget(p) is string target) { rval.Add(new("target", "remote:property.target".LookUp("Target"), target)); }
		if(!string.IsNullOrWhiteSpace(p.DbmsName)) { rval.Add(new("dbms", "remote:property.dbms".LookUp("DBMS"), p.DbmsName)); }
		if(!string.IsNullOrWhiteSpace(p.DbmsVersion)) { rval.Add(new("version", "remote:property.version".LookUp("Version"), _FormatVersion(p.DbmsVersion))); }
		if(!string.IsNullOrWhiteSpace(p.DriverName)) { rval.Add(new("driver", "remote:property.driver".LookUp("Driver"), p.DriverName)); }
		if(p._CurrentHost?._Transport.ProcessId is int pid) { rval.Add(new("process", "remote:property.process".LookUp("Host process"), pid)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
