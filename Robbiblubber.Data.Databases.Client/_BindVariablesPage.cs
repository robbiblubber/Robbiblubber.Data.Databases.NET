namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the bind variables tab of a SQL window: the variables that all script tabs of the window share,
///          the prefixes that refer to them and when the window asks for their values before executing.</summary>
/// <remarks><para>The tab edits the set of the window directly: a valid row is a variable, a row that is not set ("Auto" without a
///          value) or invalid is not. <c>/set</c> and <c>/unset</c> in a script change the rows.</para>
///          <para>"Add from Script" adds the variables the script of the script tab selected last uses as rows that are not set
///          (<see cref="_AddFromScriptRequested"/>). The prefixes are the ones the language of the connection allows; all
///          prefixes that are checked refer to the variables. "Export" writes the variables as a script of <c>/set</c>
///          statements, "Import" lets the window execute the <c>/set</c> and <c>/unset</c> statements of a script
///          (<see cref="_ImportRequested"/>). When to ask is saved in the settings and applies to new windows.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _BindVariablesPage: TabPage, IEditableBearing
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Variables of the window.</summary>
	private readonly SqlBindVariables _VariablesValue;

	/// <summary>Synchronization context of the thread that has created the tab.</summary>
	private readonly SynchronizationContext? _Context;

	/// <summary>Panel with the options.</summary>
	private readonly FlowLayoutPanel _Options = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(4, 4, 4, 2) };

	/// <summary>Label of the prefixes.</summary>
	private readonly Label _LabelPrefixes = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 4, 0) };

	/// <summary>Check boxes of the prefixes.</summary>
	private readonly List<CheckBox> _Prefixes = new();

	/// <summary>Label of the ask mode.</summary>
	private readonly Label _LabelAsk = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(16, 0, 4, 0) };

	/// <summary>Ask mode.</summary>
	private readonly ComboBox _AskBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Anchor = AnchorStyles.Left };

	/// <summary>"Add from Script" button.</summary>
	private readonly Button _ButtonAdd = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(16, 0, 0, 0), UseVisualStyleBackColor = true };

	/// <summary>"Export" button.</summary>
	private readonly Button _ButtonExport = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 0, 0), UseVisualStyleBackColor = true };

	/// <summary>"Import" button.</summary>
	private readonly Button _ButtonImport = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 0, 0), UseVisualStyleBackColor = true };

	/// <summary>Grid of the variables.</summary>
	private readonly _BindGrid _GridValue = new() { Dock = DockStyle.Fill };

	/// <summary>Context menu of the grid.</summary>
	private readonly ContextMenuStrip _Menu = new();

	/// <summary>"Delete" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuDelete = new();

	/// <summary>"Clear All" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuClear = new();

	/// <summary>"Export" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuExport = new();

	/// <summary>"Export Selected" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuExportSelected = new();

	/// <summary>"Import" item of the context menu.</summary>
	private readonly ToolStripMenuItem _MenuImport = new();

	/// <summary>Edit commands of the grid.</summary>
	private readonly _GridCommands _Commands;

	/// <summary>Language of the connection, NULL if none.</summary>
	private ISqlLanguage? _LanguageValue = null;

	/// <summary>Determines if the tab changes the variables; their changed event is ignored meanwhile.</summary>
	private bool _Applying = false;

	/// <summary>Determines if the controls are being updated; their events are ignored meanwhile.</summary>
	private bool _Updating = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="variables">Variables of the window.</param>
	internal _BindVariablesPage(SqlBindVariables variables): base()
	{
		_VariablesValue = variables;
		_Context = SynchronizationContext.Current;
		_Commands = new _GridCommands(this);

		_AskBox.Items.AddRange([string.Empty, string.Empty, string.Empty]);
		_AskBox.SelectedIndex = (int) _Settings._AskBind;
		_AskBox.SelectedIndexChanged += _AskBox_SelectedIndexChanged;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonExport.Click += _ButtonExport_Click;
		_ButtonImport.Click += _ButtonImport_Click;
		_Options.Controls.AddRange([_LabelPrefixes, _LabelAsk, _AskBox, _ButtonAdd, _ButtonExport, _ButtonImport]);

		_MenuDelete.Click += _MenuDelete_Click;
		_MenuClear.Click += _MenuClear_Click;
		_MenuExport.Click += _ButtonExport_Click;
		_MenuExportSelected.Click += _MenuExportSelected_Click;
		_MenuImport.Click += _ButtonImport_Click;
		_DarkImages._Set(_MenuDelete, "_MenuEditDelete");
		_DarkImages._Set(_MenuClear, "_MenuToolsClearHistory");
		_DarkImages._Set(_MenuExport, "_MenuObjectExport");
		_DarkImages._Set(_MenuImport, "_MenuObjectImport");
		_Menu.Items.AddRange([_MenuDelete, new ToolStripSeparator(), _MenuClear, new ToolStripSeparator(), _MenuExport, _MenuExportSelected, _MenuImport]);
		_Menu.Opening += _Menu_Opening;
		_GridValue.ContextMenuStrip = _Menu;
		_GridValue._EntriesChanged += _Grid_EntriesChanged;
		_GridValue.SelectionChanged += _Grid_SelectionChanged;

		Controls.Add(_GridValue);
		Controls.Add(_Options);

		_VariablesValue.Changed += _Variables_Changed;
		Locale.LocaleChanged += _Locale_LocaleChanged;

		_UpdatePrefixes();
		_UpdateTexts();
		_Synchronize();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the user wants to add the variables of the script of the script tab selected last.</summary>
	internal event EventHandler? _AddFromScriptRequested;


	/// <summary>Occurs when the user wants to import variables from a script; the argument is the path of the script.</summary>
	internal event EventHandler<string>? _ImportRequested;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the variables of the window.</summary>
	internal SqlBindVariables _Variables
	{
		get { return _VariablesValue; }
	}


	/// <summary>Gets the grid of the variables.</summary>
	internal _BindGrid _Grid
	{
		get { return _GridValue; }
	}


	/// <summary>Gets or sets the language of the connection, NULL if the window has no connection; it decides the prefixes.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal ISqlLanguage? _Language
	{
		get { return _LanguageValue; }
		set
		{
			if(value == _LanguageValue) return;

			_LanguageValue = value;
			_UpdatePrefixes();
		}
	}


	/// <summary>Gets or sets when the window asks for the values.</summary>
	/// <remarks>A choice of the user is saved in the settings and applies to new windows; setting the property does not change the
	///          settings.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal _BindAsk _Ask
	{
		get { return (_BindAsk) Math.Max(0, _AskBox.SelectedIndex); }
		set
		{
			_Updating = true;
			try
			{
				_AskBox.SelectedIndex = (int) value;
			}
			finally { _Updating = false; }
		}
	}


	/// <summary>Gets the prefixes that are checked.</summary>
	internal string _CheckedPrefixes
	{
		get { return string.Concat(_Prefixes.Where(m => m.Checked).Select(m => m.Text[0])); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Adds rows that are not set for variables that have no row yet.</summary>
	/// <param name="names">Names.</param>
	/// <returns>Returns the number of rows added.</returns>
	internal int _AddNames(IEnumerable<string> names)
	{
		int rval = 0;
		foreach(string i in names)
		{
			if(_GridValue._Names.Contains(i, StringComparer.OrdinalIgnoreCase)) { continue; }

			_GridValue._AddRow(i, _VariablesValue[i]);
			rval++;
		}
		if(rval > 0) { _Apply(); }
		return rval;
	}


	/// <summary>Checks or unchecks a prefix, as the user would.</summary>
	/// <param name="prefix">Prefix.</param>
	/// <param name="check">Determines if the prefix is checked.</param>
	internal void _CheckPrefix(char prefix, bool check)
	{
		CheckBox? box = _Prefixes.FirstOrDefault(m => m.Text[0] == prefix);
		if(box is not null) { box.Checked = check; }
	}


	/// <summary>Deletes the rows of the selected cells.</summary>
	internal void _DeleteSelected()
	{
		DataGridViewRow[] rows = _SelectedRows();
		if(rows.Length == 0) return;

		if(_GridValue.IsCurrentCellInEditMode) { _GridValue.CancelEdit(); }
		foreach(DataGridViewRow i in rows) { _GridValue.Rows.Remove(i); }
		_Apply();
	}


	/// <summary>Deletes all rows and variables.</summary>
	internal void _Clear()
	{
		_GridValue._Load([]);
		_Apply();
	}


	/// <summary>Gets the variables as a script of <c>/set</c> statements, one per line, for example <c>/set id = 42</c>.</summary>
	/// <param name="selected">Determines if only the rows of the selected cells are written.</param>
	/// <returns>Returns the script, empty if there are no variables; rows that are not set or invalid are left out.</returns>
	/// <remarks>The values are written as literals of the language, so the type is kept when the script is executed: text in
	///          quotes, blobs as <c>X'…'</c>, NULL as <c>NULL</c>.</remarks>
	internal string _GetScript(bool selected)
	{
		StringBuilder rval = new();
		foreach(DataGridViewRow i in (selected ? _SelectedRows() : _GridValue._EntryRows))
		{
			if(_GridValue._GetVariable(i, out _) is not SqlBindVariable v) { continue; }

			rval.Append(_LanguageValue?.ClientCommandPrefix ?? "/").Append("set ").Append(v.Name).Append(" = ")
				.Append((_LanguageValue is null) ? _GetLiteral(v.Value) : _LanguageValue.FormatLiteral(v.Value)).Append('\n');
		}
		return rval.ToString();
	}


	/// <summary>Exports the variables to a script file, UTF-8 with CRLF line breaks.</summary>
	/// <param name="path">Path.</param>
	/// <param name="selected">Determines if only the rows of the selected cells are exported.</param>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be accessed.</exception>
	internal void _Export(string path, bool selected)
	{
		new _ScriptFile(Path.GetFullPath(path))._Write(_GetScript(selected));
	}


	/// <summary>Gives the focus to the grid.</summary>
	internal void _FocusGrid()
	{
		_GridValue.Focus();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the texts.</summary>
	private void _UpdateTexts()
	{
		Text = "rqoon:bind.title".LookUp("Bind Variables") + _ScriptTabControl._BUTTON_SPACE;
		_LabelPrefixes.Text = "rqoon:bind.prefixes".LookUp("Prefixes:");
		_LabelAsk.Text = "rqoon:bind.ask".LookUp("Ask Before Executing:");
		_ButtonAdd.Text = "rqoon:bind.add".LookUp("&Add from Script");
		_MenuDelete.Text = "rqoon:bind.delete".LookUp("&Delete");
		_MenuClear.Text = "rqoon:bind.clear".LookUp("C&lear All");
		_ButtonExport.Text = "rqoon:bind.export".LookUp("E&xport…");
		_ButtonImport.Text = "rqoon:bind.import".LookUp("&Import…");
		_MenuExport.Text = "rqoon:bind.export".LookUp("E&xport…");
		_MenuExportSelected.Text = "rqoon:bind.exportselected".LookUp("Export &Selected…");
		_MenuImport.Text = "rqoon:bind.import".LookUp("&Import…");

		_Updating = true;
		try
		{
			_AskBox.Items[0] = "rqoon:bind.ask.always".LookUp("Always");
			_AskBox.Items[1] = "rqoon:bind.ask.missing".LookUp("When Variables Are Missing");
			_AskBox.Items[2] = "rqoon:bind.ask.never".LookUp("Never");
		}
		finally { _Updating = false; }

		_GridValue._UpdateTexts();
	}


	/// <summary>Creates the check boxes of the prefixes the language allows.</summary>
	private void _UpdatePrefixes()
	{
		foreach(CheckBox i in _Prefixes)
		{
			_Options.Controls.Remove(i);
			i.Dispose();
		}
		_Prefixes.Clear();

		ISqlLanguage? language = _LanguageValue;
		_LabelPrefixes.Visible = (language is not null);
		_ButtonAdd.Enabled = (language is not null);
		_ButtonImport.Enabled = (language is not null);
		if(language is null) return;

		string active = _VariablesValue.GetPrefixes(language);
		int n = (_Options.Controls.IndexOf(_LabelPrefixes) + 1);
		foreach(char i in language.BindPrefixes)
		{
			CheckBox box = new() { Text = i.ToString(), AutoSize = true, Anchor = AnchorStyles.Left, Checked = active.Contains(i), Margin = new Padding(0, 0, 6, 0),
								   UseVisualStyleBackColor = true };
			box.CheckedChanged += _Prefix_CheckedChanged;
			_Prefixes.Add(box);
			_Options.Controls.Add(box);
			_Options.Controls.SetChildIndex(box, n++);
		}
	}


	/// <summary>Writes the valid rows to the variables: variables without a valid row are removed.</summary>
	private void _Apply()
	{
		Dictionary<string, SqlBindVariable> rows = new(StringComparer.OrdinalIgnoreCase);
		foreach(DataGridViewRow i in _GridValue._EntryRows)
		{
			if(_GridValue._GetVariable(i, out _) is SqlBindVariable v) { rows.TryAdd(v.Name, v); }
		}

		_Applying = true;
		try
		{
			_VariablesValue.Remove(_VariablesValue.ToList().Where(m => !rows.ContainsKey(m.Name)).Select(m => m.Name).ToList());
			_VariablesValue.Set(rows.Values.Where(m => !_IsSame(_VariablesValue[m.Name], m)).ToList());
		}
		finally { _Applying = false; }
	}


	/// <summary>Updates the rows from the variables: changed variables update their row, new variables get a row, rows of removed
	///          variables are deleted; rows that are not set or invalid stay.</summary>
	private void _Synchronize()
	{
		if(IsDisposed) return;

		IReadOnlyList<SqlBindVariable> variables = _VariablesValue.ToList();
		DataGridViewRow? current = _GridValue.CurrentCell?.OwningRow;

		foreach(DataGridViewRow i in _GridValue._EntryRows.ToList())
		{
			SqlBindVariable? row = _GridValue._GetVariable(i, out _);
			if(row is null) { continue; }

			SqlBindVariable? v = variables.FirstOrDefault(m => string.Equals(m.Name, row.Name, StringComparison.OrdinalIgnoreCase));
			if(_IsSame(v, row)) { continue; }

			if((i == current) && _GridValue.IsCurrentCellInEditMode) { _GridValue.CancelEdit(); }
			if(v is null) { _GridValue.Rows.Remove(i); } else { _GridValue._UpdateRow(i, v); }
		}

		foreach(SqlBindVariable i in variables)
		{
			DataGridViewRow? row = _GridValue._EntryRows.FirstOrDefault(m => string.Equals(_GridValue._GetName(m), i.Name, StringComparison.OrdinalIgnoreCase));
			if(row is null)
			{
				_GridValue._AddRow(i.Name, i);
			}
			else if(_GridValue._GetVariable(row, out _) is null) { _GridValue._UpdateRow(row, i); }
		}

		if(_LanguageValue is ISqlLanguage language)
		{
			_Updating = true;
			try
			{
				string active = _VariablesValue.GetPrefixes(language);
				foreach(CheckBox i in _Prefixes) { i.Checked = active.Contains(i.Text[0]); }
			}
			finally { _Updating = false; }
		}
	}


	/// <summary>Writes a value as an SQL literal, without a language.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the literal.</returns>
	private static string _GetLiteral(object? value)
	{
		return value switch
		{
			null => "NULL",
			string t => "'" + t.Replace("'", "''") + "'",
			byte[] b => "X'" + Convert.ToHexString(b) + "'",
			IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
			_ => ("'" + (value.ToString() ?? string.Empty).Replace("'", "''") + "'")
		};
	}


	/// <summary>Gets if two variables are the same.</summary>
	/// <param name="a">Variable, NULL if none.</param>
	/// <param name="b">Variable, NULL if none.</param>
	/// <returns>Returns TRUE if both are NULL or have the same name, type and text, otherwise FALSE.</returns>
	private static bool _IsSame(SqlBindVariable? a, SqlBindVariable? b)
	{
		if(ReferenceEquals(a, b)) { return true; }
		if((a is null) || (b is null)) { return false; }

		return (string.Equals(a.Name, b.Name, StringComparison.Ordinal) && (a.Type == b.Type) && string.Equals(a.Text, b.Text, StringComparison.Ordinal));
	}


	/// <summary>Gets the rows of the selected cells.</summary>
	/// <returns>Returns the rows, without the row for new entries.</returns>
	private DataGridViewRow[] _SelectedRows()
	{
		return _GridValue.SelectedCells.Cast<DataGridViewCell>().Select(m => m.OwningRow!).Where(m => !m.IsNewRow).Distinct().OrderBy(m => m.Index).ToArray();
	}


	/// <summary>Copies the rows of the selected cells as <c>/set</c> statements.</summary>
	private void _CopySelected()
	{
		string text = _GetScript(true);
		if(text.Length > 0) { Clipboard.SetText(text.ReplaceLineEndings()); }
	}


	/// <summary>Asks for a file and exports the variables to it.</summary>
	/// <param name="selected">Determines if only the rows of the selected cells are exported.</param>
	private void _AskExport(bool selected)
	{
		if(_GetScript(selected).Length == 0) return;

		using SaveFileDialog d = new()
		{
			Filter = "rqoon:script.filter".LookUp("SQL scripts (*.sql)|*.sql|All files (*.*)|*.*"),
			DefaultExt = "sql",
			AddExtension = true,
			OverwritePrompt = true
		};
		if(d.ShowDialog(FindForm()) != DialogResult.OK) return;

		try
		{
			_Export(d.FileName, selected);
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_Program._ShowError(FindForm(), "rqoon:bind.exportfailed".LookUp("The bind variables could not be exported: $MESSAGE", ("MESSAGE", ex.Message)));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEditableBearing                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>The edit commands work on the selected rows while the grid has the focus and no cell is edited; otherwise the
	///          focused control handles them.</remarks>
	IEditable? IEditableBearing.Editable
	{
		get { return ((_GridValue.Focused && (!_GridValue.IsCurrentCellInEditMode)) ? _Commands : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>In the grid, Ctrl+C copies the selected rows and Delete deletes them, before the commands of the Edit menu get the
	///          keys; while a cell is edited, the keys go to the cell.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(_GridValue.Focused && (!_GridValue.IsCurrentCellInEditMode))
		{
			switch(keyData)
			{
				case Keys.Control | Keys.C:
				case Keys.Control | Keys.Insert:
					_CopySelected();
					return true;
				case Keys.Delete:
					_DeleteSelected();
					return true;
			}
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_VariablesValue.Changed -= _Variables_Changed;
			Locale.LocaleChanged -= _Locale_LocaleChanged;
			_Menu.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Variables changed, for example by <c>/set</c>: the rows are updated on the thread of the tab.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Variables_Changed(object? sender, EventArgs e)
	{
		if(_Applying) return;

		if((_Context is not null) && (SynchronizationContext.Current != _Context))
		{
			_Context.Post(_ => _Synchronize(), null);
			return;
		}
		_Synchronize();
	}


	/// <summary>Rows edited by the user.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EntriesChanged(object? sender, EventArgs e)
	{
		_Apply();
	}


	/// <summary>Selection of the grid changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_SelectionChanged(object? sender, EventArgs e)
	{
		_Commands._OnEditStateChanged();
	}


	/// <summary>Prefix checked or unchecked: the variables use the checked prefixes, the default of the language if all of its
	///          default prefixes and no other are checked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Prefix_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Updating || (_LanguageValue is not ISqlLanguage language)) return;

		string prefixes = _CheckedPrefixes;
		_Applying = true;
		try
		{
			_VariablesValue.Prefixes = (string.Equals(prefixes, language.DefaultBindPrefixes, StringComparison.Ordinal) ? null : prefixes);
		}
		finally { _Applying = false; }
	}


	/// <summary>Ask mode changed: the setting is saved.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _AskBox_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Updating || (_AskBox.SelectedIndex < 0) || (_Settings._AskBind == _Ask)) return;

		_Settings._AskBind = _Ask;
		_Settings._Save();
	}


	/// <summary>"Add from Script" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		_AddFromScriptRequested?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Context menu opening.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		_MenuDelete.Enabled = (_SelectedRows().Length > 0);
		_MenuClear.Enabled = _GridValue._EntryRows.Any();
		_MenuExport.Enabled = (_GetScript(false).Length > 0);
		_MenuExportSelected.Enabled = (_GetScript(true).Length > 0);
		_MenuImport.Enabled = (_LanguageValue is not null);
	}


	/// <summary>"Export" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonExport_Click(object? sender, EventArgs e)
	{
		_AskExport(false);
	}


	/// <summary>"Export Selected" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuExportSelected_Click(object? sender, EventArgs e)
	{
		_AskExport(true);
	}


	/// <summary>"Import" clicked: the user chooses a script, the window imports it.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonImport_Click(object? sender, EventArgs e)
	{
		using OpenFileDialog d = new()
		{
			Filter = "rqoon:script.filter".LookUp("SQL scripts (*.sql)|*.sql|All files (*.*)|*.*")
		};
		if(d.ShowDialog(FindForm()) != DialogResult.OK) return;

		_ImportRequested?.Invoke(this, d.FileName);
	}


	/// <summary>"Delete" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuDelete_Click(object? sender, EventArgs e)
	{
		_DeleteSelected();
	}


	/// <summary>"Clear All" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuClear_Click(object? sender, EventArgs e)
	{
		_Clear();
	}


	/// <summary>Language changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || Disposing) return;

		if(InvokeRequired)
		{
			BeginInvoke(() => _Locale_LocaleChanged(sender, e));
			return;
		}
		_UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _GridCommands                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements the edit commands of the grid.</summary>
	private sealed class _GridCommands: IEditable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Tab.</summary>
		private readonly _BindVariablesPage _Page;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="page">Tab.</param>
		internal _GridCommands(_BindVariablesPage page)
		{
			_Page = page;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal methods                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <summary>Raises the <see cref="EditStateChanged"/> event.</summary>
		internal void _OnEditStateChanged()
		{
			EditStateChanged?.Invoke(this, EventArgs.Empty);
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IEditable                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		public event EventHandler? EditStateChanged;


		/// <inheritdoc/>
		public bool CanExecute(EditCommand command)
		{
			return command switch
			{
				EditCommand.COPY or EditCommand.DELETE => (_Page._SelectedRows().Length > 0),
				_ => false
			};
		}


		/// <inheritdoc/>
		public void Execute(EditCommand command)
		{
			switch(command)
			{
				case EditCommand.COPY:
					_Page._CopySelected();
					break;
				case EditCommand.DELETE:
					_Page._DeleteSelected();
					break;
			}
		}
	}
}
