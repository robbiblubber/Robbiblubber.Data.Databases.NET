namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that marks a provider descriptor for <see cref="DbProviders.Discover(IEnumerable{Type})"/>.</summary>
/// <remarks>Only descriptor classes with this attribute are registered by discovery. They derive from
///          <see cref="DbProviderDescriptor"/> and have a public parameterless constructor.</remarks>
/// <example><code>
/// [DbProvider("postgresql", "PostgreSQL", Vendor = "robbiblubber.org", Description = "PostgreSQL databases.", HelpUrl = "https://www.postgresql.org/docs/",
///             HelpPage = "provider-postgresql")]
/// public sealed class PostgreSqlProviderDescriptor: DbProviderDescriptor&lt;PostgreSqlProvider&gt;
/// { ... }
///
/// DbProviders.Discover(typeof(PostgreSqlProviderDescriptor).Assembly);
/// </code></example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DbProviderAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Provider key. Keys consist of lower case letters, digits, dots and hyphens.</param>
	/// <param name="displayName">Display name.</param>
	public DbProviderAttribute(string key, string displayName): base()
	{
		Key = key;
		DisplayName = displayName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider key.</summary>
	/// <remarks>The key is saved with the configuration and identifies the provider type when it is loaded. It is also the
	///          prefix of DBMS-specific catalog kinds and of the language table symbols of the implementation.</remarks>
	public string Key
	{
		get;
	}


	/// <summary>Gets the display name.</summary>
	public string DisplayName
	{
		get;
	}


	/// <summary>Gets or sets the vendor of the provider, NULL if it is not known.</summary>
	public string? Vendor
	{
		get; set;
	}


	/// <summary>Gets or sets a description of the provider, NULL for none.</summary>
	public string? Description
	{
		get; set;
	}


	/// <summary>Gets or sets the address of a page with help on the provider (http or https), NULL for none.</summary>
	/// <remarks>The default implementation of <see cref="DbProviderDescriptor.ShowHelp"/> opens the page.</remarks>
	public string? HelpUrl
	{
		get; set;
	}


	/// <summary>Gets or sets the page of the provider in the help of the application, NULL for none.</summary>
	/// <remarks>The page is a file name without extension, optionally followed by <c>#</c> and an anchor, for example
	///          <c>provider-oracle</c>; names consist of letters, digits, hyphens and underscores. rqoon looks the page up in its help
	///          folder (<c>help\&lt;language&gt;\provider-oracle.html</c>) and shows it instead of <see cref="HelpUrl"/> if it exists.
	///          Invalid names are ignored.</remarks>
	public string? HelpPage
	{
		get; set;
	}


	/// <summary>Gets or sets if the provider is optional.</summary>
	/// <remarks>Optional providers are registered by <see cref="DbProviderLoader"/> only if the application directory contains a
	///          marker file named after the key, for example <c>jdbc.provider</c> (<see cref="DbProviderLoader.MARKER_EXTENSION"/>). An
	///          installer creates the file for the providers the user has chosen. <see cref="DbProviders.Discover(IEnumerable{Type})"/>
	///          registers optional providers like the others.</remarks>
	public bool Optional
	{
		get; set;
	}
}
