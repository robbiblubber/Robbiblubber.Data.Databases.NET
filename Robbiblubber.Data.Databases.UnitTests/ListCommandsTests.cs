namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests <see cref="ListCommands"/>.</summary>
[TestFixture][Apartment(ApartmentState.STA)][SupportedOSPlatform("windows")][NonParallelizable]
public class ListCommandsTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Form that holds the controls.</summary>
	private Form _Form = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates and shows the form.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Form = new() { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), Size = new Size(600, 400), ShowInTaskbar = false };
		_Form.Show();
	}


	/// <summary>Closes the form.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Form.Close();
		_Form.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a grid with three rows on the form.</summary>
	/// <param name="multiSelect">Determines if several rows can be selected.</param>
	/// <returns>Returns the grid.</returns>
	private DataGridView _CreateGrid(bool multiSelect = false)
	{
		DataGridView rval = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, MultiSelect = multiSelect,
									SelectionMode = DataGridViewSelectionMode.FullRowSelect };
		rval.Columns.Add("a", "A");
		rval.Columns.Add("b", "B");
		rval.Rows.Add("a1", "b1");
		rval.Rows.Add("a2", "b2");
		rval.Rows.Add("a3", "b3");
		_Form.Controls.Add(rval);
		Application.DoEvents();

		return rval;
	}


	/// <summary>Creates a button on the form.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the button.</returns>
	private Button _CreateButton(string text)
	{
		Button rval = new() { Text = text, Dock = DockStyle.Bottom };
		_Form.Controls.Add(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Attach sets the menu once and adds buttons without duplicates.</summary>
	[Test]
	public void Attach_MergesButtons()
	{
		DataGridView grid = _CreateGrid();
		Button add = _CreateButton("&Add"), remove = _CreateButton("&Remove");

		ContextMenuStrip? menu = ListCommands.Attach(grid);
		Assert.That(menu, Is.Not.Null);
		Assert.That(grid.ContextMenuStrip, Is.SameAs(menu));

		Assert.That(ListCommands.Attach(grid, add, remove), Is.SameAs(menu));
		Assert.That(ListCommands.Attach(grid, remove), Is.SameAs(menu));
		Assert.That(ListCommands._GetButtons(grid), Is.EqualTo(new[] { add, remove }));
	}


	/// <summary>A list with a menu of its own and unsupported controls are handled.</summary>
	[Test]
	public void Attach_OwnMenuAndUnsupported()
	{
		DataGridView grid = _CreateGrid();
		using ContextMenuStrip own = new();
		grid.ContextMenuStrip = own;

		Assert.That(ListCommands.Attach(grid), Is.Null);
		Assert.That(grid.ContextMenuStrip, Is.SameAs(own));
		Assert.That(() => ListCommands.Attach(new TextBox()), Throws.ArgumentException);
	}


	/// <summary>The menu mirrors the buttons: text, enabled state, hidden buttons are left out; then Copy follows.</summary>
	[Test]
	public void Build_MirrorsButtons()
	{
		DataGridView grid = _CreateGrid();
		Button add = _CreateButton("&Add"), remove = _CreateButton("&Remove"), hidden = _CreateButton("&Hidden");
		remove.Enabled = false;
		hidden.Visible = false;
		ListCommands.Attach(grid, add, remove, hidden);

		ContextMenuStrip menu = ListCommands._Build(grid)!;
		Assert.That(menu.Items.Cast<ToolStripItem>().Select(m => (m is ToolStripSeparator) ? "-" : m.Text),
					Is.EqualTo(new[] { "&Add", "&Remove", "-", "&Copy" }));
		Assert.That(menu.Items[0].Enabled, Is.True);
		Assert.That(menu.Items[1].Enabled, Is.False);
	}


	/// <summary>Clicking a command clicks its button.</summary>
	[Test]
	public void Build_ClickPerformsButton()
	{
		DataGridView grid = _CreateGrid();
		Button add = _CreateButton("&Add");
		int n = 0;
		add.Click += (s, e) => n++;
		ListCommands.Attach(grid, add);

		ListCommands._Build(grid)!.Items[0].PerformClick();
		Assert.That(n, Is.EqualTo(1));
	}


	/// <summary>Select All is offered in lists with multiple selection only.</summary>
	[Test]
	public void Build_SelectAll()
	{
		DataGridView single = _CreateGrid(false), multi = _CreateGrid(true);
		ListCommands.Attach(single);
		ListCommands.Attach(multi);

		Assert.That(ListCommands._Build(single)!.Items.Cast<ToolStripItem>().Select(m => m.Text), Is.EqualTo(new[] { "&Copy" }));

		ContextMenuStrip menu = ListCommands._Build(multi)!;
		Assert.That(menu.Items.Cast<ToolStripItem>().Select(m => m.Text), Is.EqualTo(new[] { "&Copy", "Select &All" }));
		menu.Items[1].PerformClick();
		Assert.That(multi.SelectedRows, Has.Count.EqualTo(3));
	}


	/// <summary>Checked lists offer Check All and Uncheck All.</summary>
	[Test]
	public void Build_CheckedList()
	{
		CheckedListBox list = new() { Dock = DockStyle.Fill };
		list.Items.AddRange(new object[] { "a", "b", "c" });
		_Form.Controls.Add(list);
		ListCommands.Attach(list);

		ContextMenuStrip menu = ListCommands._Build(list)!;
		Assert.That(menu.Items.Cast<ToolStripItem>().Select(m => m.Text), Is.EqualTo(new[] { "&Copy", "C&heck All", "&Uncheck All" }));

		menu.Items[1].PerformClick();
		Assert.That(list.CheckedItems, Has.Count.EqualTo(3));
		ListCommands._Build(list)!.Items[2].PerformClick();
		Assert.That(list.CheckedItems, Has.Count.EqualTo(0));
	}


	/// <summary>A right click selects the row under the mouse.</summary>
	[Test]
	public void SelectAt_SelectsRow()
	{
		DataGridView grid = _CreateGrid();
		ListCommands.Attach(grid);
		Rectangle cell = grid.GetCellDisplayRectangle(1, 2, false);

		ListCommands._SelectAt(grid, new Point(cell.Left + 2, cell.Top + 2));
		Assert.That(grid.CurrentCell?.RowIndex, Is.EqualTo(2));
		Assert.That(grid.Rows[2].Selected, Is.True);
	}


	/// <summary>The text of list views and list boxes is copied row by row, the values separated by tabs.</summary>
	[Test]
	public void GetText()
	{
		ListView view = new() { View = View.Details, Dock = DockStyle.Fill };
		view.Columns.Add("A");
		view.Columns.Add("B");
		view.Items.Add(new ListViewItem(new[] { "a1", "b1" }));
		view.Items.Add(new ListViewItem(new[] { "a2", "b2" }));
		_Form.Controls.Add(view);
		view.Items[0].Selected = view.Items[1].Selected = true;

		ListBox box = new() { SelectionMode = SelectionMode.MultiExtended, Dock = DockStyle.Fill };
		box.Items.AddRange(new object[] { "x", "y", "z" });
		_Form.Controls.Add(box);
		box.SetSelected(0, true);
		box.SetSelected(2, true);

		Assert.That(ListCommands._GetText(view), Is.EqualTo("a1\tb1" + Environment.NewLine + "a2\tb2"));
		Assert.That(ListCommands._GetText(box), Is.EqualTo("x" + Environment.NewLine + "z"));
	}
}
