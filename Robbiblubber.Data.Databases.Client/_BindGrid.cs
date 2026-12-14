namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class implements the grid that edits bind variables: one row per variable with its name, its type and its value
///          as text.</summary>
/// <remarks><para>The bind variables tab and the dialog before executing use the grid. A row with the type "Auto" and an empty value
///          is a variable that is not set; the grid shows "not set" in it. Rows with an invalid name, a name used twice or a value
///          that is not a value of the type show the error in their header and in the wrong cell (tool tip).</para>
///          <para>A row keeps the variable it has been loaded with until it is edited, so values read from the database (for
///          example dates) keep their type.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _BindGrid: DataGridView
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Names of the types, in the order of <see cref="SqlBindType"/>.</summary>
	private static readonly string[] _TYPES = ["Auto", "Text", "Integer", "Real", "Blob", "NULL"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Name column.</summary>
	private readonly DataGridViewTextBoxColumn _ColumnName = new() { Width = 160, SortMode = DataGridViewColumnSortMode.NotSortable };

	/// <summary>Type column.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnType = new() { Width = 90, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
																	  SortMode = DataGridViewColumnSortMode.NotSortable };

	/// <summary>Value column.</summary>
	private readonly DataGridViewTextBoxColumn _ColumnValue = new() { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 120,
																	  SortMode = DataGridViewColumnSortMode.NotSortable };

	/// <summary>Determines if rows are being loaded; changes are not reported meanwhile.</summary>
	private bool _Loading = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _BindGrid(): base()
	{
		_ColumnType.Items.AddRange(_TYPES);
		Columns.AddRange(_ColumnName, _ColumnType, _ColumnValue);

		AllowUserToResizeRows = false;
		AutoGenerateColumns = false;
		BorderStyle = BorderStyle.None;
		ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
		EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
		MultiSelect = true;
		RowHeadersWidth = 44;
		RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
		SelectionMode = DataGridViewSelectionMode.CellSelect;
		ShowCellErrors = true;
		ShowCellToolTips = true;
		ShowRowErrors = true;

		_UpdateTexts();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the user has changed, added or deleted a row.</summary>
	internal event EventHandler? _EntriesChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets or sets if the names are fixed: rows cannot be added or deleted and names cannot be changed.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _FixedNames
	{
		get { return _ColumnName.ReadOnly; }
		set
		{
			_ColumnName.ReadOnly = value;
			AllowUserToAddRows = (!value);
			AllowUserToDeleteRows = (!value);
		}
	}


	/// <summary>Gets the rows that are entries, without the row for new entries.</summary>
	internal IEnumerable<DataGridViewRow> _EntryRows
	{
		get { return Rows.Cast<DataGridViewRow>().Where(m => !m.IsNewRow); }
	}


	/// <summary>Gets the names of the entries, as entered without prefix; empty names are left out.</summary>
	internal IReadOnlyList<string> _Names
	{
		get { return _EntryRows.Select(_GetName).Where(m => m.Length > 0).ToList(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the text of a variable for the value column.</summary>
	/// <param name="variable">Variable.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetValueText(SqlBindVariable variable)
	{
		return ((variable.Type == SqlBindType.NULL) ? string.Empty : variable.Text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the texts of the column headers.</summary>
	internal void _UpdateTexts()
	{
		_ColumnName.HeaderText = "rqoon:bind.name".LookUp("Name");
		_ColumnType.HeaderText = "rqoon:bind.type".LookUp("Type");
		_ColumnValue.HeaderText = "rqoon:bind.value".LookUp("Value");
		_Check();
		Invalidate();
	}


	/// <summary>Replaces the rows.</summary>
	/// <param name="entries">Names and variables, NULL for variables that are not set.</param>
	internal void _Load(IEnumerable<(string Name, SqlBindVariable? Variable)> entries)
	{
		if(IsCurrentCellInEditMode) { CancelEdit(); }

		_Loading = true;
		try
		{
			Rows.Clear();
			foreach((string name, SqlBindVariable? variable) in entries) { _AddRow(name, variable); }
		}
		finally { _Loading = false; }
		_Check();
	}


	/// <summary>Adds a row.</summary>
	/// <param name="name">Name.</param>
	/// <param name="variable">Variable, NULL for a variable that is not set.</param>
	/// <returns>Returns the row.</returns>
	internal DataGridViewRow _AddRow(string name, SqlBindVariable? variable)
	{
		bool loading = _Loading;
		_Loading = true;
		try
		{
			int n = Rows.Add(name, _TYPES[(int) (variable?.Type ?? SqlBindType.AUTO)], ((variable is null) ? string.Empty : _GetValueText(variable)));
			Rows[n].Tag = variable;
			return Rows[n];
		}
		finally { _Loading = loading; }
	}


	/// <summary>Shows a variable in a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="variable">Variable.</param>
	internal void _UpdateRow(DataGridViewRow row, SqlBindVariable variable)
	{
		bool loading = _Loading;
		_Loading = true;
		try
		{
			row.Cells[0].Value = variable.Name;
			row.Cells[1].Value = _TYPES[(int) variable.Type];
			row.Cells[2].Value = _GetValueText(variable);
			row.Tag = variable;
			row.ErrorText = string.Empty;
			foreach(DataGridViewCell i in row.Cells) { i.ErrorText = string.Empty; }
		}
		finally { _Loading = loading; }
	}


	/// <summary>Sets the type and the value of a row, as the user would.</summary>
	/// <param name="row">Row.</param>
	/// <param name="type">Type.</param>
	/// <param name="text">Value as text.</param>
	internal void _SetEntry(DataGridViewRow row, SqlBindType type, string text)
	{
		row.Cells[1].Value = _TYPES[(int) type];
		row.Cells[2].Value = text;
	}


	/// <summary>Gets the name of a row.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the name, trimmed and without a leading bind prefix.</returns>
	internal string _GetName(DataGridViewRow row)
	{
		string rval = (Convert.ToString(row.Cells[0].Value) ?? string.Empty).Trim();
		return (((rval.Length > 1) && (":@$?".Contains(rval[0]))) ? rval[1..] : rval);
	}


	/// <summary>Gets the variable of a row.</summary>
	/// <param name="row">Row.</param>
	/// <param name="error">Receives the error, NULL if the row is valid.</param>
	/// <returns>Returns the variable, NULL if the row is not set or invalid.</returns>
	internal SqlBindVariable? _GetVariable(DataGridViewRow row, out string? error)
	{
		error = null;

		string name = _GetName(row);
		if(name.Length == 0)
		{
			if(_IsUnset(row)) { return null; }

			error = "rqoon:bind.noname".LookUp("Enter a name.");
			return null;
		}
		if(!SqlBindVariable.IsValidName(name))
		{
			error = "rqoon:bind.invalidname".LookUp("A name starts with a letter or _ and continues with letters, digits or _.");
			return null;
		}
		if(_IsDuplicate(row))
		{
			error = "rqoon:bind.duplicate".LookUp("The name is used twice.");
			return null;
		}
		if(row.Tag is SqlBindVariable v) { return (string.Equals(v.Name, name, StringComparison.Ordinal) ? v : SqlBindVariable.FromValue(name, v.Value)); }
		if(_IsUnset(row)) { return null; }

		try
		{
			return SqlBindVariable.Parse(name, _GetType(row), (Convert.ToString(row.Cells[2].Value) ?? string.Empty));
		}
		catch(FormatException ex)
		{
			error = ex.Message;
			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the type of a row.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the type.</returns>
	private static SqlBindType _GetType(DataGridViewRow row)
	{
		int n = Array.IndexOf(_TYPES, Convert.ToString(row.Cells[1].Value));
		return ((n < 0) ? SqlBindType.AUTO : (SqlBindType) n);
	}


	/// <summary>Gets if a row is a variable that is not set: type "Auto" and an empty value.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the variable is not set, otherwise FALSE.</returns>
	private static bool _IsUnset(DataGridViewRow row)
	{
		return ((row.Tag is null) && (_GetType(row) == SqlBindType.AUTO) && string.IsNullOrEmpty(Convert.ToString(row.Cells[2].Value)));
	}


	/// <summary>Gets if the name of a row is used by a row before it.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the name is used twice, otherwise FALSE.</returns>
	private bool _IsDuplicate(DataGridViewRow row)
	{
		string name = _GetName(row);
		return _EntryRows.TakeWhile(m => m != row).Any(m => string.Equals(_GetName(m), name, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Shows the errors of the rows in their headers and in the cell that is wrong, and repaints the rows, so that "not
	///          set" appears as soon as a name has been entered.</summary>
	private void _Check()
	{
		foreach(DataGridViewRow i in _EntryRows)
		{
			_GetVariable(i, out string? error);
			string text = (error ?? string.Empty);
			int column = (((error is not null) && (_GetName(i).Length > 0) && SqlBindVariable.IsValidName(_GetName(i)) &&
						   (!_IsDuplicate(i))) ? 2 : 0);

			i.ErrorText = text;
			for(int n = 0; n < i.Cells.Count; n++) { i.Cells[n].ErrorText = ((n == column) ? text : string.Empty); }
			InvalidateRow(i.Index);
		}
	}


	/// <summary>Reports a change by the user.</summary>
	private void _OnEntriesChanged()
	{
		if(_Loading) return;

		_Check();
		_EntriesChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DataGridView                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	/// <remarks>An edited row forgets the variable it has been loaded with.</remarks>
	protected override void OnCellValueChanged(DataGridViewCellEventArgs e)
	{
		base.OnCellValueChanged(e);
		if(_Loading || (e.RowIndex < 0)) return;

		if(e.ColumnIndex > 0) { Rows[e.RowIndex].Tag = null; }
		_OnEntriesChanged();
	}


	/// <inheritdoc/>
	/// <remarks>A choice in the type column is committed at once.</remarks>
	protected override void OnCurrentCellDirtyStateChanged(EventArgs e)
	{
		base.OnCurrentCellDirtyStateChanged(e);
		if(IsCurrentCellDirty && (CurrentCell is DataGridViewComboBoxCell)) { CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <inheritdoc/>
	protected override void OnUserDeletedRow(DataGridViewRowEventArgs e)
	{
		base.OnUserDeletedRow(e);
		_OnEntriesChanged();
	}


	/// <inheritdoc/>
	protected override void OnDefaultValuesNeeded(DataGridViewRowEventArgs e)
	{
		base.OnDefaultValuesNeeded(e);
		e.Row.Cells[1].Value = _TYPES[0];
	}


	/// <inheritdoc/>
	/// <remarks>A variable that is not set shows "not set" in its value cell.</remarks>
	protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
	{
		base.OnCellFormatting(e);
		if((e.ColumnIndex != 2) || (e.RowIndex < 0) || (e.RowIndex >= Rows.Count)) return;

		DataGridViewRow row = Rows[e.RowIndex];
		if(row.IsNewRow || (!_IsUnset(row)) || (_GetName(row).Length == 0)) return;

		e.Value = "rqoon:bind.notset".LookUp("not set");
		e.CellStyle!.ForeColor = SystemColors.GrayText;
		e.FormattingApplied = true;
	}


	/// <inheritdoc/>
	/// <remarks>A value cell that showed "not set" is edited in the normal text color, not in grey.</remarks>
	protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
	{
		base.OnEditingControlShowing(e);
		if((CurrentCell is not DataGridViewCell cell) || (cell.ColumnIndex != 2)) return;

		Color color = cell.InheritedStyle.ForeColor;
		e.CellStyle.ForeColor = color;
		e.Control.ForeColor = color;
	}


	/// <inheritdoc/>
	/// <remarks>Invalid values of the type column are ignored.</remarks>
	protected override void OnDataError(bool displayErrorDialogIfNoHandler, DataGridViewDataErrorEventArgs e)
	{
		e.ThrowException = false;
	}
}
