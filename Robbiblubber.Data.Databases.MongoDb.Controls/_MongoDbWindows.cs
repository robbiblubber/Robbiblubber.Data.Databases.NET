namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides methods for the windows of MongoDB: operations, profiler and statistics.</summary>
[SupportedOSPlatform("windows")]
internal static class _MongoDbWindows
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Intervals of the automatic refresh in seconds, 0 for off.</summary>
	internal static readonly int[] _Intervals = [0, 1, 2, 5, 10, 30];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a read-only grid.</summary>
	/// <returns>Returns the grid.</returns>
	internal static DataGridView _CreateGrid()
	{
		DataGridView rval = new()
		{
			Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
			AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, BorderStyle = BorderStyle.FixedSingle
		};
		ListCommands.Attach(rval);
		return rval;
	}


	/// <summary>Adds a column to a grid.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="name">Name of the column.</param>
	/// <param name="key">Locale symbol of the header.</param>
	/// <param name="text">Default text of the header.</param>
	/// <param name="type">Type of the values; numbers and durations are aligned right.</param>
	/// <param name="width">Width.</param>
	/// <returns>Returns the column.</returns>
	internal static DataGridViewColumn _AddColumn(DataGridView grid, string name, string key, string text, Type type, int width)
	{
		DataGridViewTextBoxColumn rval = new() { Name = name, HeaderText = key.LookUp(text), ValueType = type, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
		if((type == typeof(int)) || (type == typeof(long)) || (type == typeof(TimeSpan)) || (type == typeof(_Size))) { rval.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
		grid.Columns.Add(rval);
		return rval;
	}


	/// <summary>Lets a column take the remaining width of its grid.</summary>
	/// <param name="column">Column.</param>
	internal static void _FillColumn(DataGridViewColumn column)
	{
		column.MinimumWidth = column.Width;
		column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
	}


	/// <summary>Sorts a grid again by its sorted column.</summary>
	/// <param name="grid">Grid.</param>
	internal static void _Sort(DataGridView grid)
	{
		if(grid.SortedColumn is DataGridViewColumn column)
		{
			grid.Sort(column, ((grid.SortOrder == SortOrder.Descending) ? ListSortDirection.Descending : ListSortDirection.Ascending));
		}
	}


	/// <summary>Formats a duration: seconds with one decimal below a minute, otherwise minutes, hours and days.</summary>
	/// <param name="value">Duration.</param>
	/// <returns>Returns the text.</returns>
	internal static string _FormatDuration(TimeSpan value)
	{
		if(value.TotalSeconds < 60) { return value.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture) + " s"; }
		if(value.TotalHours < 1) { return value.Minutes.ToString(CultureInfo.CurrentCulture) + ":" + value.Seconds.ToString("00", CultureInfo.CurrentCulture); }

		string rval = (value.Hours.ToString(CultureInfo.CurrentCulture) + ":" + value.Minutes.ToString("00", CultureInfo.CurrentCulture) + ":" +
					   value.Seconds.ToString("00", CultureInfo.CurrentCulture));
		return ((value.Days > 0) ? (value.Days.ToString(CultureInfo.CurrentCulture) + " d " + rval) : rval);
	}


	/// <summary>Shortens a text to one line.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text on one line, at most 300 characters.</returns>
	internal static string _OneLine(string? text)
	{
		if(text is null) { return string.Empty; }

		string rval = string.Join(' ', text.Split((char[]) null!, StringSplitOptions.RemoveEmptyEntries));
		return ((rval.Length > 300) ? (rval[..300] + "…") : rval);
	}


	/// <summary>Formats durations and sizes in grids.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	internal static void _Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
	{
		switch(e.Value)
		{
			case TimeSpan t:
				e.Value = _FormatDuration(t);
				e.FormattingApplied = true;
				break;
			case _Size s:
				e.Value = MongoDbStatistics.FormatSize(s.Bytes);
				e.FormattingApplied = true;
				break;
		}
	}


	/// <summary>Creates the combo box of the intervals of the automatic refresh.</summary>
	/// <param name="index">Index of the selected interval.</param>
	/// <returns>Returns the combo box.</returns>
	internal static ComboBox _CreateIntervals(int index)
	{
		ComboBox rval = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(0, 2, 8, 0) };
		foreach(int i in _Intervals)
		{
			rval.Items.Add((i == 0) ? "mongodb:activity.off".LookUp("Off") : "mongodb:activity.seconds".LookUp("$count s", ("count", i.ToString(CultureInfo.CurrentCulture))));
		}
		rval.SelectedIndex = Math.Clamp(index, 0, (_Intervals.Length - 1));
		return rval;
	}


	/// <summary>Creates a button of a window.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the button.</returns>
	internal static Button _CreateButton(string text)
	{
		return new() { Text = text, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [struct] _Size                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This struct holds a size in bytes, so grids sort it as a number and show it formatted.</summary>
	/// <param name="Bytes">Size in bytes.</param>
	internal readonly record struct _Size(long Bytes): IComparable<_Size>, IComparable
	{
		/// <inheritdoc/>
		public int CompareTo(_Size other)
		{
			return Bytes.CompareTo(other.Bytes);
		}


		/// <inheritdoc/>
		public int CompareTo(object? obj)
		{
			return ((obj is _Size s) ? CompareTo(s) : 1);
		}
	}
}
