namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that asks for the values of the bind variables before a script is executed.</summary>
/// <remarks>The dialog lists every variable the script uses, with its current type and value; variables that are not defined are
///          not set. "Execute" is accepted when every variable has a valid value; Enter executes, also while a value is edited.
///          The names cannot be changed.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _BindDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Label above the grid.</summary>
	private readonly Label _LabelText = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Panel with a border around the grid.</summary>
	private readonly Panel _PanelGrid = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };

	/// <summary>Grid of the variables.</summary>
	private readonly _BindGrid _GridValue = new() { Dock = DockStyle.Fill, _FixedNames = true };

	/// <summary>Error message.</summary>
	private readonly Label _LabelError = new() { AutoSize = true, Dock = DockStyle.Fill, ForeColor = Color.Firebrick, Margin = new Padding(0, 6, 0, 0),
												 Visible = false };

	/// <summary>Error message shown, empty if none.</summary>
	private string _ErrorValue = string.Empty;

	/// <summary>Execute button.</summary>
	private readonly Button _ButtonOK = new() { Size = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(84, 27), UseVisualStyleBackColor = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="entries">Names of the variables the script uses and their variables, NULL for variables that are not
	///                       defined.</param>
	internal _BindDialog(IEnumerable<(string Name, SqlBindVariable? Variable)> entries): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(520, 300);
		MinimumSize = new Size(360, 220);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "rqoon:bind.dialog.title".LookUp("Bind Variables");

		_GridValue._Load(entries);
		_GridValue._EntriesChanged += _Grid_EntriesChanged;
		_PanelGrid.Controls.Add(_GridValue);

		_LabelText.Text = "rqoon:bind.dialog.text".LookUp("The script uses these bind variables:");
		_ButtonOK.Text = "rqoon:bind.dialog.execute".LookUp("&Execute");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");
		_ButtonOK.Click += _ButtonOK_Click;

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false,
										  Margin = new Padding(0, 12, 0, 0) };
		_ButtonCancel.Margin = new Padding(8, 0, 0, 0);
		_ButtonOK.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonCancel);
		buttons.Controls.Add(_ButtonOK);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_LabelText, 0, 0);
		layout.Controls.Add(_PanelGrid, 0, 1);
		layout.Controls.Add(_LabelError, 0, 2);
		layout.Controls.Add(buttons, 0, 3);
		Controls.Add(layout);

		CancelButton = _ButtonCancel;
		ActiveControl = _GridValue;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the grid of the variables.</summary>
	internal _BindGrid _Grid
	{
		get { return _GridValue; }
	}


	/// <summary>Gets the variables entered, NULL while a variable has no valid value.</summary>
	internal IReadOnlyList<SqlBindVariable>? _Variables
	{
		get
		{
			List<SqlBindVariable> rval = [];
			foreach(DataGridViewRow i in _GridValue._EntryRows)
			{
				if(_GridValue._GetVariable(i, out _) is not SqlBindVariable v) { return null; }
				rval.Add(v);
			}
			return rval;
		}
	}


	/// <summary>Gets the error message shown, empty if none.</summary>
	/// <remarks>The visibility of the label is not used: it is FALSE while the dialog is not shown, for example in tests.</remarks>
	internal string _ErrorText
	{
		get { return _ErrorValue; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Accepts the dialog if every variable has a valid value, otherwise shows an error and selects the first variable
	///          without a valid value.</summary>
	/// <returns>Returns TRUE if the dialog has been accepted, otherwise FALSE.</returns>
	internal bool _Accept()
	{
		if(_GridValue.IsCurrentCellInEditMode) { _GridValue.EndEdit(); }

		DataGridViewRow? invalid = _GridValue._EntryRows.FirstOrDefault(m => _GridValue._GetVariable(m, out _) is null);
		if(invalid is null)
		{
			DialogResult = DialogResult.OK;
			return true;
		}

		_ErrorValue = "rqoon:bind.dialog.missing".LookUp("Enter a valid value for every variable. To bind an empty text, choose the type Text.");
		_LabelError.Text = _ErrorValue;
		_LabelError.Visible = true;
		if(_GridValue.IsHandleCreated) { _GridValue.CurrentCell = invalid.Cells[2]; }
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Asks for the values of bind variables.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="entries">Names of the variables the script uses and their variables, NULL for variables that are not
	///                       defined.</param>
	/// <param name="variables">Receives the variables entered.</param>
	/// <returns>Returns TRUE if the user has confirmed, FALSE if the user has cancelled.</returns>
	internal static bool _Ask(IWin32Window? owner, IEnumerable<(string Name, SqlBindVariable? Variable)> entries, out IReadOnlyList<SqlBindVariable> variables)
	{
		using _BindDialog dlg = new(entries);
		variables = [];
		if((dlg.ShowDialog(owner) != DialogResult.OK) || (dlg._Variables is not IReadOnlyList<SqlBindVariable> rval)) { return false; }

		variables = rval;
		return true;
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


	/// <inheritdoc/>
	/// <remarks>The first variable without a valid value gets the focus.</remarks>
	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);

		DataGridViewRow? row = (_GridValue._EntryRows.FirstOrDefault(m => _GridValue._GetVariable(m, out _) is null) ?? _GridValue._EntryRows.FirstOrDefault());
		if(row is not null) { _GridValue.CurrentCell = row.Cells[2]; }
		_GridValue.Focus();
	}


	/// <inheritdoc/>
	/// <remarks>Enter executes, also while a value is edited.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if((keyData == Keys.Enter) && (!(_GridValue.EditingControl is ComboBox { DroppedDown: true })))
		{
			_Accept();
			return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>"Execute" clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOK_Click(object? sender, EventArgs e)
	{
		_Accept();
	}


	/// <summary>Variables edited: the error is hidden.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EntriesChanged(object? sender, EventArgs e)
	{
		_ErrorValue = string.Empty;
		_LabelError.Visible = false;
	}
}
