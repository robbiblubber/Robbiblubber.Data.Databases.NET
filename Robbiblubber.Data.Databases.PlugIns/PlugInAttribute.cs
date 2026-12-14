namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class implements an attribute that marks a plug-in class for <see cref="PlugInManager"/>.</summary>
/// <remarks>Only classes with this attribute are loaded. They implement <see cref="IPlugIn"/> and have a public parameterless
///          constructor.</remarks>
/// <example><code>
/// [PlugIn("GUID Tools", "robbiblubber.org", Description = "Creates GUIDs and unique strings.", HelpUrl = "https://robbiblubber.org")]
/// public sealed class GuidPlugIn: IPlugIn
/// { ... }
/// </code></example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class PlugInAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Display name of the plug-in.</param>
	/// <param name="vendor">Vendor of the plug-in.</param>
	public PlugInAttribute(string name, string vendor): base()
	{
		Name = name;
		Vendor = vendor;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the display name of the plug-in.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the vendor of the plug-in.</summary>
	public string Vendor
	{
		get;
	}


	/// <summary>Gets or sets a description of the plug-in.</summary>
	public string? Description
	{
		get; set;
	}


	/// <summary>Gets or sets the address of a page with help or information on the plug-in (http or https), NULL for none.</summary>
	/// <remarks>The default implementation of <see cref="IPlugIn.ShowHelp"/> opens the page.</remarks>
	public string? HelpUrl
	{
		get; set;
	}


	/// <summary>Gets or sets the page of the plug-in in the help of the application, NULL for none.</summary>
	/// <remarks>The page is a file name without extension, optionally followed by <c>#</c> and an anchor, for example
	///          <c>plugins#csv</c>; names consist of letters, digits, hyphens and underscores. rqoon looks the page up in its help
	///          folder (<c>help\&lt;language&gt;\plugins.html</c>) and shows it instead of calling <see cref="IPlugIn.ShowHelp"/> if
	///          it exists. Invalid names are ignored.</remarks>
	public string? HelpPage
	{
		get; set;
	}
}
