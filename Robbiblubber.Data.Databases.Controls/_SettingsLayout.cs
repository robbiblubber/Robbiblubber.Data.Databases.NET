namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class lays out the inputs for settings; <see cref="DefaultProviderEditor"/> and
///          <see cref="DefaultOptionsEditor"/> use it.</summary>
/// <remarks><para>The inputs are shown in the order of the settings and grouped under a header for each group; descriptions are shown
///          below the inputs. Settings that are hidden or of types without an input are left out.</para>
///          <para>Only the inputs of settings that apply are shown (<see cref="UpdateVisibility"/>); a group whose inputs are all
///          hidden is hidden with its header. Group headers fold their group in and out; the group
///          <see cref="ADVANCED_GROUP"/> is folded in until it is opened. The state is kept for the session.</para>
///          <para>A setting with <see cref="DbSettingEditor.CONNECTION_STRING"/> gets a switch between the single settings and the
///          connection string. In the mode of the connection string, only the connection string and the settings that do not belong
///          to the connection are shown; in the mode of the single settings, the value of the connection string is empty, but its
///          text is kept until the layout is loaded again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SettingsLayout: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Group that is folded in until the user opens it.</summary>
	public const string ADVANCED_GROUP = "databases:group.advanced";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Groups that are folded in, for the session.</summary>
	private static readonly HashSet<string> _Collapsed = new(StringComparer.Ordinal) { ADVANCED_GROUP };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Inputs in the order of the settings.</summary>
	private readonly List<_SettingInput> _Inputs = [];

	/// <summary>Controls of the inputs (label, input and description) by setting name.</summary>
	private readonly Dictionary<string, List<Control>> _Rows = new();

	/// <summary>Groups of the inputs by setting name; inputs of the main group are missing.</summary>
	private readonly Dictionary<string, string> _InputGroups = new();

	/// <summary>Headers of the groups.</summary>
	private readonly Dictionary<string, Button> _Headers = new();

	/// <summary>Texts of the groups.</summary>
	private readonly Dictionary<string, string> _GroupTexts = new();

	/// <summary>Names of the settings whose inputs are hidden because the settings do not apply.</summary>
	private readonly HashSet<string> _NotApplicable = new();

	/// <summary>Names of the settings whose inputs have been hidden with <see cref="SetVisible"/>.</summary>
	private readonly HashSet<string> _Hidden = new();

	/// <summary>Panel that contains the inputs.</summary>
	/// <remarks>The last row is a filler that takes the remaining height, so the other rows are not stretched.</remarks>
	private readonly _SettingsTable _Table;

	/// <summary>Panel that scrolls the inputs.</summary>
	private readonly Panel _Scroll;

	/// <summary>Tool tip.</summary>
	private readonly ToolTip _ToolTip = new();

	/// <summary>Input of the connection string, NULL if there is none.</summary>
	private _SettingInput? _ConnectionString = null;

	/// <summary>Option for the single settings, NULL if there is no connection string.</summary>
	private RadioButton? _OptionSettings = null;

	/// <summary>Option for the connection string, NULL if there is no connection string.</summary>
	private RadioButton? _OptionConnectionString = null;

	/// <summary>Determines if values are being loaded.</summary>
	private bool _Loading = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SettingsLayout()
	{
		_Table = new() { Location = Point.Empty, ColumnCount = 2, Padding = new(3) };
		_Table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		_Table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		_AddFiller();

		_Scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
		_Scroll.Controls.Add(_Table);
		_Scroll.SizeChanged += _Scroll_SizeChanged;
		Control = _Scroll;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the input for a setting.</summary>
	/// <param name="setting">Setting.</param>
	/// <returns>Returns the input, NULL if the type is not supported.</returns>
	private static _SettingInput? _CreateInput(DbProviderSetting setting)
	{
		Type t = setting.Type;

		if(t == typeof(string))
		{
			return setting.Editor switch
			{
				DbSettingEditor.FILE or DbSettingEditor.DIRECTORY => new _FileInput(setting),
				DbSettingEditor.CHOICE => new _ChoiceInput(setting),
				_ => new _TextInput(setting)
			};
		}
		if(t == typeof(bool)) { return new _BoolInput(setting); }
		if(t == typeof(string[])) { return new _ListInput(setting); }
		if(t.IsEnum) { return new _EnumInput(setting); }
		if(_NumberInput.Supports(t)) { return new _NumberInput(setting); }

		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lets the table fit its width to the scrolling panel.</summary>
	private void _FitTable()
	{
		_Table.PerformLayout();
	}


	/// <summary>Adds the filler row, which takes the remaining height.</summary>
	private void _AddFiller()
	{
		_Table.RowCount = 1;
		_Table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
	}


	/// <summary>Adds an auto-sized row before the filler row.</summary>
	/// <returns>Returns the index of the row.</returns>
	private int _NewRow()
	{
		int rval = (_Table.RowCount - 1);

		_Table.RowStyles.Insert(rval, new RowStyle(SizeType.AutoSize));
		_Table.RowCount++;
		return rval;
	}


	/// <summary>Adds a row with a label and a control.</summary>
	/// <param name="text">Text of the label.</param>
	/// <param name="control">Control.</param>
	/// <returns>Returns the label.</returns>
	private Label _AddLabeledRow(string text, Control control)
	{
		int n = _NewRow();
		Label rval = new() { Text = text + ":", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new(3, 6, 6, 3) };

		_Table.Controls.Add(rval, 0, n);
		_Table.Controls.Add(control, 1, n);
		if(control.Height > (rval.PreferredHeight * 2)) { rval.Anchor = (AnchorStyles.Left | AnchorStyles.Top); }

		return rval;
	}


	/// <summary>Adds the switch between the single settings and the connection string.</summary>
	private void _AddModeRow()
	{
		FlowLayoutPanel panel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0) };

		_OptionSettings = new() { Text = "dbclient:option.settings".LookUp("Settings"), AutoSize = true, Checked = true, Margin = new(3, 5, 12, 3) };
		_OptionConnectionString = new() { Text = "dbclient:option.connectionstring".LookUp("Connection string"), AutoSize = true, Margin = new(3, 5, 3, 3) };
		_OptionSettings.CheckedChanged += _Option_CheckedChanged;
		_OptionConnectionString.CheckedChanged += _Option_CheckedChanged;
		panel.Controls.Add(_OptionSettings);
		panel.Controls.Add(_OptionConnectionString);

		_AddLabeledRow("dbclient:label.connectwith".LookUp("Connect with"), panel);
	}


	/// <summary>Adds the header of a group.</summary>
	/// <param name="group">Group.</param>
	/// <param name="text">Text of the group.</param>
	private void _AddHeader(string group, string text)
	{
		Button header = new()
		{
			AutoSize = true, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Margin = new(0, 12, 3, 3),
			Cursor = Cursors.Hand, UseMnemonic = false, Tag = group, AccessibleRole = AccessibleRole.OutlineButton
		};
		header.FlatAppearance.BorderSize = 0;
		header.Font = new Font(header.Font, FontStyle.Bold);
		header.Click += _Header_Click;

		_Headers[group] = header;
		_GroupTexts[group] = text;
		AddRow(header);
	}


	/// <summary>Gets if the input of a setting is shown when its group is open.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns TRUE if the input is shown, otherwise returns FALSE.</returns>
	private bool _IsShown(string name)
	{
		return (_Rows.ContainsKey(name) && (!_NotApplicable.Contains(name)) && (!_Hidden.Contains(name)));
	}


	/// <summary>Shows and hides the inputs and the group headers.</summary>
	private void _ApplyVisibility()
	{
		_Table.SuspendLayout();
		try
		{
			foreach(KeyValuePair<string, List<Control>> i in _Rows)
			{
				bool visible = (_IsShown(i.Key) && (!(_InputGroups.TryGetValue(i.Key, out string? group) && _Collapsed.Contains(group))));
				foreach(Control j in i.Value) { j.Visible = visible; }
			}

			foreach(KeyValuePair<string, Button> i in _Headers)
			{
				bool collapsed = _Collapsed.Contains(i.Key);

				i.Value.Visible = IsGroupVisible(i.Key);
				i.Value.Text = ((collapsed ? "▸ " : "▾ ") + _GroupTexts[i.Key]);
				i.Value.AccessibleName = _GroupTexts[i.Key];
				i.Value.AccessibleDescription = (collapsed ? "dbclient:text.collapsed".LookUp("Folded in") : "dbclient:text.expanded".LookUp("Folded out"));
			}
		}
		finally { _Table.ResumeLayout(true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when an input has been changed by the user.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the control that contains the inputs.</summary>
	public Control Control
	{
		get;
	}


	/// <summary>Gets if the connection string is entered instead of the single settings.</summary>
	/// <remarks>FALSE if there is no setting with <see cref="DbSettingEditor.CONNECTION_STRING"/>.</remarks>
	public bool IsConnectionStringMode
	{
		get { return (_OptionConnectionString?.Checked ?? false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a control that spans both columns.</summary>
	/// <param name="control">Control.</param>
	public void AddRow(Control control)
	{
		int row = _NewRow();

		_Table.Controls.Add(control, 0, row);
		_Table.SetColumnSpan(control, 2);
	}


	/// <summary>Builds the inputs; inputs and controls added before are removed and disposed.</summary>
	/// <param name="settings">Settings.</param>
	public void Build(IReadOnlyList<DbProviderSetting> settings)
	{
		_Table.SuspendLayout();
		try
		{
			foreach(Control i in _Table.Controls.Cast<Control>().ToArray()) { i.Dispose(); }
			_Table.Controls.Clear();
			_Table.RowStyles.Clear();
			_AddFiller();
			_Inputs.Clear();
			_Rows.Clear();
			_InputGroups.Clear();
			_Headers.Clear();
			_GroupTexts.Clear();
			_NotApplicable.Clear();
			_Hidden.Clear();
			_ConnectionString = null;
			_OptionSettings = _OptionConnectionString = null;

			string? group = null;
			foreach(DbProviderSetting i in settings)
			{
				if(i.IsHidden) { continue; }

				_SettingInput? input = _CreateInput(i);
				if(input is null) { continue; }

				if((i.Group is not null) && (i.Group != group) && (!_Headers.ContainsKey(i.Group))) { _AddHeader(i.Group, (i.GroupText ?? i.Group)); }
				group = i.Group;
				if(i.Group is not null) { _InputGroups[i.Name] = i.Group; }

				if((i.Editor == DbSettingEditor.CONNECTION_STRING) && (_ConnectionString is null))
				{
					_AddModeRow();
					_ConnectionString = input;
				}

				List<Control> row = [input.Control];
				_Rows[i.Name] = row;

				if(input.HasText) { AddRow(input.Control); }
				else { row.Add(_AddLabeledRow(i.Text, input.Control)); }

				string? description = i.Description;
				if(description is not null)
				{
					Label hint = new() { Text = description, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new(3, 0, 3, 6) };
					int n = _NewRow();

					_Table.Controls.Add(hint, 1, n);
					row.Add(hint);
					_ToolTip.SetToolTip(input.FocusControl, description);
				}
				input.Changed += _Input_Changed;
				_Inputs.Add(input);
			}
		}
		finally
		{
			_Table.ResumeLayout(true);
		}
		UpdateVisibility(m => true);
	}


	/// <summary>Shows the values of a provider or of options; <see cref="Changed"/> is not raised.</summary>
	/// <param name="target">Provider or options.</param>
	/// <remarks>The switch of the connection string is set to the connection string if the target has one.</remarks>
	public void Load(object target)
	{
		_Loading = true;
		try
		{
			foreach(_SettingInput i in _Inputs) { i.Value = i.Setting.GetValue(target); }
			if(_ConnectionString is not null)
			{
				bool cs = (!_ConnectionString.IsEmpty);
				_OptionConnectionString!.Checked = cs;
				_OptionSettings!.Checked = (!cs);
			}
		}
		finally { _Loading = false; }
	}


	/// <summary>Writes the values to a provider or to options.</summary>
	/// <param name="target">Provider or options.</param>
	/// <remarks>Values of hidden inputs are written as well; the connection string is empty in the mode of the single settings.</remarks>
	public void Save(object target)
	{
		foreach(_SettingInput i in _Inputs) { i.Setting.SetValue(target, GetValue(i.Setting.Name)); }
	}


	/// <summary>Hides the inputs of settings that do not apply.</summary>
	/// <param name="applicable">Function that gets if a setting applies.</param>
	/// <remarks>Besides, the connection string is only shown in its mode, and the settings of the connection only outside of it.</remarks>
	public void UpdateVisibility(Func<DbProviderSetting, bool> applicable)
	{
		ArgumentNullException.ThrowIfNull(applicable);

		bool cs = IsConnectionStringMode;
		_NotApplicable.Clear();
		foreach(_SettingInput i in _Inputs)
		{
			bool shown = ((i == _ConnectionString) ? cs : ((!(cs && i.Setting.IsConnectionSetting)) && applicable(i.Setting)));
			if(!shown) { _NotApplicable.Add(i.Setting.Name); }
		}
		_ApplyVisibility();
	}


	/// <summary>Checks that required settings whose inputs are shown are not empty.</summary>
	/// <param name="message">Returns a message that tells what is wrong, NULL if the input is valid.</param>
	/// <returns>Returns TRUE if the input is valid, otherwise returns FALSE.</returns>
	/// <remarks>In the mode of the connection string, the connection string is required.</remarks>
	public bool Validate(out string? message)
	{
		if(!ValidateConnectionString(out message)) { return false; }

		foreach(_SettingInput i in _Inputs)
		{
			if(i.Setting.IsRequired && _IsShown(i.Setting.Name) && i.IsEmpty)
			{
				message = "dbclient:error.required".LookUp("Please enter \"$setting\".", ("setting", i.Setting.Text));
				return false;
			}
		}

		message = null;
		return true;
	}


	/// <summary>Checks that the connection string is entered in its mode.</summary>
	/// <param name="message">Returns a message that tells what is wrong, NULL if the input is valid.</param>
	/// <returns>Returns TRUE if the input is valid, otherwise returns FALSE.</returns>
	public bool ValidateConnectionString(out string? message)
	{
		if(IsConnectionStringMode && _ConnectionString!.IsEmpty)
		{
			message = "dbclient:error.required".LookUp("Please enter \"$setting\".", ("setting", _ConnectionString.Setting.Text));
			return false;
		}

		message = null;
		return true;
	}


	/// <summary>Gets the current input value of a setting.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns the value, NULL if the setting is not shown; the connection string is empty in the mode of the single
	///          settings.</returns>
	public object? GetValue(string name)
	{
		_SettingInput? input = _Inputs.FirstOrDefault(m => m.Setting.Name == name);

		if((input is not null) && (input == _ConnectionString) && (!IsConnectionStringMode)) { return string.Empty; }
		return input?.Value;
	}


	/// <summary>Gets if there is an input for a setting.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns TRUE if there is an input, otherwise returns FALSE.</returns>
	public bool HasInput(string name)
	{
		return _Rows.ContainsKey(name);
	}


	/// <summary>Focuses the input of a setting; its group is folded out.</summary>
	/// <param name="name">Setting name.</param>
	public void Focus(string name)
	{
		Reveal(name);
		_Inputs.FirstOrDefault(m => m.Setting.Name == name)?.FocusControl.Focus();
	}


	/// <summary>Folds out the group of a setting.</summary>
	/// <param name="name">Setting name.</param>
	public void Reveal(string name)
	{
		if(_InputGroups.TryGetValue(name, out string? group) && _Collapsed.Remove(group)) { _ApplyVisibility(); }
	}


	/// <summary>Folds a group in or out.</summary>
	/// <param name="group">Group.</param>
	/// <param name="collapsed">Determines if the group is folded in.</param>
	public void SetCollapsed(string group, bool collapsed)
	{
		ArgumentNullException.ThrowIfNull(group);

		if(collapsed ? _Collapsed.Add(group) : _Collapsed.Remove(group)) { _ApplyVisibility(); }
	}


	/// <summary>Gets if a group is folded in.</summary>
	/// <param name="group">Group.</param>
	/// <returns>Returns TRUE if the group is folded in, otherwise returns FALSE.</returns>
	public bool IsCollapsed(string group)
	{
		return _Collapsed.Contains(group);
	}


	/// <summary>Gets if the header of a group is shown, that is, if the input of at least one of its settings is shown.</summary>
	/// <param name="group">Group.</param>
	/// <returns>Returns TRUE if the header is shown, otherwise returns FALSE.</returns>
	public bool IsGroupVisible(string group)
	{
		return _InputGroups.Any(m => (m.Value == group) && _IsShown(m.Key));
	}


	/// <summary>Shows or hides the input of a setting with its label and description.</summary>
	/// <param name="name">Setting name.</param>
	/// <param name="visible">Determines if the input is shown; an input is only shown if its setting applies as well.</param>
	public void SetVisible(string name, bool visible)
	{
		if((!_Rows.ContainsKey(name)) || (visible != _Hidden.Contains(name))) { return; }

		if(visible) { _Hidden.Remove(name); } else { _Hidden.Add(name); }
		_ApplyVisibility();
	}


	/// <summary>Gets if the input of a setting is shown.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns FALSE if the input has been hidden, its setting does not apply or the setting is not shown, otherwise returns
	///          TRUE; a folded-in group does not hide it.</returns>
	public bool IsVisible(string name)
	{
		return _IsShown(name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		_ToolTip.Dispose();
		Control.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the SizeChanged event of the scrolling panel.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Scroll_SizeChanged(object? sender, EventArgs e)
	{
		_FitTable();
	}


	/// <summary>Handles the Changed event of an input.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(!_Loading) { Changed?.Invoke(this, EventArgs.Empty); }
	}


	/// <summary>Handles the CheckedChanged event of the options for the connection string.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Option_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Loading || (sender is not RadioButton { Checked: true })) { return; }

		Changed?.Invoke(this, EventArgs.Empty);
		if(IsConnectionStringMode) { _ConnectionString?.FocusControl.Focus(); }
	}


	/// <summary>Handles the Click event of a group header.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Header_Click(object? sender, EventArgs e)
	{
		if(sender is Button { Tag: string group }) { SetCollapsed(group, (!_Collapsed.Contains(group))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SettingsTable                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements the table of the inputs, whose height is the height of its rows.</summary>
	/// <remarks><para>An auto-sized <see cref="TableLayoutPanel"/> that is docked computes its height without the width it really
	///          gets, so descriptions that wrap into more lines end below the table and cannot be scrolled to.</para>
	///          <para>This table measures the rows after each layout, at its real width, and takes their height. The last row is a
	///          filler (<see cref="SizeType.Percent"/>) that gets the remaining height; it is not counted, so the height does not
	///          grow with each layout.</para>
	///          <para>The table also takes the width of the scrolling panel, less the scroll bar when it is higher than the panel.
	///          A size set during a layout does not lay the table out again, so the rows are laid out a second time at the new
	///          width; otherwise the inputs keep the old width and the scroll bar covers them.</para></remarks>
	[SupportedOSPlatform("windows")]
	private sealed class _SettingsTable: TableLayoutPanel
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private methods                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Sets the height of the table to the height of its rows without the filler row.</summary>
		private void _FitHeight()
		{
			int[] rows = GetRowHeights();
			int height = (rows.Take(Math.Max(rows.Length - 1, 0)).Sum() + Padding.Vertical);
			if(Height != height) { Height = height; }
		}


		/// <summary>Gets the width the table should have: the width of the scrolling panel, less the vertical scroll bar if the
		///          table is higher than the panel.</summary>
		/// <returns>Returns the width.</returns>
		private int _GetWidth()
		{
			if(Parent is null) { return Width; }

			int rval = Parent.Width;
			if(Height > Parent.Height) { rval -= SystemInformation.GetVerticalScrollBarWidthForDpi(Parent.DeviceDpi); }

			return Math.Max(rval, 0);
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] TableLayoutPanel                                                                                  //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		protected override void OnLayout(LayoutEventArgs levent)
		{
			base.OnLayout(levent);
			_FitHeight();

			int width = _GetWidth();
			if(width != Width)
			{
				Width = width;
				base.OnLayout(levent);
				_FitHeight();
			}
		}
	}
}
