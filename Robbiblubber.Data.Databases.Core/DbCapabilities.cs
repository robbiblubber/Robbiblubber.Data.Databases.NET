namespace Robbiblubber.Data.Databases;



/// <summary>This class provides methods to ask providers for capabilities (<see cref="IDbCapabilities"/>).</summary>
public static class DbCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a provider has a capability.</summary>
	/// <param name="provider">Provider, NULL for none.</param>
	/// <param name="capability">Key of the capability.</param>
	/// <returns>Returns TRUE if the provider has the capability, does not implement <see cref="IDbCapabilities"/> or is NULL,
	///          otherwise returns FALSE.</returns>
	public static bool Supports(IDbProvider? provider, string capability)
	{
		ArgumentException.ThrowIfNullOrEmpty(capability);

		return ((provider as IDbCapabilities)?.Supports(capability) ?? true);
	}


	/// <summary>Gets if the provider of the catalog of an item has a capability.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="capability">Key of the capability.</param>
	/// <returns>Returns TRUE if the provider has the capability or does not implement <see cref="IDbCapabilities"/>, otherwise
	///          returns FALSE.</returns>
	public static bool Supports(ICatalogItem item, string capability)
	{
		ArgumentNullException.ThrowIfNull(item);

		return Supports(item.Catalog.Provider, capability);
	}
}
