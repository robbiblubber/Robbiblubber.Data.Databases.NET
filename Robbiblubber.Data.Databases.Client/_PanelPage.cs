namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class implements the tab of a docked plug-in panel in a SQL window.</summary>
/// <remarks>The control of the panel moves between this tab and the window of the undocked panel (<see cref="_PanelWindow"/>);
///          the tab does not own it.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PanelPage: TabPage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="panel">Panel.</param>
	internal _PanelPage(PlugInPanel panel): base()
	{
		_Panel = panel;
		Name = "_Panel_" + panel.Key;
		Padding = new Padding(0);
		UseVisualStyleBackColor = true;
		_UpdateText();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the panel.</summary>
	internal PlugInPanel _Panel
	{
		get;
	}


	/// <summary>Gets the control of the panel, NULL if it is not on the tab.</summary>
	internal Control? _Content
	{
		get { return ((Controls.Count > 0) ? Controls[0] : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Puts the control of the panel on the tab; a shown tab shows the control when it is in place.</summary>
	/// <param name="control">Control.</param>
	internal void _SetContent(Control control)
	{
		_Redraw._SetContent(this, control);
	}


	/// <summary>Updates the text after the language has changed.</summary>
	internal void _UpdateText()
	{
		Text = _Panel.Text + _ScriptTabControl._BUTTON_SPACE;
		ToolTipText = _Panel.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TabPage                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Without the control of the panel, the tab shows that the panel is being loaded.</remarks>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if(_Content is null) { _Redraw._DrawLoading(this, e.Graphics); }
	}


	/// <inheritdoc/>
	protected override void OnControlRemoved(ControlEventArgs e)
	{
		base.OnControlRemoved(e);
		Invalidate();
	}
}
