namespace Robbiblubber.Data.Databases.PlugIns;

using System.Reflection;
using System.Runtime.Loader;

using Robbiblubber.Localization;



/// <summary>This class represents an assembly in the plug-in list of a <see cref="PlugInManager"/>.</summary>
/// <remarks>Entries come from the plug-in directory of the application or have been added by the user
///          (<see cref="IsUserAdded"/>). Enabling or disabling an entry takes effect when the application starts the next time.</remarks>
public sealed class PlugInEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if the entry is enabled.</summary>
	private bool _Enabled = true;

	/// <summary>Warnings.</summary>
	private readonly List<string> _Warnings = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Full path of the assembly.</param>
	/// <param name="userAdded">Determines if the entry has been added by the user.</param>
	internal PlugInEntry(string path, bool userAdded)
	{
		Path = path;
		IsUserAdded = userAdded;
		Name = System.IO.Path.GetFileNameWithoutExtension(path);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the assembly.</summary>
	public string Path
	{
		get;
	}


	/// <summary>Gets if the entry has been added by the user; otherwise it is in the plug-in directory of the application.</summary>
	public bool IsUserAdded
	{
		get;
	}


	/// <summary>Gets or sets if the entry is enabled.</summary>
	/// <remarks>The change takes effect when the application starts the next time; save it with
	///          <see cref="PlugInManager.Save"/>.</remarks>
	public bool IsEnabled
	{
		get { return _Enabled; }
		set
		{
			_Enabled = value;
			if((!value) && (State == PlugInState.NOT_LOADED)) { State = PlugInState.DISABLED; }
			else if(value && (State == PlugInState.DISABLED)) { State = PlugInState.NOT_LOADED; }
		}
	}


	/// <summary>Gets the state.</summary>
	public PlugInState State
	{
		get; internal set;
	} = PlugInState.NOT_LOADED;


	/// <summary>Gets a message on the state, for example the error, NULL if there is none.</summary>
	public string? Message
	{
		get; internal set;
	}


	/// <summary>Gets the display name: the names of the plug-ins when they have been loaded, otherwise the file name.</summary>
	public string Name
	{
		get; internal set;
	}


	/// <summary>Gets the descriptions of the plug-ins, NULL if there are none.</summary>
	public string? Description
	{
		get; internal set;
	}


	/// <summary>Gets the vendors of the plug-ins, NULL if they have not been loaded.</summary>
	public string? Vendor
	{
		get; internal set;
	}


	/// <summary>Gets the address of a page with help or information on the plug-ins, NULL if there is none.</summary>
	/// <remarks>Only absolute http and https addresses are taken.</remarks>
	public Uri? HelpUrl
	{
		get; internal set;
	}


	/// <summary>Gets the version of the assembly, NULL if it is not known.</summary>
	public Version? Version
	{
		get; internal set;
	}


	/// <summary>Gets the version of the plug-in interface the assembly has been built against, NULL if it is not known or the
	///          assembly does not use the plug-in interface.</summary>
	public Version? InterfaceVersion
	{
		get; internal set;
	}


	/// <summary>Gets the plug-ins of the entry that have been initialized.</summary>
	public IReadOnlyList<IPlugIn> PlugIns
	{
		get; internal set;
	} = [];


	/// <summary>Gets the warnings on the plug-ins, for example shortcuts that have been ignored.</summary>
	public IReadOnlyList<string> Warnings
	{
		get { lock(_Warnings) { return _Warnings.ToArray(); } }
	}


	/// <summary>Gets or sets the load context of the assemblies of the entry, NULL if it has not been loaded.</summary>
	internal AssemblyLoadContext? _Context
	{
		get; set;
	}


	/// <summary>Gets the localized text of the state.</summary>
	public string StateText
	{
		get
		{
			return State switch
			{
				PlugInState.LOADED => "dbplugins:state.loaded".LookUp("Loaded"),
				PlugInState.DISABLED => "dbplugins:state.disabled".LookUp("Disabled"),
				PlugInState.MISSING => "dbplugins:state.missing".LookUp("File not found"),
				PlugInState.INCOMPATIBLE => "dbplugins:state.incompatible".LookUp("Incompatible"),
				PlugInState.FAILED => "dbplugins:state.failed".LookUp("Failed"),
				_ => (IsEnabled ? "dbplugins:state.notloaded".LookUp("Loaded at the next start") : "dbplugins:state.disabled".LookUp("Disabled"))
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if an assembly belongs to the entry, that is, if it has been loaded for its plug-ins.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <returns>Returns TRUE if the assembly belongs to the entry, otherwise FALSE.</returns>
	/// <remarks>Assemblies that the plug-ins share with the application belong to no entry.</remarks>
	public bool Contains(Assembly assembly)
	{
		ArgumentNullException.ThrowIfNull(assembly);
		return ((_Context is not null) && (AssemblyLoadContext.GetLoadContext(assembly) == _Context));
	}


	/// <summary>Adds a warning; a warning that exists already is not added again.</summary>
	/// <param name="text">Text.</param>
	public void AddWarning(string text)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		lock(_Warnings) { if(!_Warnings.Contains(text)) { _Warnings.Add(text); } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
