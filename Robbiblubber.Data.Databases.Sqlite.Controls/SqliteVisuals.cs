namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the visuals of SQLite databases for the client.</summary>
/// <remarks>The image of the provider type is the embedded resource <c>Robbiblubber.Data.Databases.Sqlite.Controls.Catalog.16.provider.png</c> (and
///          <c>provider_dark.png</c>); other images are those of the default visuals.</remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(SqliteProviderDescriptor.KEY)]
public sealed class SqliteVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource name prefix of the images.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.Sqlite.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqliteVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(SqliteVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
