namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements a page of a <see cref="CatalogObjectDialog"/> with labeled fields.</summary>
/// <remarks>The page has two columns: labels on the left, fields on the right. <see cref="AddField"/> adds a labeled field,
///          <see cref="AddRow"/> a control over both columns and <see cref="AddFill"/> a control that takes the remaining
///          height, for example an SQL editor. Without such a control the rows stay at the top; <see cref="AddFooter"/> adds a
///          control at the bottom.</remarks>
[SupportedOSPlatform("windows")]
public class CatalogEditorPage: TableLayoutPanel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the empty row that takes the remaining height, -1 if there is none.</summary>
	private int _Filler = -1;

	/// <summary>Determines if a row takes the remaining height, so no empty row is needed.</summary>
	private bool _Filled = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Tab text.</param>
	public CatalogEditorPage(string text): base()
	{
		Text = text;
		Dock = DockStyle.Fill;
		Padding = new Padding(8);
		ColumnCount = 2;
		RowCount = 0;
		ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row.</summary>
	/// <param name="fill">Determines if the row takes the remaining height.</param>
	/// <returns>Returns the index of the row.</returns>
	/// <remarks>While no row takes the remaining height, an empty row after the last one does, so the rows stay at the top.</remarks>
	private int _AddRow(bool fill)
	{
		RowStyle style = (fill ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
		int rval;
		if(_Filler >= 0)
		{
			RowStyles[_Filler] = style;
			rval = _Filler;
			_Filler = -1;
		}
		else
		{
			RowStyles.Add(style);
			rval = RowCount++;
		}

		_Filled |= fill;
		if(!_Filled)
		{
			RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
			_Filler = RowCount++;
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a labeled field.</summary>
	/// <typeparam name="T">Control type.</typeparam>
	/// <param name="label">Label text, with mnemonic; the label focuses the field.</param>
	/// <param name="control">Field.</param>
	/// <param name="fill">Determines if the field takes the remaining height.</param>
	/// <returns>Returns the field.</returns>
	public T AddField<T>(string label, T control, bool fill = false) where T: Control
	{
		ArgumentNullException.ThrowIfNull(label);
		ArgumentNullException.ThrowIfNull(control);

		Label l = new() { Text = label, AutoSize = true, Anchor = (fill ? (AnchorStyles.Left | AnchorStyles.Top) : AnchorStyles.Left), Margin = new Padding(0, (fill ? 6 : 3), 12, 3) };
		control.Dock = (fill ? DockStyle.Fill : DockStyle.None);
		if(!fill) { control.Anchor = (control is CheckBox) ? AnchorStyles.Left : (AnchorStyles.Left | AnchorStyles.Right); }
		control.Margin = new Padding(0, 3, 0, 3);

		int row = _AddRow(fill);
		Controls.Add(l, 0, row);
		Controls.Add(control, 1, row);

		return control;
	}


	/// <summary>Adds a control over both columns.</summary>
	/// <typeparam name="T">Control type.</typeparam>
	/// <param name="control">Control.</param>
	/// <returns>Returns the control.</returns>
	public T AddRow<T>(T control) where T: Control
	{
		ArgumentNullException.ThrowIfNull(control);

		if(control.Dock == DockStyle.None) { control.Anchor = (AnchorStyles.Left | AnchorStyles.Right); }
		int row = _AddRow(false);
		Controls.Add(control, 0, row);
		SetColumnSpan(control, 2);

		return control;
	}


	/// <summary>Adds a control over both columns that takes the remaining height.</summary>
	/// <typeparam name="T">Control type.</typeparam>
	/// <param name="control">Control.</param>
	/// <returns>Returns the control.</returns>
	public T AddFill<T>(T control) where T: Control
	{
		ArgumentNullException.ThrowIfNull(control);

		control.Dock = DockStyle.Fill;
		int row = _AddRow(true);
		Controls.Add(control, 0, row);
		SetColumnSpan(control, 2);

		return control;
	}


	/// <summary>Adds a control over both columns at the bottom of the page, below an empty space.</summary>
	/// <typeparam name="T">Control type.</typeparam>
	/// <param name="control">Control, for example a note.</param>
	/// <returns>Returns the control.</returns>
	/// <remarks>Add it last; rows added later are shown below it.</remarks>
	public T AddFooter<T>(T control) where T: Control
	{
		ArgumentNullException.ThrowIfNull(control);

		if((!_Filled) && (_Filler < 0))
		{
			RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
			RowCount++;
		}
		_Filler = -1;
		_Filled = true;

		if(control.Dock == DockStyle.None) { control.Anchor = (AnchorStyles.Left | AnchorStyles.Right); }
		RowStyles.Add(new RowStyle(SizeType.AutoSize));
		Controls.Add(control, 0, RowCount);
		SetColumnSpan(control, 2);
		RowCount++;

		return control;
	}
}
