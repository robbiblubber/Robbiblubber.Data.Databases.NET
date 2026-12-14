namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the visuals of PostgreSQL databases for the client.</summary>
/// <remarks><para>The image of the provider type is the embedded resource
///          <c>Robbiblubber.Data.Databases.PostgreSql.Controls.Catalog.16.provider.png</c> (and <c>provider_dark.png</c>); other
///          images are those of the default visuals. The PostgreSQL-specific kinds (<see cref="PostgreSqlKinds"/>) use the images of
///          their base kinds, extensions the image of packages; an image embedded as
///          <c>Robbiblubber.Data.Databases.PostgreSql.Controls.Catalog.16.postgresql.collation.png</c> replaces that of a kind.</para>
///          <para>The options of the provider (<see cref="PostgreSqlOptions"/>) are edited with the default options editor.</para></remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(PostgreSqlProviderDescriptor.KEY)]
public sealed class PostgreSqlVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource name prefix of the images.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.PostgreSql.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public PostgreSqlVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Extensions and foreign data wrappers use the icon of packages, the databases of the server the icon of databases,
	///          foreign servers the icon of servers, user mappings the icon of users, subscriptions the icon of connections,
	///          tablespaces the icon of files, casts the icon of functions and languages the icon of packages.</remarks>
	public override string GetIconKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if((item.Kind == PostgreSqlKinds.Extension) && (GetImage(item.Kind.Key, 16, false) is null)) { return CatalogKind.Package.Key; }
		if((item.Kind == PostgreSqlKinds.Database) && (GetImage(item.Kind.Key, 16, false) is null)) { return CatalogKind.Database.Key; }
		if(GetImage(item.Kind.Key, 16, false) is null)
		{
			if(item.Kind == PostgreSqlKinds.Tablespace) { return FILE_ICON; }
			if(item.Kind == PostgreSqlKinds.Subscription) { return CONNECTION_ICON; }
			if(item.Kind == PostgreSqlKinds.ForeignDataWrapper) { return CatalogKind.Package.Key; }
			if(item.Kind == PostgreSqlKinds.ForeignServer) { return CatalogKind.Server.Key; }
			if(item.Kind == PostgreSqlKinds.UserMapping) { return CatalogKind.User.Key; }
			if(item.Kind == PostgreSqlKinds.Cast) { return CatalogKind.Function.Key; }
			if(item.Kind == PostgreSqlKinds.Language) { return CatalogKind.Package.Key; }
		}
		return base.GetIconKey(item);
	}


	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(PostgreSqlVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
