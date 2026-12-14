namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Classes that implement this interface provide the visual parts of a provider type for the client.</summary>
/// <remarks><para>Visuals provide images by icon key. An icon key names an image, for example <c>table</c> or
///          <c>index_unique</c>; <see cref="GetIconKey"/> chooses it for a catalog item, usually the key of its
///          <see cref="ICatalogItem.Kind"/>. Images for keys a provider does not know are taken from the default visuals, see
///          <see cref="CatalogImages"/>.</para>
///          <para>Images are provided in the source sizes 16 and 32 pixels, in a light and a dark variant. Returned images are
///          shared and must not be disposed or changed.</para>
///          <para>Implementations derive from <see cref="DefaultProviderVisuals"/>.</para></remarks>
[SupportedOSPlatform("windows")]
public interface IDbProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the provider type, an empty string for the default visuals.</summary>
	public string ProviderKey { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the image of the provider type.</summary>
	/// <param name="size">Source size: 16 or 32.</param>
	/// <param name="dark">Determines if the image for dark themes is returned.</param>
	/// <returns>Returns the image, NULL if the visuals provide none.</returns>
	public Image? GetProviderImage(int size, bool dark);


	/// <summary>Gets the icon key for a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the icon key.</returns>
	public string GetIconKey(ICatalogItem item);


	/// <summary>Gets an image.</summary>
	/// <param name="iconKey">Icon key.</param>
	/// <param name="size">Source size: 16 or 32.</param>
	/// <param name="dark">Determines if the image for dark themes is returned.</param>
	/// <returns>Returns the image, NULL if the visuals provide no image for the key.</returns>
	public Image? GetImage(string iconKey, int size, bool dark);


	/// <summary>Creates an editor for the settings of providers of this type.</summary>
	/// <returns>Returns the editor; the caller disposes it.</returns>
	public IProviderEditor CreateEditor();


	/// <summary>Creates an editor for the options of the provider type (<see cref="DbProviderDescriptor.Options"/>).</summary>
	/// <returns>Returns the editor; the caller disposes it. rqoon calls the method only for provider types with options.</returns>
	public IOptionsEditor CreateOptionsEditor();
}
