namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;



/// <summary>This class implements the editing control of a <see cref="DataGridViewSqlCell"/>: a single-line
///          <see cref="SqlEditor"/>.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _SqlEditingControl: SqlTextField, IDataGridViewEditingControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SqlEditingControl(): base()
	{
		BorderStyle = BorderStyle.None;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Makes the editor single-line again and applies the style of the cell, after the column has set it up.</summary>
	/// <param name="style">Style of the cell.</param>
	internal void _Prepare(DataGridViewCellStyle style)
	{
		Multiline = false;
		WordWrap = false;
		AcceptsTab = false;
		HighlightCurrentStatement = false;
		BorderStyle = BorderStyle.None;
		ApplyCellStyleToEditingControl(style);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDataGridViewEditingControl                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public DataGridView? EditingControlDataGridView
	{
		get; set;
	}


	/// <inheritdoc/>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), AllowNull]
	public object EditingControlFormattedValue
	{
		get { return Text; }
		set { Text = ((value as string) ?? string.Empty); }
	}


	/// <inheritdoc/>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int EditingControlRowIndex
	{
		get; set;
	}


	/// <inheritdoc/>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool EditingControlValueChanged
	{
		get; set;
	}


	/// <inheritdoc/>
	public Cursor EditingPanelCursor
	{
		get { return Cursors.IBeam; }
	}


	/// <inheritdoc/>
	public bool RepositionEditingControlOnValueChange
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public void ApplyCellStyleToEditingControl(DataGridViewCellStyle dataGridViewCellStyle)
	{
		Font = dataGridViewCellStyle.Font;
		ForeColor = dataGridViewCellStyle.ForeColor;
		if(dataGridViewCellStyle.BackColor.A == 255) { BackColor = dataGridViewCellStyle.BackColor; }
	}


	/// <inheritdoc/>
	/// <remarks>While the auto completion list is open, the editor gets Enter, Tab, Escape and the keys that move in the list;
	///          the cursor keys within the line always go to the editor.</remarks>
	public bool EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey)
	{
		Keys key = (keyData & Keys.KeyCode);
		if((_CompletionProvider.ActiveControl == this) && (key is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Enter or Keys.Tab or Keys.Escape)) { return true; }

		switch(key)
		{
			case Keys.Left: return ((SelectionStart > 0) || (SelectionLength > 0));
			case Keys.Right: return ((SelectionStart < TextLength) || (SelectionLength > 0));
			case Keys.Home:
			case Keys.End:
			case Keys.Delete:
			case Keys.Back:
				return true;
		}
		return (!dataGridViewWantsInputKey);
	}


	/// <inheritdoc/>
	public object GetEditingControlFormattedValue(DataGridViewDataErrorContexts context)
	{
		return EditingControlFormattedValue;
	}


	/// <inheritdoc/>
	public void PrepareEditingControlForEdit(bool selectAll)
	{
		if(selectAll) { SelectAll(); }
		else { Select(TextLength, 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlEditor                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnTextChanged(EventArgs e)
	{
		base.OnTextChanged(e);
		EditingControlValueChanged = true;
		EditingControlDataGridView?.NotifyCurrentCellDirty(true);
	}
}
