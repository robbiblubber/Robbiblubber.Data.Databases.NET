namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This attribute marks explorer commands (<see cref="ICatalogCommand"/>) for discovery.</summary>
/// <remarks><see cref="CatalogCommands.Discover(System.Reflection.Assembly)"/> registers the marked classes that implement
///          <see cref="ICatalogCommand"/> and have a parameterless constructor.</remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CatalogCommandAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Key of the provider the command belongs to.</param>
	public CatalogCommandAttribute(string providerKey): base()
	{
		ProviderKey = providerKey;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the provider the command belongs to.</summary>
	public string ProviderKey
	{
		get;
	}
}
