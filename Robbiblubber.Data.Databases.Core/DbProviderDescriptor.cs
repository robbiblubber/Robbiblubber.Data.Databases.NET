namespace Robbiblubber.Data.Databases;

using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;



/// <summary>This class describes a provider type: it identifies the type, tells if it can be used and creates providers.</summary>
/// <remarks><para>Every DBMS implementation has one descriptor class with a <see cref="DbProviderAttribute"/>. Descriptors are
///          registered with <see cref="DbProviders"/>, explicitly or by discovery. Most implementations derive from
///          <see cref="DbProviderDescriptor{T}"/>.</para>
///          <para>The descriptor is the place for information about the provider type that is needed before a provider exists,
///          such as the SQL language and availability, and it creates the interpreter.</para></remarks>
public abstract class DbProviderDescriptor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of help page names: a file name without extension, optionally followed by an anchor.</summary>
	private static readonly Regex _HelpPagePattern = new(@"\A[A-Za-z0-9_-]+(#[A-Za-z0-9_-]+)?\z", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings, NULL if they have not been read yet.</summary>
	private IReadOnlyList<DbProviderSetting>? _Settings = null;

	/// <summary>Lock for the options.</summary>
	private readonly object _OptionsLock = new();

	/// <summary>Options, NULL if the provider type has none or they have not been created yet.</summary>
	private DbOptions? _Options = null;

	/// <summary>Determines if the options have been created.</summary>
	private bool _OptionsCreated = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>Key and display name are taken from the <see cref="DbProviderAttribute"/> of the concrete type.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the concrete type has no <see cref="DbProviderAttribute"/>.</exception>
	protected DbProviderDescriptor()
	{
		DbProviderAttribute attr = GetType().GetCustomAttribute<DbProviderAttribute>(false) ??
								   throw new InvalidOperationException($"Descriptor {GetType().FullName} has no DbProvider attribute.");

		Key = attr.Key;
		DisplayName = attr.DisplayName;
		Vendor = (string.IsNullOrWhiteSpace(attr.Vendor) ? null : attr.Vendor);
		Description = (string.IsNullOrWhiteSpace(attr.Description) ? null : attr.Description);
		if(Uri.TryCreate(attr.HelpUrl, UriKind.Absolute, out Uri? url) && ((url.Scheme == Uri.UriSchemeHttp) || (url.Scheme == Uri.UriSchemeHttps))) { HelpUrl = url; }
		if(IsHelpPage(attr.HelpPage)) { HelpPage = attr.HelpPage; }
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>Used for descriptors without <see cref="DbProviderAttribute"/>, such as the descriptor of unknown providers.</remarks>
	/// <param name="key">Provider key.</param>
	/// <param name="displayName">Display name.</param>
	internal DbProviderDescriptor(string key, string displayName)
	{
		Key = key;
		DisplayName = displayName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider key.</summary>
	/// <remarks>The key is saved with the configuration and identifies the provider type when it is loaded.</remarks>
	public string Key
	{
		get;
	}


	/// <summary>Gets the display name.</summary>
	/// <remarks>Display names are product names, for example <c>PostgreSQL</c>, and are not localized.</remarks>
	public string DisplayName
	{
		get;
	}


	/// <summary>Gets the vendor of the provider, NULL if it is not known.</summary>
	/// <remarks>The default is <see cref="DbProviderAttribute.Vendor"/>.</remarks>
	public virtual string? Vendor
	{
		get;
	}


	/// <summary>Gets a description of the provider, NULL for none.</summary>
	/// <remarks>The default is <see cref="DbProviderAttribute.Description"/>.</remarks>
	public virtual string? Description
	{
		get;
	}


	/// <summary>Gets the address of a page with help on the provider, NULL for none.</summary>
	/// <remarks>The default is <see cref="DbProviderAttribute.HelpUrl"/> if it is an absolute http or https address.</remarks>
	public virtual Uri? HelpUrl
	{
		get;
	}


	/// <summary>Gets the page of the provider in the help of the application, NULL for none.</summary>
	/// <remarks>The default is <see cref="DbProviderAttribute.HelpPage"/> if it is a valid page name (<see cref="IsHelpPage"/>). An
	///          application that has this page in its help shows it instead of calling <see cref="ShowHelp"/>.</remarks>
	public virtual string? HelpPage
	{
		get;
	}


	/// <summary>Gets if the provider has help; then rqoon lists it in Help &gt; Help On.</summary>
	/// <remarks>The default is TRUE if there is a help page (<see cref="HelpUrl"/>); providers that override <see cref="ShowHelp"/>
	///          to show their own help override it as well. rqoon also lists providers whose <see cref="HelpPage"/> it has.</remarks>
	public virtual bool ProvidesHelp
	{
		get { return (HelpUrl is not null); }
	}


	/// <summary>Gets the provider type.</summary>
	public abstract Type ProviderType
	{
		get;
	}


	/// <summary>Gets the SQL language of the DBMS.</summary>
	/// <remarks>The language is stateless and shared by all providers of this type; it is available without a connection.</remarks>
	public abstract ISqlLanguage Language
	{
		get;
	}


	/// <summary>Gets the settings of the provider type in the order they are shown.</summary>
	/// <remarks>Settings are the public read-write properties of the provider type that are saved; see
	///          <see cref="DbSettingAttribute"/>.</remarks>
	public IReadOnlyList<DbProviderSetting> Settings
	{
		get { return (_Settings ??= DbProviderSetting._GetAll(ProviderType)); }
	}


	/// <summary>Gets the options of the provider type, NULL if it has none.</summary>
	/// <remarks><para>Options apply to all providers of the type, for example how plans are explained; rqoon shows them on a tab of
	///          its settings window in windows of connections of this type. The options are created with
	///          <see cref="_CreateOptions"/> when they are used first and loaded from <see cref="DbOptionsStore"/> (section
	///          <see cref="DbOptionsStore.PROVIDERS"/>, element <see cref="Key"/>).</para>
	///          <para>Interpreters and providers read the options when they need them, so that changes apply to running
	///          connections.</para></remarks>
	public DbOptions? Options
	{
		get
		{
			lock(_OptionsLock)
			{
				if(!_OptionsCreated)
				{
					_OptionsCreated = true;
					_Options = _CreateOptions();
					if(_Options is not null) { DbOptionsStore.Load(_Options, DbOptionsStore.PROVIDERS, Key); }
				}
				return _Options;
			}
		}
	}


	/// <summary>Gets if providers of this type can be used.</summary>
	/// <remarks>Providers that are not available are shown, but cannot be opened, for example when a driver or a client library
	///          is missing or the platform is not supported. The default implementation returns TRUE.</remarks>
	public virtual bool IsAvailable
	{
		get { return true; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the options of the provider type.</summary>
	/// <returns>Returns new options with default values, NULL if the provider type has no options.</returns>
	/// <remarks>The method is called once, when <see cref="Options"/> is used first. The default implementation returns NULL.</remarks>
	protected virtual DbOptions? _CreateOptions()
	{
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a text is a valid help page name: a file name without extension of letters, digits, hyphens and underscores,
	///          optionally followed by <c>#</c> and an anchor of the same characters, for example <c>provider-oracle</c> or
	///          <c>plugins#csv</c>.</summary>
	/// <param name="page">Text.</param>
	/// <returns>Returns TRUE if the text is a valid page name, otherwise FALSE.</returns>
	public static bool IsHelpPage(string? page)
	{
		return ((page is not null) && _HelpPagePattern.IsMatch(page));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new provider of this type with default settings.</summary>
	/// <returns>Returns the provider.</returns>
	public abstract IDbProvider Create();


	/// <summary>Creates an interpreter for a provider.</summary>
	/// <remarks>Every connection window and every shell session has its own interpreter. The default implementation creates a
	///          <see cref="SqlInterpreter"/>; DBMS implementations override this method if they need their own interpreter, for
	///          example to show server messages.</remarks>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the interpreter.</returns>
	public virtual ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new SqlInterpreter(provider);
	}


	/// <summary>Shows the help of the provider.</summary>
	/// <returns>Returns TRUE if the help has been shown, FALSE if the provider has no help.</returns>
	/// <remarks>The application calls this method when the user chooses "Show Help" for the provider in Tools &gt; Plug-Ins or its
	///          entry in Help &gt; Help On (<see cref="ProvidesHelp"/>). The default implementation opens <see cref="HelpUrl"/> in the
	///          browser and returns FALSE if there is none; DBMS implementations override it to show their own help. Exceptions are
	///          shown to the user.</remarks>
	public virtual bool ShowHelp()
	{
		if(HelpUrl is null) { return false; }

		Process.Start(new ProcessStartInfo(HelpUrl.AbsoluteUri) { UseShellExecute = true })?.Dispose();
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return DisplayName;
	}
}
