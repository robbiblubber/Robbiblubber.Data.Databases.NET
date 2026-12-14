namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;



/// <summary>This class implements a column of a <see cref="DataGridView"/> whose cells are edited with a single-line
///          <see cref="SqlEditor"/>, with auto completion and syntax highlighting.</summary>
/// <remarks><para>The cells show their text as text box cells do. <see cref="ConfigureEditor"/> sets up the editor, for example
///          with <see cref="CatalogCommandContext.Configure"/>; <see cref="CompletionPrefix"/> gives the part of the statement
///          before the cell for its row, for example <c>SELECT * FROM t WHERE </c> for a condition.</para>
///          <para>While the auto completion list is open, the editor gets Enter, Tab, Escape and the arrow keys; otherwise Enter
///          and Tab end the edit as in text box cells.</para></remarks>
/// <example><code>
/// DataGridViewSqlColumn column = new() { HeaderText = "Condition" };
/// column.ConfigureEditor = m => context.Configure(m);
/// column.CompletionPrefix = m => "SELECT * FROM HR.EMP WHERE ";
/// </code></example>
[SupportedOSPlatform("windows")]
public class DataGridViewSqlColumn: DataGridViewColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public DataGridViewSqlColumn(): base(new DataGridViewSqlCell())
	{
		SortMode = DataGridViewColumnSortMode.NotSortable;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the function that sets up the editor before a cell is edited, NULL for none.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Action<SqlEditor>? ConfigureEditor
	{
		get; set;
	}


	/// <summary>Gets or sets the function that gives the part of the statement before a cell of a row, NULL for none.</summary>
	/// <remarks>It is called when auto completion starts, so it can use the other cells of the row.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Func<DataGridViewRow, string?>? CompletionPrefix
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DataGridViewColumn                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidCastException">Thrown when the template is no <see cref="DataGridViewSqlCell"/>.</exception>
	public override DataGridViewCell? CellTemplate
	{
		get { return base.CellTemplate; }
		set
		{
			if((value is not null) && (value is not DataGridViewSqlCell)) { throw new InvalidCastException("The cell template must be a DataGridViewSqlCell."); }
			base.CellTemplate = value;
		}
	}


	/// <inheritdoc/>
	public override object Clone()
	{
		DataGridViewSqlColumn rval = (DataGridViewSqlColumn) base.Clone();
		rval.ConfigureEditor = ConfigureEditor;
		rval.CompletionPrefix = CompletionPrefix;
		return rval;
	}
}



/// <summary>This class implements a cell of a <see cref="DataGridViewSqlColumn"/>.</summary>
[SupportedOSPlatform("windows")]
public class DataGridViewSqlCell: DataGridViewTextBoxCell
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DataGridViewTextBoxCell                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Type EditType
	{
		get { return typeof(_SqlEditingControl); }
	}


	/// <inheritdoc/>
	public override void InitializeEditingControl(int rowIndex, object? initialFormattedValue, DataGridViewCellStyle dataGridViewCellStyle)
	{
		base.InitializeEditingControl(rowIndex, initialFormattedValue, dataGridViewCellStyle);
		if((DataGridView?.EditingControl is not _SqlEditingControl editor) || (rowIndex < 0)) { return; }

		DataGridViewSqlColumn? column = (OwningColumn as DataGridViewSqlColumn);
		DataGridViewRow row = DataGridView.Rows[rowIndex];
		Func<DataGridViewRow, string?>? prefix = column?.CompletionPrefix;

		column?.ConfigureEditor?.Invoke(editor);
		editor._Prepare(dataGridViewCellStyle);
		editor.CompletionPrefix = null;
		editor.CompletionPrefixProvider = ((prefix is null) ? null : () => prefix(row));
		editor.Text = (initialFormattedValue as string ?? string.Empty);
		editor.EditingControlValueChanged = false;
	}
}
