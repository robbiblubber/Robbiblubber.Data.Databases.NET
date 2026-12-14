namespace Robbiblubber.Data.Databases.Remote.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the visuals of the JDBC provider.</summary>
/// <remarks>The provider has an image of its own; catalog items use the default images.</remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(JdbcProviderDescriptor.KEY)]
public sealed class JdbcVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the image resources.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.Remote.Controls.Catalog.Jdbc.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public JdbcVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(JdbcVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
