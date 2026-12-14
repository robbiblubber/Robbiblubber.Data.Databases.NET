namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class gives lists in editors and windows a context menu: the commands of the buttons that belong to the list,
///          followed by Copy and Select All (in checked lists Check All and Uncheck All instead of Select All).</summary>
/// <remarks><para>Supported lists are <see cref="DataGridView"/>, <see cref="ListView"/>, <see cref="ListBox"/> and
///          <see cref="CheckedListBox"/>. The menu is built when it opens: a button command is shown if its button is visible
///          and enabled like the button, and clicking it clicks the button, so the menu has no logic of its own. Select All is
///          only offered in lists with multiple selection.</para>
///          <para>A right click selects the row under the mouse first if it is not selected, so that the commands work on it.</para>
///          <para><see cref="Attach"/> can be called again for the same list to add buttons, for example when a grid is created by
///          one helper and placed next to its buttons by another. A list that has a context menu of its own is left alone.</para></remarks>
/// <example><code>
/// DataGridView grid = new();
/// Button add = new() { Text = "&amp;Add" }, remove = new() { Text = "&amp;Remove" };
/// ListCommands.Attach(grid, add, remove);
/// </code></example>
[SupportedOSPlatform("windows")]
public static class ListCommands
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>States by list.</summary>
	private static readonly ConditionalWeakTable<Control, _State> _States = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the buttons attached to a list.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the buttons in the order of the menu, an empty list if the list has no menu of this class.</returns>
	internal static IReadOnlyList<Button> _GetButtons(Control list)
	{
		return (_States.TryGetValue(list, out _State? state) ? state._Buttons.ToArray() : []);
	}


	/// <summary>Builds the menu of a list as it is shown when it opens.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the menu, NULL if the list has no menu of this class.</returns>
	internal static ContextMenuStrip? _Build(Control list)
	{
		if(!_States.TryGetValue(list, out _State? state)) { return null; }

		ContextMenuStrip menu = state._Menu;
		foreach(ToolStripItem i in menu.Items.Cast<ToolStripItem>().ToArray()) { i.Dispose(); }
		menu.Items.Clear();

		foreach(Button i in state._Buttons)
		{
			if(i.IsDisposed || (!i.Visible)) continue;

			Button button = i;
			ToolStripMenuItem item = new(button.Text) { Enabled = button.Enabled };
			item.Click += (s, e) => { if(button.Enabled && button.Visible) { button.PerformClick(); } };
			menu.Items.Add(item);
		}
		if(menu.Items.Count > 0) { menu.Items.Add(new ToolStripSeparator()); }

		ToolStripMenuItem copy = new("dbclient:list.copy".LookUp("&Copy")) { Enabled = _CanCopy(list) };
		if(list is DataGridView) { copy.ShortcutKeyDisplayString = "Ctrl+C"; }
		copy.Click += (s, e) => _Copy(list);
		menu.Items.Add(copy);

		if(list is CheckedListBox checkedList)
		{
			bool enabled = (checkedList.Enabled && (checkedList.Items.Count > 0));
			ToolStripMenuItem checkAll = new("dbclient:list.checkall".LookUp("C&heck All")) { Enabled = enabled };
			ToolStripMenuItem uncheckAll = new("dbclient:list.uncheckall".LookUp("&Uncheck All")) { Enabled = enabled };
			checkAll.Click += (s, e) => _SetChecked(checkedList, true);
			uncheckAll.Click += (s, e) => _SetChecked(checkedList, false);
			menu.Items.Add(checkAll);
			menu.Items.Add(uncheckAll);
		}
		else if(_HasMultiSelect(list))
		{
			ToolStripMenuItem selectAll = new("dbclient:list.selectall".LookUp("Select &All")) { Enabled = (_Count(list) > 0) };
			selectAll.Click += (s, e) => _SelectAll(list);
			menu.Items.Add(selectAll);
		}

		return menu;
	}


	/// <summary>Selects the row at a point of a list if it is not selected.</summary>
	/// <param name="list">List.</param>
	/// <param name="point">Point in client coordinates of the list.</param>
	internal static void _SelectAt(Control list, Point point)
	{
		if(list is DataGridView grid)
		{
			DataGridView.HitTestInfo hit = grid.HitTest(point.X, point.Y);
			if((hit.RowIndex < 0) || (hit.ColumnIndex < 0)) return;
			if(grid.Rows[hit.RowIndex].Selected || grid[hit.ColumnIndex, hit.RowIndex].Selected) return;

			try
			{
				grid.CurrentCell = grid[hit.ColumnIndex, hit.RowIndex];
			}
			catch(InvalidOperationException) {}
		}
		else if(list is ListView view)
		{
			ListViewItem? item = view.GetItemAt(point.X, point.Y);
			if((item is null) || item.Selected) return;

			foreach(ListViewItem i in view.SelectedItems.Cast<ListViewItem>().ToArray()) { i.Selected = false; }
			item.Selected = true;
			item.Focused = true;
		}
		else if(list is ListBox box)
		{
			int n = box.IndexFromPoint(point);
			if((n < 0) || (box.SelectionMode == SelectionMode.None) || box.GetSelected(n)) return;

			if(box.SelectionMode == SelectionMode.One) { box.SelectedIndex = n; }
			else
			{
				box.ClearSelected();
				box.SetSelected(n, true);
			}
		}
	}


	/// <summary>Gets the selected rows of a list as text, the values of a row separated by tabs.</summary>
	/// <param name="list">List (no grid).</param>
	/// <returns>Returns the text, empty if nothing is selected.</returns>
	internal static string _GetText(Control list)
	{
		StringBuilder rval = new();

		if(list is ListView view)
		{
			foreach(ListViewItem i in view.SelectedItems)
			{
				rval.AppendLine(string.Join("\t", i.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(m => m.Text)));
			}
		}
		else if(list is ListBox box)
		{
			foreach(int i in box.SelectedIndices) { rval.AppendLine(box.GetItemText(box.Items[i])); }
		}

		return rval.ToString().TrimEnd('\r', '\n');
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a control is a supported list.</summary>
	/// <param name="list">Control.</param>
	/// <returns>Returns TRUE if the control is supported.</returns>
	private static bool _IsSupported(Control list)
	{
		return ((list is DataGridView) || (list is ListView) || (list is ListBox));
	}


	/// <summary>Gets if a list allows multiple selection.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns TRUE if several rows can be selected.</returns>
	private static bool _HasMultiSelect(Control list)
	{
		return list switch
		{
			DataGridView grid => grid.MultiSelect,
			ListView view => view.MultiSelect,
			ListBox box => ((box.SelectionMode == SelectionMode.MultiSimple) || (box.SelectionMode == SelectionMode.MultiExtended)),
			_ => false
		};
	}


	/// <summary>Gets the number of rows of a list.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns the number of rows.</returns>
	private static int _Count(Control list)
	{
		return list switch
		{
			DataGridView grid => grid.Rows.Count,
			ListView view => view.Items.Count,
			ListBox box => box.Items.Count,
			_ => 0
		};
	}


	/// <summary>Gets if a list has a selection that can be copied.</summary>
	/// <param name="list">List.</param>
	/// <returns>Returns TRUE if Copy is enabled.</returns>
	private static bool _CanCopy(Control list)
	{
		return list switch
		{
			DataGridView grid => ((grid.ClipboardCopyMode != DataGridViewClipboardCopyMode.Disable) && (grid.GetCellCount(DataGridViewElementStates.Selected) > 0)),
			ListView view => (view.SelectedItems.Count > 0),
			ListBox box => (box.SelectedIndices.Count > 0),
			_ => false
		};
	}


	/// <summary>Copies the selected rows of a list to the clipboard.</summary>
	/// <param name="list">List.</param>
	private static void _Copy(Control list)
	{
		try
		{
			if(list is DataGridView grid)
			{
				if(grid.GetClipboardContent() is DataObject data) { Clipboard.SetDataObject(data, true); }
				return;
			}

			string text = _GetText(list);
			if(text.Length > 0) { Clipboard.SetText(text); }
		}
		catch(ExternalException) {}
	}


	/// <summary>Selects all rows of a list.</summary>
	/// <param name="list">List.</param>
	private static void _SelectAll(Control list)
	{
		if(list is DataGridView grid) { grid.SelectAll(); }
		else if(list is ListView view)
		{
			view.BeginUpdate();
			foreach(ListViewItem i in view.Items) { i.Selected = true; }
			view.EndUpdate();
		}
		else if(list is ListBox box)
		{
			box.BeginUpdate();
			for(int i = 0; i < box.Items.Count; i++) { box.SetSelected(i, true); }
			box.EndUpdate();
		}
	}


	/// <summary>Checks or unchecks all items of a checked list.</summary>
	/// <param name="list">List.</param>
	/// <param name="value">Determines if the items are checked.</param>
	private static void _SetChecked(CheckedListBox list, bool value)
	{
		for(int i = 0; i < list.Items.Count; i++) { list.SetItemChecked(i, value); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gives a list a context menu with the commands of its buttons, Copy and Select All.</summary>
	/// <param name="list">List: a <see cref="DataGridView"/>, <see cref="ListView"/>, <see cref="ListBox"/> or
	///                    <see cref="CheckedListBox"/>.</param>
	/// <param name="buttons">Buttons whose commands the menu offers, in this order; buttons that are attached already are
	///                       skipped.</param>
	/// <returns>Returns the menu, NULL if the list has a context menu of its own.</returns>
	/// <exception cref="ArgumentException">Thrown when the control is not a supported list.</exception>
	public static ContextMenuStrip? Attach(Control list, params Button[] buttons)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(buttons);
		if(!_IsSupported(list)) { throw new ArgumentException("The control is not a supported list.", nameof(list)); }

		if(!_States.TryGetValue(list, out _State? state))
		{
			if(list.ContextMenuStrip is not null) { return null; }

			state = new(list);
			_States.Add(list, state);
			list.ContextMenuStrip = state._Menu;
			list.MouseDown += _List_MouseDown;
			list.Disposed += _List_Disposed;
		}

		foreach(Button i in buttons)
		{
			if((i is not null) && (!state._Buttons.Contains(i))) { state._Buttons.Add(i); }
		}
		return state._Menu;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the MouseDown event of a list: a right click selects the row under the mouse.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _List_MouseDown(object? sender, MouseEventArgs e)
	{
		if((e.Button == MouseButtons.Right) && (sender is Control list)) { _SelectAt(list, e.Location); }
	}


	/// <summary>Handles the Disposed event of a list: disposes its menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _List_Disposed(object? sender, EventArgs e)
	{
		if((sender is Control list) && _States.TryGetValue(list, out _State? state))
		{
			_States.Remove(list);
			state._Menu.Dispose();
		}
	}


	/// <summary>Handles the Opening event of a menu: builds it, cancels it if it is empty.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		if((sender is not ContextMenuStrip menu) || (menu.Tag is not Control list) || (_Build(list) is null))
		{
			e.Cancel = true;
			return;
		}

		ThemeManager.Apply(menu, ThemeManager.GetTheme(list));
		e.Cancel = (menu.Items.Count == 0);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _State                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class holds the menu and the buttons of a list.</summary>
	[SupportedOSPlatform("windows")]
	private sealed class _State
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="list">List.</param>
		public _State(Control list)
		{
			_Menu = new() { Tag = list };
			_Menu.Opening += _Menu_Opening;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the menu.</summary>
		internal ContextMenuStrip _Menu
		{
			get;
		}


		/// <summary>Gets the buttons.</summary>
		internal List<Button> _Buttons
		{
			get;
		} = [];
	}
}
