namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog Tools &gt; Plug-Ins: the plug-ins and the providers that have been loaded.</summary>
/// <remarks><para>The tab "Plug-Ins" lists the assemblies in the plug-in directory of rqoon and the assemblies the user has added,
///          with name, vendor, version, state and file. The check box enables or disables an entry; "Add…" adds an assembly from
///          anywhere, "Remove" removes an added one. Changes are saved at once and take effect when rqoon (or the shell) starts the
///          next time.</para>
///          <para>The tab "Providers" lists the registered providers (<see cref="DbProviders.All"/>) with name, key, vendor, version,
///          state and file.</para>
///          <para>Below each list, the selected entry shows its error, otherwise its description, then its warnings (for example
///          shortcuts that have been ignored) and its path. "Show Help" (button, context menu or F1) shows the page of the plug-ins
///          of the selected entry or of the selected provider in the help of rqoon, otherwise it calls <see cref="IPlugIn.ShowHelp"/>
///          or <see cref="DbProviderDescriptor.ShowHelp"/> (see <see cref="_Help"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PlugInsDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Plug-in list.</summary>
	private readonly PlugInManager _Manager;

	/// <summary>Tabs.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };

	/// <summary>Tab of the plug-ins.</summary>
	private readonly TabPage _PagePlugIns = new() { Padding = new Padding(8), UseVisualStyleBackColor = true };

	/// <summary>Tab of the providers.</summary>
	private readonly TabPage _PageProviders = new() { Padding = new Padding(8), UseVisualStyleBackColor = true };

	/// <summary>Hint at the top of the plug-ins.</summary>
	private readonly Label _LabelHint = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8), MaximumSize = new Size(640, 0) };

	/// <summary>Plug-in list.</summary>
	private readonly ListView _List = new() { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, MultiSelect = false,
											   HideSelection = false, Margin = new Padding(0) };

	/// <summary>Details of the selected plug-in entry.</summary>
	private readonly Label _LabelDetails = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Hint at the top of the providers.</summary>
	private readonly Label _LabelProviderHint = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8), MaximumSize = new Size(640, 0) };

	/// <summary>Provider list.</summary>
	private readonly ListView _ProviderList = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
													   HideSelection = false, Margin = new Padding(0) };

	/// <summary>Details of the selected provider.</summary>
	private readonly Label _LabelProviderDetails = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Context menu of the lists.</summary>
	private readonly ContextMenuStrip _Menu = new();

	/// <summary>Show Help item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuHelp = new() { Name = "_MenuHelpShowHelp", ShortcutKeyDisplayString = "F1" };

	/// <summary>Add button.</summary>
	private readonly Button _ButtonAdd = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Remove button.</summary>
	private readonly Button _ButtonRemove = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Show Help button.</summary>
	private readonly Button _ButtonHelp = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Close button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(0) };

	/// <summary>Determines if the list is being filled, so check changes are not saved.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="manager">Plug-in list.</param>
	internal _PlugInsDialog(PlugInManager manager): base()
	{
		_Manager = manager;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(840, 420);
		MinimumSize = new Size(500, 320);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);

		Text = "rqoon:plugins.title".LookUp("Plug-Ins");
		_PagePlugIns.Text = "rqoon:plugins.tab".LookUp("Plug-Ins");
		_PageProviders.Text = "rqoon:providers.tab".LookUp("Providers");
		_LabelHint.Text = "rqoon:plugins.hint".LookUp("Plug-ins in $DIR and the assemblies added here are loaded when rqoon or the shell starts. Changes take effect at the next start.",
													  ("DIR", _Manager.Directory));
		_LabelProviderHint.Text = "rqoon:providers.hint".LookUp("Providers in $DIR are loaded when rqoon or the shell starts.", ("DIR", AppContext.BaseDirectory));
		_ButtonAdd.Text = "rqoon:plugins.add".LookUp("&Add…");
		_ButtonRemove.Text = "rqoon:plugins.remove".LookUp("&Remove");
		_ButtonHelp.Text = _MenuHelp.Text = "rqoon:plugins.showhelp".LookUp("Show &Help…");
		_ButtonClose.Text = "rqoon:dialog.close".LookUp("Close");

		_List.Columns.Add("rqoon:plugins.name".LookUp("Name"), 200);
		_List.Columns.Add("rqoon:plugins.vendor".LookUp("Vendor"), 130);
		_List.Columns.Add("rqoon:plugins.version".LookUp("Version"), 70);
		_List.Columns.Add("rqoon:plugins.state".LookUp("State"), 150);
		_List.Columns.Add("rqoon:plugins.file".LookUp("File"), 240);

		_ProviderList.Columns.Add("rqoon:plugins.name".LookUp("Name"), 140);
		_ProviderList.Columns.Add("rqoon:providers.key".LookUp("Key"), 80);
		_ProviderList.Columns.Add("rqoon:plugins.vendor".LookUp("Vendor"), 130);
		_ProviderList.Columns.Add("rqoon:plugins.version".LookUp("Version"), 70);
		_ProviderList.Columns.Add("rqoon:plugins.state".LookUp("State"), 110);
		_ProviderList.Columns.Add("rqoon:plugins.file".LookUp("File"), 240);

		_PagePlugIns.Controls.Add(_CreatePageLayout(_LabelHint, _List, _LabelDetails));
		_PageProviders.Controls.Add(_CreatePageLayout(_LabelProviderHint, _ProviderList, _LabelProviderDetails));
		_Tabs.TabPages.AddRange([_PagePlugIns, _PageProviders]);

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
										  Margin = new Padding(12, 0, 0, 0), Padding = new Padding(0, 24, 0, 0) };
		buttons.Controls.AddRange([_ButtonAdd, _ButtonRemove, _ButtonHelp, _ButtonClose]);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.Controls.Add(_Tabs, 0, 0);
		layout.Controls.Add(buttons, 1, 0);
		Controls.Add(layout);

		CancelButton = _ButtonClose;

		_DarkImages._Set(_MenuHelp, "_MenuHelpShowHelp");
		_Menu.Items.Add(_MenuHelp);
		_List.ContextMenuStrip = _ProviderList.ContextMenuStrip = _Menu;

		_List.ItemChecked += _List_ItemChecked;
		_List.SelectedIndexChanged += _List_SelectedIndexChanged;
		_ProviderList.SelectedIndexChanged += _List_SelectedIndexChanged;
		_Tabs.SelectedIndexChanged += _List_SelectedIndexChanged;
		_Menu.Opening += _Menu_Opening;
		_MenuHelp.Click += _ButtonHelp_Click;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
		_ButtonHelp.Click += _ButtonHelp_Click;

		_Fill(null);
		_FillProviders();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the rows of the plug-in list: name, vendor, version, state and file; for tests.</summary>
	internal IReadOnlyList<string[]> _Rows
	{
		get { return _GetRows(_List); }
	}


	/// <summary>Gets the rows of the provider list: name, key, vendor, version, state and file; for tests.</summary>
	internal IReadOnlyList<string[]> _ProviderRows
	{
		get { return _GetRows(_ProviderList); }
	}


	/// <summary>Gets the text of the details of the selected entry on the selected tab; for tests.</summary>
	internal string _DetailsText
	{
		get { return (_ProvidersSelected ? _LabelProviderDetails.Text : _LabelDetails.Text); }
	}


	/// <summary>Gets if "Remove" is enabled; for tests.</summary>
	internal bool _CanRemove
	{
		get { return _ButtonRemove.Enabled; }
	}


	/// <summary>Gets if "Show Help" is enabled; for tests.</summary>
	internal bool _CanShowHelp
	{
		get { return _ButtonHelp.Enabled; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Adds an assembly to the list and saves it.</summary>
	/// <param name="path">Path of the assembly.</param>
	/// <returns>Returns TRUE if the list has been saved, FALSE if saving has failed; the error has been shown.</returns>
	internal bool _Add(string path)
	{
		PlugInEntry entry = _Manager.Add(path);
		entry.IsEnabled = true;
		bool rval = _Save();
		_Fill(entry);
		return rval;
	}


	/// <summary>Removes the selected entry, if the user has added it, and saves the list.</summary>
	/// <returns>Returns TRUE if an entry has been removed, otherwise FALSE.</returns>
	internal bool _RemoveSelected()
	{
		if((_Selected is not PlugInEntry entry) || (!_Manager.Remove(entry))) { return false; }

		_Save();
		_Fill(null);
		return true;
	}


	/// <summary>Enables or disables an entry and saves the list.</summary>
	/// <param name="index">Index of the entry in the list.</param>
	/// <param name="enabled">Determines if the entry is enabled.</param>
	internal void _SetEnabled(int index, bool enabled)
	{
		ListViewItem item = _List.Items[index];
		item.Checked = enabled;
		_List_ItemChecked(_List, new ItemCheckedEventArgs(item));
	}


	/// <summary>Selects an entry; for tests.</summary>
	/// <param name="index">Index of the entry in the list.</param>
	/// <param name="providers">Determines if the entry is selected in the provider list, which is shown.</param>
	internal void _Select(int index, bool providers = false)
	{
		_Tabs.SelectedTab = (providers ? _PageProviders : _PagePlugIns);

		ListView list = (providers ? _ProviderList : _List);
		list.SelectedIndices.Clear();
		list.SelectedIndices.Add(index);
	}


	/// <summary>Shows the help of the selected plug-in entry or provider.</summary>
	/// <returns>Returns TRUE if the help has been shown, otherwise FALSE; the reason has been shown.</returns>
	/// <remarks>For a plug-in entry, its plug-ins are tried until one shows its help (<see cref="_Help._ShowHelp(IPlugIn)"/>).</remarks>
	internal bool _ShowHelp()
	{
		string name;
		bool rval;

		try
		{
			if(_ProvidersSelected)
			{
				if(_SelectedProvider is not DbProviderDescriptor provider) { return false; }

				name = provider.DisplayName;
				rval = _Help._ShowHelp(provider);
			}
			else
			{
				if(_Selected is not PlugInEntry entry) { return false; }

				name = entry.Name;
				if((entry.PlugIns.Count == 0) && (entry.HelpUrl is Uri url))
				{
					// the address comes from the attributes of the plug-in, read without loading it
					Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
					return true;
				}
				if(entry.PlugIns.Count == 0)
				{
					_ShowMessage("rqoon:plugins.helpnotloaded".LookUp("The help of \"$NAME\" is available when the plug-in has been loaded.", ("NAME", name)));
					return false;
				}
				rval = entry.PlugIns.Any(m => _Help._ShowHelp(m));
			}
		}
		catch(Exception ex)
		{
			_Program._ShowError(this, "rqoon:plugins.helpfailed".LookUp("The help could not be shown: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}

		if(!rval) { _ShowMessage("rqoon:plugins.nohelp".LookUp("\"$NAME\" has no help.", ("NAME", name))); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if the provider tab is selected.</summary>
	private bool _ProvidersSelected
	{
		get { return (_Tabs.SelectedTab == _PageProviders); }
	}


	/// <summary>Gets the selected plug-in entry, NULL if none is selected.</summary>
	private PlugInEntry? _Selected
	{
		get { return ((_List.SelectedItems.Count > 0) ? (_List.SelectedItems[0].Tag as PlugInEntry) : null); }
	}


	/// <summary>Gets the selected provider, NULL if none is selected.</summary>
	private DbProviderDescriptor? _SelectedProvider
	{
		get { return ((_ProviderList.SelectedItems.Count > 0) ? (_ProviderList.SelectedItems[0].Tag as DbProviderDescriptor) : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates the layout of a tab: hint, list and details.</summary>
	/// <param name="hint">Hint.</param>
	/// <param name="list">List.</param>
	/// <param name="details">Details.</param>
	/// <returns>Returns the layout.</returns>
	private static TableLayoutPanel _CreatePageLayout(Label hint, ListView list, Label details)
	{
		TableLayoutPanel rval = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
		rval.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		rval.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		rval.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		rval.RowStyles.Add(new RowStyle(SizeType.Absolute, (details.Font.Height * 4) + 12));
		rval.Controls.Add(hint, 0, 0);
		rval.Controls.Add(list, 0, 1);
		rval.Controls.Add(details, 0, 2);
		return rval;
	}


	/// <summary>Gets the rows of a list.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the texts of the rows.</returns>
	private static IReadOnlyList<string[]> _GetRows(ListView list)
	{
		return list.Items.Cast<ListViewItem>().Select(m => m.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(n => n.Text).ToArray()).ToArray();
	}


	/// <summary>Gets the file of the assembly of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the path, empty if it is not known.</returns>
	private static string _GetFile(DbProviderDescriptor provider)
	{
		try
		{
			return provider.GetType().Assembly.Location;
		}
		catch(NotSupportedException) { return string.Empty; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Fills the plug-in list with the entries.</summary>
	/// <param name="select">Entry to select, NULL to keep the selection.</param>
	private void _Fill(PlugInEntry? select)
	{
		select ??= _Selected;
		_Filling = true;
		_List.BeginUpdate();
		try
		{
			_List.Items.Clear();
			foreach(PlugInEntry i in _Manager.Entries)
			{
				ListViewItem item = new([i.Name, (i.Vendor ?? string.Empty), (i.Version?.ToString(3) ?? string.Empty), i.StateText, i.Path]) { Tag = i, Checked = i.IsEnabled };
				if((i.State is PlugInState.FAILED or PlugInState.INCOMPATIBLE or PlugInState.MISSING) && i.IsEnabled) { item.ForeColor = Color.Firebrick; }
				_List.Items.Add(item);
				if(i == select) { item.Selected = true; }
			}
		}
		finally
		{
			_List.EndUpdate();
			_Filling = false;
		}

		if((_List.SelectedItems.Count == 0) && (_List.Items.Count > 0)) { _List.Items[0].Selected = true; }
		_UpdateDetails();
	}


	/// <summary>Fills the provider list with the registered providers.</summary>
	private void _FillProviders()
	{
		_Filling = true;
		_ProviderList.BeginUpdate();
		try
		{
			_ProviderList.Items.Clear();
			foreach(DbProviderDescriptor i in DbProviders.All)
			{
				string state = (i.IsAvailable ? "rqoon:providers.available".LookUp("Available") : "rqoon:providers.notavailable".LookUp("Not available"));
				ListViewItem item = new([i.DisplayName, i.Key, (i.Vendor ?? string.Empty), (i.GetType().Assembly.GetName().Version?.ToString(3) ?? string.Empty), state,
										 _GetFile(i)]) { Tag = i };
				if(!i.IsAvailable) { item.ForeColor = Color.Firebrick; }
				_ProviderList.Items.Add(item);
			}
		}
		finally
		{
			_ProviderList.EndUpdate();
			_Filling = false;
		}

		if(_ProviderList.Items.Count > 0) { _ProviderList.Items[0].Selected = true; }
		_UpdateDetails();
	}


	/// <summary>Updates the details of the selected entries and the buttons.</summary>
	private void _UpdateDetails()
	{
		PlugInEntry? entry = _Selected;
		DbProviderDescriptor? provider = _SelectedProvider;

		_ButtonAdd.Enabled = (!_ProvidersSelected);
		_ButtonRemove.Enabled = ((!_ProvidersSelected) && (entry?.IsUserAdded ?? false));
		_ButtonHelp.Enabled = (_ProvidersSelected ? (provider is not null) : (entry is not null));

		if(provider is null)
		{
			_LabelProviderDetails.Text = ((_ProviderList.Items.Count == 0) ? "rqoon:providers.empty".LookUp("No providers are installed.") : string.Empty);
		}
		else
		{
			string file = _GetFile(provider);
			_LabelProviderDetails.Text = string.Join("\n", new[] { provider.Description, file }.Where(m => !string.IsNullOrEmpty(m)));
		}

		if(entry is null)
		{
			_LabelDetails.Text = ((_List.Items.Count == 0) ? "rqoon:plugins.empty".LookUp("No plug-ins are installed.") : string.Empty);
			return;
		}

		string text = string.Join("\n", new[] { (entry.Message ?? entry.Description) }.Concat(entry.Warnings).Where(m => !string.IsNullOrEmpty(m)));
		if(entry.InterfaceVersion is not null)
		{
			string version = "rqoon:plugins.interface".LookUp("Plug-in interface $VERSION", ("VERSION", entry.InterfaceVersion.ToString(2)));
			text = ((text.Length == 0) ? version : (text + "\n" + version));
		}
		_LabelDetails.Text = ((text.Length == 0) ? entry.Path : (text + "\n" + entry.Path));
	}


	/// <summary>Saves the list.</summary>
	/// <returns>Returns TRUE if the list has been saved, otherwise FALSE; the error has been shown.</returns>
	private bool _Save()
	{
		try
		{
			_Manager.Save();
			return true;
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_Program._ShowError(this, "rqoon:plugins.savefailed".LookUp("The plug-in list could not be saved: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}
	}


	/// <summary>Shows a message.</summary>
	/// <param name="text">Text.</param>
	private void _ShowMessage(string text)
	{
		ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shows the dialog.</summary>
	/// <param name="owner">Owner window.</param>
	internal static void _Show(IWin32Window? owner)
	{
		_Program._PlugIns.Refresh();

		using _PlugInsDialog dlg = new(_Program._PlugIns);
		dlg.ShowDialog(owner);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}


	/// <summary>Processes a command key: F1 shows the help of the selected entry.</summary>
	/// <param name="msg">Message.</param>
	/// <param name="keyData">Key.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise returns FALSE.</returns>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(keyData == Keys.F1)
		{
			_ShowHelp();
			return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Menu.Dispose(); }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Entry checked or unchecked: enables or disables it and saves the list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_ItemChecked(object? sender, ItemCheckedEventArgs e)
	{
		if(_Filling || (e.Item.Tag is not PlugInEntry entry) || (entry.IsEnabled == e.Item.Checked)) return;

		entry.IsEnabled = e.Item.Checked;
		_Save();
		e.Item.SubItems[3].Text = entry.StateText;
		_UpdateDetails();
	}


	/// <summary>Selection or tab changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _List_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(!_Filling) { _UpdateDetails(); }
	}


	/// <summary>Context menu opening: Show Help is enabled if an entry is selected in the list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		_MenuHelp.Enabled = _ButtonHelp.Enabled;
	}


	/// <summary>Add: chooses an assembly and adds it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		using OpenFileDialog dlg = new()
		{
			Title = "rqoon:plugins.addtitle".LookUp("Add Plug-In"),
			Filter = "rqoon:plugins.filter".LookUp("Assemblies (*.dll)|*.dll|All Files (*.*)|*.*"),
			CheckFileExists = true
		};
		if(dlg.ShowDialog(this) != DialogResult.OK) return;

		_Add(dlg.FileName);
	}


	/// <summary>Remove: removes the selected entry.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		_RemoveSelected();
	}


	/// <summary>Show Help (button or context menu): shows the help of the selected entry.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonHelp_Click(object? sender, EventArgs e)
	{
		_ShowHelp();
	}
}
