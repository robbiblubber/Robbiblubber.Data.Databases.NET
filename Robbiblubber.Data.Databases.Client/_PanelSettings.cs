namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Spellbook;



/// <summary>This class keeps the saved state of a plug-in panel (see <see cref="PlugInPanel"/>); it applies to all SQL windows.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _PanelSettings
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if new windows show the panel, NULL if the user has not shown or hidden it yet.</summary>
	internal bool? _Visible
	{
		get; set;
	}


	/// <summary>Gets or sets if the panel is docked, NULL for the default of the plug-in.</summary>
	internal bool? _Docked
	{
		get; set;
	}


	/// <summary>Gets or sets the position of the tab, NULL for the default of the plug-in.</summary>
	internal PlugInPanelPosition? _Position
	{
		get; set;
	}


	/// <summary>Gets or sets the bounds of the window of the undocked panel, an empty rectangle if it has not been shown yet.</summary>
	internal Rectangle _Bounds
	{
		get; set;
	} = Rectangle.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the state from a section of the settings file.</summary>
	/// <param name="section">Section.</param>
	/// <returns>Returns the state.</returns>
	internal static _PanelSettings _Read(DdnElement section)
	{
		_PanelSettings rval = new();
		if(section.Contains("visible")) { rval._Visible = section.Get("visible", false); }
		if(section.Contains("docked")) { rval._Docked = section.Get("docked", true); }
		if(Enum.TryParse(section.Get("position", string.Empty), out PlugInPanelPosition position) && Enum.IsDefined(position)) { rval._Position = position; }

		Rectangle bounds = new(section.Get("x", 0), section.Get("y", 0), section.Get("width", 0), section.Get("height", 0));
		if((bounds.Width > 0) && (bounds.Height > 0)) { rval._Bounds = bounds; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the state to a section of the settings file.</summary>
	/// <param name="section">Section.</param>
	internal void _Write(DdnElement section)
	{
		if(_Visible is bool visible) { section.Set("visible", visible); }
		if(_Docked is bool docked) { section.Set("docked", docked); }
		if(_Position is PlugInPanelPosition position) { section.Set("position", position.ToString()); }
		if(!_Bounds.IsEmpty)
		{
			section.Set("x", _Bounds.X);
			section.Set("y", _Bounds.Y);
			section.Set("width", _Bounds.Width);
			section.Set("height", _Bounds.Height);
		}
	}
}
