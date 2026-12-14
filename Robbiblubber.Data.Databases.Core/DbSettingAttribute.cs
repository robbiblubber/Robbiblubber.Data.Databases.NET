namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that describes a provider setting for the client.</summary>
/// <remarks><para>Settings are the public read-write properties of a provider that are saved (see
///          <see cref="DbProviderDescriptor.Settings"/>). The attribute gives a setting a localized text, a description, a group and
///          a position; settings without the attribute are shown with their property name after the others.</para>
///          <para>The text is looked up with <see cref="Symbol"/>, the description with the symbol followed by <c>.description</c>,
///          the texts of enumeration values with the symbol followed by a dot and the value name in lower case.</para></remarks>
/// <example><code>
/// [DbSetting("postgresql:setting.host", "Host", Order = 100, Required = true)]
/// public string Host { get; set; } = "localhost";
/// </code></example>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class DbSettingAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default position of settings.</summary>
	public const int DEFAULT_ORDER = 500;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="symbol">Locale symbol of the text, for example <c>sqlite:setting.file</c>.</param>
	/// <param name="text">Default text.</param>
	public DbSettingAttribute(string symbol, string text): base()
	{
		Symbol = symbol;
		Text = text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the locale symbol of the text.</summary>
	public string Symbol
	{
		get;
	}


	/// <summary>Gets the default text.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets or sets the default description, NULL for none.</summary>
	public string? Description
	{
		get; set;
	}


	/// <summary>Gets or sets the locale symbol of the group, NULL for the main group.</summary>
	public string? Group
	{
		get; set;
	}


	/// <summary>Gets or sets the default text of the group.</summary>
	public string? GroupText
	{
		get; set;
	}


	/// <summary>Gets or sets the position; settings are shown in ascending order.</summary>
	public int Order
	{
		get; set;
	} = DEFAULT_ORDER;


	/// <summary>Gets or sets the editor.</summary>
	public DbSettingEditor Editor
	{
		get; set;
	} = DbSettingEditor.DEFAULT;


	/// <summary>Gets or sets the file filter for <see cref="DbSettingEditor.FILE"/>, in the format of file dialogs, for example
	///          <c>SQLite|*.db;*.sqlite|*|*.*</c>.</summary>
	public string? Filter
	{
		get; set;
	}


	/// <summary>Gets or sets the name of the method that returns the suggestions of a <see cref="DbSettingEditor.CHOICE"/> setting.</summary>
	/// <remarks>A public static method of the provider or options type without parameters that returns
	///          <see cref="IEnumerable{T}"/> of <see cref="string"/>, for example the names of the installed drivers. It is called each
	///          time the list is opened; exceptions are treated as an empty list.</remarks>
	public string? Choices
	{
		get; set;
	}


	/// <summary>Gets or sets if the setting must not be empty.</summary>
	public bool Required
	{
		get; set;
	}


	/// <summary>Gets or sets if the setting is not shown by the client.</summary>
	public bool Hidden
	{
		get; set;
	}


	/// <summary>Gets or sets if the setting goes into the connection string.</summary>
	/// <remarks>Settings of the connection do not apply while <see cref="IDbProvider.EnhancedConnectionString"/> is set; the
	///          connection dialog hides them in its connection string mode. Settings that only concern the client or the session,
	///          such as the name, the history or the output of the server, set it to FALSE. The default is TRUE.</remarks>
	public bool Connection
	{
		get; set;
	} = true;
}
