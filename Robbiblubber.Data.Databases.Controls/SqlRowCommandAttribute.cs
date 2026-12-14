namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This attribute marks row commands (<see cref="ISqlRowCommand"/>) for discovery.</summary>
/// <remarks><see cref="SqlRowCommands.Discover(System.Reflection.Assembly)"/> registers the marked classes that implement
///          <see cref="ISqlRowCommand"/> and have a parameterless constructor.</remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class SqlRowCommandAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Key of the provider the command belongs to.</param>
	public SqlRowCommandAttribute(string providerKey): base()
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
