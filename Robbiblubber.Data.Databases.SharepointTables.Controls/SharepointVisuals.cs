namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the visuals of SharePoint lists for the client.</summary>
/// <remarks><para>The image of the provider type is the embedded resource
///          <c>Robbiblubber.Data.Databases.SharepointTables.Controls.Catalog.16.provider.png</c> (and <c>provider_dark.png</c>).</para>
///          <para>Further images are taken from <c>res/Sharepoint/16</c> and <c>res/Sharepoint/32</c>, named by icon key, for example
///          <c>sharepoint.site.png</c>, <c>sharepoint.library.png</c> or <c>table.png</c> for lists; keys without an image of their own
///          get the images of the default visuals (sites the image of databases, libraries that of tables).</para>
///          <para>The settings are edited with a <see cref="SharepointEditor"/>.</para></remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(SharepointProviderDescriptor.KEY)]
public sealed class SharepointVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource name prefix of the images.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.SharepointTables.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(SharepointVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="SharepointEditor"/>.</remarks>
	public override IProviderEditor CreateEditor()
	{
		return new SharepointEditor();
	}
}
