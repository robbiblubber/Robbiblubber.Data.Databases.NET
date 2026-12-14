namespace Robbiblubber.Data.Databases.Client;

using Robbiblubber.Localization;



/// <summary>This part of the SQL window shows available updates: Help &gt; Check for Updates (or Install Update when an update
///          is available) and a link in the status bar.</summary>
internal sealed partial class _SqlWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	
	/// <summary>Gap between the update link and the connection in the status bar, in logical units.</summary>
	private const int _UPDATE_GAP = 16;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Help &gt; Check for Updates / Install Update.</summary>
	private readonly ToolStripMenuItem _MenuHelpUpdate = new() { Name = "_MenuHelpUpdate", Image = Properties.Resources._MenuHelpUpdate };

	/// <summary>Separator after the update menu item.</summary>
	private readonly ToolStripSeparator _MenuHelpSepUpdate = new() { Name = "_MenuHelpSepUpdate" };

	/// <summary>Link to the available update in the status bar.</summary>
	private readonly ToolStripStatusLabel _LabelUpdate = new() { Name = "_LabelUpdate", IsLink = true, Visible = false };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the update menu item and the status bar link and follows the update checks.</summary>
	private void _InitUpdates()
	{
		_MenuHelpUpdate.Click += _MenuHelpUpdate_Click;
		int index = Math.Max(0, _MenuHelp.DropDownItems.IndexOf(_MenuHelpFeedback));
		_MenuHelp.DropDownItems.Insert(index, _MenuHelpSepUpdate);
		_MenuHelp.DropDownItems.Insert(index, _MenuHelpUpdate);

		_LabelUpdate.Margin = new(_LabelUpdate.Margin.Left, _LabelUpdate.Margin.Top, LogicalToDeviceUnits(_UPDATE_GAP), _LabelUpdate.Margin.Bottom);
		_LabelUpdate.Click += _LabelUpdate_Click;
		_StatusMain.Items.Insert(Math.Max(0, _StatusMain.Items.IndexOf(_LabelConnection)), _LabelUpdate);

		_Updater._Changed += _Updater_Changed;
		_UpdateUpdateTexts();
	}


	/// <summary>Stops following the update checks.</summary>
	private void _ReleaseUpdates()
	{
		_Updater._Changed -= _Updater_Changed;
	}


	/// <summary>Updates the texts of the update menu item and the status bar link.</summary>
	private void _UpdateUpdateTexts()
	{
		bool available = _Updater._IsAvailable;
		_MenuHelpUpdate.Text = (available ? "rqoon:menu.help.installupdate".LookUp("Install &Update…") : "rqoon:menu.help.checkupdates".LookUp("Check for &Updates…"));

		_LabelUpdate.Visible = available;
		if(!available) return;

		string version = _Updater._Format(_Updater._Current!._AvailableVersion);
		_LabelUpdate.Text = ((_Settings._AutoUpdate && _Settings._UpdatePending) ? "rqoon:update.status.pending".LookUp("Update $VERSION at the next start", ("VERSION", version))
																				  : "rqoon:update.status.available".LookUp("Update $VERSION available", ("VERSION", version)));
		_LabelUpdate.ToolTipText = "rqoon:update.status.tooltip".LookUp("Install the update now");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of Help &gt; Check for Updates: installs the available update or checks for updates.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuHelpUpdate_Click(object? sender, EventArgs e)
	{
		if(_Updater._IsAvailable) { _Updater._Offer(this); }
		else { _Updater._CheckNow(this); }
	}


	/// <summary>Handles the Click event of the update link in the status bar.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _LabelUpdate_Click(object? sender, EventArgs e)
	{
		_Updater._Offer(this);
	}


	/// <summary>Handles the Changed event of the updater: shows the result of the check.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Updater_Changed(object? sender, EventArgs e)
	{
		if(IsDisposed) return;
		_UpdateUpdateTexts();
	}
}
