namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements an attribute that marks provider visuals for <see cref="DbProviderVisuals.Discover(IEnumerable{Type})"/>.</summary>
/// <remarks>Only classes with this attribute are registered by discovery. They implement <see cref="IDbProviderVisuals"/> and have a
///          public parameterless constructor.</remarks>
/// <example><code>
/// [DbProviderVisuals("postgresql")]
/// public sealed class PostgreSqlVisuals: DefaultProviderVisuals
/// { ... }
///
/// DbProviderVisuals.Discover(typeof(PostgreSqlVisuals).Assembly);
/// </code></example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DbProviderVisualsAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Provider key.</param>
	public DbProviderVisualsAttribute(string providerKey): base()
	{
		ProviderKey = providerKey;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider key.</summary>
	public string ProviderKey
	{
		get;
	}
}
