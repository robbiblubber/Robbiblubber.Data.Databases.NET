namespace Robbiblubber.Data.Databases.MariaDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the visuals of MariaDB databases for the client.</summary>
/// <remarks><para>The image of the provider type is the embedded resource
///          <c>Robbiblubber.Data.Databases.MariaDb.Controls.Catalog.16.provider.png</c> (and <c>provider_dark.png</c>); other images
///          are those of <see cref="MySqlBaseVisuals"/>.</para>
///          <para>The options of the provider are edited with the default options editor.</para></remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(MariaDbProviderDescriptor.KEY)]
public sealed class MariaDbVisuals: MySqlBaseVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource name prefix of the images.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.MariaDb.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public MariaDbVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(MariaDbVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
