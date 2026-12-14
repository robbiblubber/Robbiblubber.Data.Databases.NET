namespace Robbiblubber.Data.Databases.Odbc;

using System.Data.Common;
using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class implements the root item of an ODBC catalog: the server or data source.</summary>
/// <remarks>It is named after the data source (DSN), connections without DSN after DBMS and version. Its children are the
///          catalogs as databases, if the driver reports more than one that is no system catalog; otherwise the schemas or
///          folders of the only catalog follow directly, and system catalogs are not shown. The current catalog comes first;
///          the others load their objects only on demand, the system catalogs come last.</remarks>
public sealed class OdbcServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal OdbcServerItem(OdbcCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a version as ODBC reports it, <c>##.##.####</c>, without leading zeros.</summary>
	/// <param name="version">Version, for example <c>10.11.000014</c>.</param>
	/// <returns>Returns the version, for example <c>10.11.14</c>; other forms are returned as they are.</returns>
	internal static string _FormatVersion(string version)
	{
		string[] parts = version.Trim().Split('.');
		if(parts.Any(m => (m.Length == 0) || !m.All(char.IsAsciiDigit))) { return version.Trim(); }
		return string.Join(".", parts.Select(m => m.TrimStart('0') is { Length: > 0 } n ? n : "0"));
	}


	/// <summary>Gets the name of the data source (DSN) of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the DSN of the settings or of the connection string, NULL if the connection uses none.</returns>
	internal static string? _GetDataSource(OdbcProvider provider)
	{
		if(!string.IsNullOrWhiteSpace(provider.DataSource)) { return provider.DataSource.Trim(); }
		try
		{
			DbConnectionStringBuilder b = new(true) { ConnectionString = provider.ConnectionString };
			return ((b.TryGetValue("DSN", out object? dsn) && (Convert.ToString(dsn, CultureInfo.InvariantCulture)?.Trim().Trim('{', '}') is { Length: > 0 } rval)) ? rval : null);
		}
		catch(ArgumentException) { return null; }
	}


	/// <summary>Gets the name of the server.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the name of the data source (DSN); without one, the name and version of the DBMS, or the name of the
	///          connection if the DBMS is not known.</returns>
	private static string _GetName(OdbcProvider provider)
	{
		if(_GetDataSource(provider) is string dsn) { return dsn; }
		if(string.IsNullOrWhiteSpace(provider.DbmsName)) { return provider.Name; }
		return (provider.DbmsName + (string.IsNullOrWhiteSpace(provider.DbmsVersion) ? string.Empty : (" " + _FormatVersion(provider.DbmsVersion)))).Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OdbcCatalog Catalog
	{
		get { return (OdbcCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The server is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<_OdbcObject> objects = await Catalog._GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		List<string> catalogs = (await Catalog._GetCatalogNamesAsync(cancellationToken).ConfigureAwait(false)).ToList();

		if(catalogs.Count <= 1) { return OdbcContainerItem._CreateContent(Catalog, this, catalogs.FirstOrDefault(), null, false, objects); }

		string? current = await Catalog._GetCurrentCatalogAsync(cancellationToken).ConfigureAwait(false);
		List<string> user = catalogs.Where(m => !OdbcCatalog._IsSystem(m)).ToList();
		if(user.Count == 1)
		{
			return OdbcContainerItem._CreateContent(Catalog, this, user[0], null, !string.Equals(user[0], current, StringComparison.OrdinalIgnoreCase), objects);
		}

		return catalogs.OrderBy(m => OdbcCatalog._IsSystem(m) ? 2 : (string.Equals(m, current, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
					   .ThenBy(m => m, StringComparer.OrdinalIgnoreCase)
					   .Select(m => (ICatalogItem) new OdbcContainerItem(Catalog, this, CatalogKind.Database, m, null, true,
																		 (OdbcCatalog._IsSystem(m) ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) :
																		  (string.Equals(m, current, StringComparison.OrdinalIgnoreCase) ? CatalogItemFlag.CURRENT : CatalogItemFlag.ON_DEMAND)))
																		 { IsCurrent = string.Equals(m, current, StringComparison.OrdinalIgnoreCase) })
					   .ToList();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		OdbcProvider p = Catalog.Provider;
		List<CatalogProperty> rval = [];
		if(_GetDataSource(p) is string dsn) { rval.Add(new("datasource", "odbc:setting.datasource".LookUp("Data source (DSN)"), dsn)); }
		if(!string.IsNullOrWhiteSpace(p.DbmsName)) { rval.Add(new("dbms", "odbc:property.dbms".LookUp("DBMS"), p.DbmsName)); }
		if(!string.IsNullOrWhiteSpace(p.DbmsVersion)) { rval.Add(new("version", "odbc:property.version".LookUp("Version"), _FormatVersion(p.DbmsVersion))); }
		if(!string.IsNullOrWhiteSpace(p.DriverName)) { rval.Add(new("driver", "odbc:property.driver".LookUp("Driver"), p.DriverName)); }
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
