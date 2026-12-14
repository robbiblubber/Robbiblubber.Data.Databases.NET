namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class describes an image of a catalog item or provider independent of size and theme.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _CatalogImageSpec
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="visuals">Visuals.</param>
	/// <param name="iconKey">Icon key, NULL for the provider image.</param>
	/// <param name="baseKey">Key of the base kind, NULL if there is none.</param>
	/// <param name="overlay">Icon key of the overlay, NULL for no overlay.</param>
	/// <param name="system">Determines if the image is drawn as a system object.</param>
	/// <param name="badge">Visuals whose provider image is drawn small in the lower right corner, NULL for none.</param>
	public _CatalogImageSpec(IDbProviderVisuals visuals, string? iconKey, string? baseKey, string? overlay, bool system, IDbProviderVisuals? badge = null)
	{
		Visuals = visuals;
		IconKey = iconKey;
		BaseKey = baseKey;
		Overlay = overlay;
		IsSystem = system;
		Badge = badge;
		Key = visuals.ProviderKey + "|" + (iconKey ?? "@provider") + "|" + baseKey + "|" + overlay + (system ? "|system" : "|") +
			  ((badge is null) ? string.Empty : ("|badge:" + badge.ProviderKey));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the visuals.</summary>
	public IDbProviderVisuals Visuals
	{
		get;
	}


	/// <summary>Gets the icon key, NULL for the provider image.</summary>
	public string? IconKey
	{
		get;
	}


	/// <summary>Gets the key of the base kind, NULL if there is none.</summary>
	public string? BaseKey
	{
		get;
	}


	/// <summary>Gets the icon key of the overlay, NULL for no overlay.</summary>
	public string? Overlay
	{
		get;
	}


	/// <summary>Gets the visuals whose provider image is drawn small in the lower right corner, NULL for none.</summary>
	public IDbProviderVisuals? Badge
	{
		get;
	}


	/// <summary>Gets if the image is drawn as a system object.</summary>
	public bool IsSystem
	{
		get;
	}


	/// <summary>Gets the key that identifies the image.</summary>
	public string Key
	{
		get;
	}
}
