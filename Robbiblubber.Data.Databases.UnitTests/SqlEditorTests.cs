namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class contains tests for the SQL editor.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SqlEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Form that hosts the editor.</summary>
	private Form _Form = null!;

	/// <summary>Editor.</summary>
	private SqlEditor _Editor = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates the editor in a form off screen.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Form = new Form() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false, Size = new(400, 300) };
		_Editor = new SqlEditor() { Dock = DockStyle.Fill, Language = SqliteLanguage.Instance };
		_Form.Controls.Add(_Editor);
		_Form.Show();
		Application.DoEvents();
	}


	/// <summary>Closes the form.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Editor.Dispose();
		_Form.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Tests the text that is executed: the selection or the whole text.</summary>
	[Test]
	public void ExecutionText()
	{
		_Editor.Text = "SELECT 1;\nSELECT 2;";

		Assert.That(_Editor.GetExecutionText(out int offset), Is.EqualTo("SELECT 1;\nSELECT 2;"));
		Assert.That(offset, Is.EqualTo(0));

		_Editor.Select(10, 8);
		Assert.That(_Editor.GetExecutionText(out offset), Is.EqualTo("SELECT 2"));
		Assert.That(offset, Is.EqualTo(10));
	}


	/// <summary>Tests that soft line breaks (vertical tab, from Shift+Enter or pasted text) are returned as line breaks.</summary>
	[Test]
	public void ExecutionText_SoftLineBreaks()
	{
		_Editor.Text = "BEGIN\v  NULL;\vEND;";

		Assert.That(_Editor.Text, Is.EqualTo("BEGIN\n  NULL;\nEND;"));
		Assert.That(_Editor.GetExecutionText(out int _), Is.EqualTo("BEGIN\n  NULL;\nEND;"));

		_Editor.Select(0, 8);
		Assert.That(_Editor.GetExecutionText(out int _), Is.EqualTo("BEGIN\n  "));
	}


	/// <summary>Tests the statement at the cursor.</summary>
	[Test]
	public void CurrentStatement()
	{
		_Editor.Text = "SELECT 1;\nSELECT 2;";

		_Editor.Select(2, 0);
		Assert.That(_Editor.GetCurrentStatement()!.Text, Is.EqualTo("SELECT 1"));

		_Editor.Select(14, 0);
		Assert.That(_Editor.GetCurrentStatement()!.Text, Is.EqualTo("SELECT 2"));

		_Editor.Language = null;
		Assert.That(_Editor.GetCurrentStatement(), Is.Null);
	}


	/// <summary>Tests that inserted text can be undone.</summary>
	[Test]
	public void InsertText()
	{
		int changed = 0;

		_Editor.Text = "SELECT  FROM t;";
		_Editor.ClearUndo();
		_Editor.TextChanged += (s, e) => changed++;
		_Editor.Select(7, 0);
		_Editor.InsertText("name");

		Assert.That(_Editor.Text, Is.EqualTo("SELECT name FROM t;"));
		Assert.That(changed, Is.EqualTo(1));
		Assert.That(_Editor.CanUndo, Is.True);

		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("SELECT  FROM t;"));
	}


	/// <summary>Tests the highlight of the current statement: it is not recorded for undo and does not raise TextChanged.</summary>
	[Test]
	public void HighlightCurrentStatement()
	{
		int changed = 0;

		_Editor.Colors.CurrentStatementColor = Color.Yellow;
		_Editor.Text = "SELECT 1;\nSELECT 2;";
		_Editor.ClearUndo();
		_Editor.Select(14, 0);
		_Editor.TextChanged += (s, e) => changed++;
		_Editor._UpdateHighlight();

		Assert.That(_Editor.CanUndo, Is.False);
		Assert.That(changed, Is.EqualTo(0));

		_Editor.Select(12, 1);
		Assert.That(_Editor.SelectionBackColor.ToArgb(), Is.EqualTo(Color.Yellow.ToArgb()));
		_Editor.Select(2, 1);
		Assert.That(_Editor.SelectionBackColor.ToArgb(), Is.Not.EqualTo(Color.Yellow.ToArgb()));

		_Editor.HighlightCurrentStatement = false;
		_Editor._UpdateHighlight();
		_Editor.Select(12, 1);
		Assert.That(_Editor.SelectionBackColor.ToArgb(), Is.Not.EqualTo(Color.Yellow.ToArgb()));
	}


	/// <summary>Tests that a text with one statement is not highlighted.</summary>
	[Test]
	public void HighlightSingleStatement()
	{
		_Editor.Colors.CurrentStatementColor = Color.Yellow;
		_Editor.Text = "SELECT 1;";
		_Editor.Select(3, 0);
		_Editor._UpdateHighlight();

		_Editor.Select(3, 1);
		Assert.That(_Editor.SelectionBackColor.ToArgb(), Is.Not.EqualTo(Color.Yellow.ToArgb()));
	}


	/// <summary>Tests the syntax colors.</summary>
	[Test]
	public void SyntaxColors()
	{
		_SetColors();
		_Editor.Text = "SELECT count(*), t.text, 'x', 42, :p FROM t -- c\nCREATE TABLE u (a INTEGER, \"b c\" TEXT);";
		_Editor._ColorSyntax();

		Assert.That(_ColorAt(0), Is.EqualTo(Color.Blue.ToArgb()));
		Assert.That(_ColorAt(7), Is.EqualTo(Color.Orange.ToArgb()));
		Assert.That(_ColorAt(12), Is.EqualTo(Color.Gray.ToArgb()));
		Assert.That(_ColorAt(17), Is.EqualTo(Color.Black.ToArgb()));
		Assert.That(_ColorAt(19), Is.EqualTo(Color.Black.ToArgb()));
		Assert.That(_ColorAt(25), Is.EqualTo(Color.Red.ToArgb()));
		Assert.That(_ColorAt(30), Is.EqualTo(Color.Teal.ToArgb()));
		Assert.That(_ColorAt(34), Is.EqualTo(Color.Purple.ToArgb()));
		Assert.That(_ColorAt(44), Is.EqualTo(Color.Green.ToArgb()));
		Assert.That(_ColorAt(_Editor.Text.IndexOf("INTEGER")), Is.EqualTo(Color.Brown.ToArgb()));
		Assert.That(_ColorAt(_Editor.Text.IndexOf("\"b c\"")), Is.EqualTo(Color.Navy.ToArgb()));
		Assert.That(_ColorAt(_Editor.Text.IndexOf("TEXT")), Is.EqualTo(Color.Brown.ToArgb()));
	}


	/// <summary>Tests the color overrides for light and dark themes.</summary>
	[Test]
	public void ThemeColors()
	{
		SqlEditorColors colors = new() { Theme = Theme.LIGHT };
		int changed = 0;
		colors.Changed += (_, _) => changed++;

		Assert.That(colors.GetColor(SqlEditorColorSlot.KEYWORD), Is.EqualTo(colors.GetDefaultColor(SqlEditorColorSlot.KEYWORD, Theme.LIGHT)));
		Assert.That(colors.GetDefaultColor(SqlEditorColorSlot.KEYWORD, Theme.DARK), Is.Not.EqualTo(colors.GetDefaultColor(SqlEditorColorSlot.KEYWORD, Theme.LIGHT)));

		colors.KeywordColor = Color.Blue;
		colors.SetThemeColor(SqlEditorColorSlot.KEYWORD, false, Color.Red);
		colors.SetThemeColor(SqlEditorColorSlot.KEYWORD, true, Color.Green);
		Assert.That(changed, Is.EqualTo(3));
		Assert.That(colors.GetThemeColor(SqlEditorColorSlot.KEYWORD, false), Is.EqualTo(Color.Red));
		Assert.That(colors.GetThemeColor(SqlEditorColorSlot.KEYWORD, true), Is.EqualTo(Color.Green));
		Assert.That(colors.KeywordColor, Is.EqualTo(Color.Blue));
		Assert.That(colors.GetColor(SqlEditorColorSlot.KEYWORD), Is.EqualTo(Color.Red));

		colors.Theme = Theme.DARK;
		Assert.That(colors.GetColor(SqlEditorColorSlot.KEYWORD), Is.EqualTo(Color.Green));

		colors.SetThemeColor(SqlEditorColorSlot.KEYWORD, true, Color.Empty);
		Assert.That(colors.GetColor(SqlEditorColorSlot.KEYWORD), Is.EqualTo(Color.Blue));

		colors.KeywordColor = Color.Empty;
		Assert.That(colors.GetColor(SqlEditorColorSlot.KEYWORD), Is.EqualTo(colors.GetDefaultColor(SqlEditorColorSlot.KEYWORD, Theme.DARK)));

		SqlEditorColors copy = new();
		copy.CopyFrom(colors);
		Assert.That(copy.GetThemeColor(SqlEditorColorSlot.KEYWORD, false), Is.EqualTo(Color.Red));

		colors.Reset();
		Assert.That(colors.IsDefault, Is.True);
		Assert.That(colors.GetThemeColor(SqlEditorColorSlot.KEYWORD, false), Is.EqualTo(Color.Empty));
		Assert.That(() => colors.SetThemeColor((SqlEditorColorSlot) 15, false, Color.Red), Throws.InstanceOf<ArgumentOutOfRangeException>());
	}


	/// <summary>Tests that the editor uses the color override for the kind of its theme.</summary>
	[Test]
	public void SyntaxColorsPerTheme()
	{
		_Editor.Colors.Theme = Theme.DARK;
		_Editor.Colors.KeywordColor = Color.Blue;
		_Editor.Colors.SetThemeColor(SqlEditorColorSlot.KEYWORD, true, Color.Red);
		_Editor.Colors.SetThemeColor(SqlEditorColorSlot.STRING, false, Color.Green);
		_Editor.Text = "SELECT 'x';";
		_Editor._ColorSyntax();

		Assert.That(_ColorAt(0), Is.EqualTo(Color.Red.ToArgb()));
		Assert.That(_ColorAt(7), Is.EqualTo(_Editor.Colors.GetDefaultColor(SqlEditorColorSlot.STRING, Theme.DARK).ToArgb()));

		_Editor.Colors.Theme = Theme.LIGHT;
		_Editor._ColorSyntax();

		Assert.That(_ColorAt(0), Is.EqualTo(Color.Blue.ToArgb()));
		Assert.That(_ColorAt(7), Is.EqualTo(Color.Green.ToArgb()));
	}


	/// <summary>Tests that colors follow changes of the text.</summary>
	[Test]
	public void SyntaxColorsAfterChange()
	{
		_SetColors();
		_Editor.Text = "SELECT a FROM t;";
		_Editor._ColorSyntax();
		_Editor.Select(_Editor.TextLength, 0);
		_Editor.InsertText(" -- note");
		_Editor._ColorSyntax();

		Assert.That(_Editor._SyntaxError, Is.Null);
		Assert.That(_Editor.Document!.Text, Is.EqualTo(_Editor.Text));
		string state = _Editor._SyntaxState;
		string colors = string.Join(" ", Enumerable.Range(0, _Editor.TextLength).Select(m => Color.FromArgb(_ColorAt(m)).Name));
		Assert.That(_ColorAt(_Editor.TextLength - 2), Is.EqualTo(Color.Green.ToArgb()), $"{state}; colors: {colors}");

		_Editor.Select(7, 0);
		_Editor.InsertText("'");
		_Editor._ColorSyntax();

		Assert.That(_ColorAt(10), Is.EqualTo(Color.Magenta.ToArgb()));
		Assert.That(_ColorAt(_Editor.TextLength - 2), Is.EqualTo(Color.Magenta.ToArgb()));
	}


	/// <summary>Tests that typing is undone by words and that deleting a selection is an undo step of its own.</summary>
	[Test]
	public void UndoByWords()
	{
		_Editor.Text = "x";
		_Editor.ClearUndo();
		_Editor.Select(0, 1);
		_Press(Keys.Delete);
		_Type("\nSELECT * FROM ");
		Assert.That(_Editor.Text, Is.EqualTo("\nSELECT * FROM "));

		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("\nSELECT * "));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("\nSELECT "));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("\n"));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.Empty);
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("x"));

		_Editor.Text = "SELECT a FROM t;";
		_Editor.ClearUndo();
		_Editor.Select(8, 0);
		_Type(", bb");
		_Press(Keys.Back);
		Assert.That(_Editor.Text, Is.EqualTo("SELECT a, b FROM t;"));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("SELECT a, bb FROM t;"));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("SELECT a,  FROM t;"));
		_Editor.Undo();
		Assert.That(_Editor.Text, Is.EqualTo("SELECT a FROM t;"));
	}


	/// <summary>Tests that a read-only control is colored as well, like the definitions in the results.</summary>
	[Test]
	public void SyntaxColorsReadOnly()
	{
		RichTextBox box = new() { Dock = DockStyle.Top, ReadOnly = true };
		_Form.Controls.Add(box);
		SqlEditorColors colors = new() { KeywordColor = Color.Blue, StringColor = Color.Red };

		using(_SqlHighlighter h = new(box, colors, false) { _Language = SqliteLanguage.Instance })
		{
			box.Text = "SELECT 'x';";
			h._ColorAll();

			Assert.That(h._LastError, Is.Null);
			box.Select(0, 1);
			Assert.That(box.SelectionColor.ToArgb(), Is.EqualTo(Color.Blue.ToArgb()));
			box.Select(8, 1);
			Assert.That(box.SelectionColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
			Assert.That(box.ReadOnly, Is.True);
		}
		box.Dispose();
	}


	/// <summary>Tests that a read-only control whose text is set before it gets its handle is colored, like a definition tab that
	///          has not been shown yet.</summary>
	[Test]
	public void SyntaxColorsBeforeHandle()
	{
		RichTextBox box = new() { Dock = DockStyle.Top, ReadOnly = true };
		SqlEditorColors colors = new() { KeywordColor = Color.Blue, StringColor = Color.Red };

		using(_SqlHighlighter h = new(box, colors, false) { _Language = SqliteLanguage.Instance })
		{
			box.Text = "SELECT 'x';";
			Assert.That(box.IsHandleCreated, Is.False);

			_Form.Controls.Add(box);
			Application.DoEvents();
			h._ColorAll();

			box.Select(0, 1);
			Assert.That(box.SelectionColor.ToArgb(), Is.EqualTo(Color.Blue.ToArgb()), h._State);
			box.Select(8, 1);
			Assert.That(box.SelectionColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()), h._State);

			box.Text = "SELECT 'x';";
			h._ColorAll();
			box.Select(0, 1);
			Assert.That(box.SelectionColor.ToArgb(), Is.EqualTo(Color.Blue.ToArgb()), h._State);
		}
		box.Dispose();
	}


	/// <summary>Tests that coloring is neither recorded for undo nor raises TextChanged.</summary>
	[Test]
	public void SyntaxColorsAndUndo()
	{
		int changed = 0;

		_Editor.Text = "SELECT a FROM t;";
		_Editor.ClearUndo();
		_Editor.TextChanged += (s, e) => changed++;
		_Editor._ColorSyntax();

		Assert.That(_Editor.CanUndo, Is.False);
		Assert.That(changed, Is.EqualTo(0));

		_Editor.Select(8, 0);
		_Editor.InsertText(", b");
		_Editor._ColorSyntax();
		_Editor.Undo();

		Assert.That(_Editor.Text, Is.EqualTo("SELECT a FROM t;"));
	}


	/// <summary>Tests that switching the colors off resets the text color, and bold keywords.</summary>
	[Test]
	public void SyntaxColorsOffAndBold()
	{
		_SetColors();
		_Editor.ForeColor = Color.DarkSlateGray;
		_Editor.Text = "SELECT a FROM t;";
		_Editor.BoldKeywords = true;
		_Editor._ColorSyntax();

		_Editor.Select(0, 1);
		Assert.That(_Editor.SelectionFont!.Bold, Is.True);
		_Editor.Select(7, 1);
		Assert.That(_Editor.SelectionFont!.Bold, Is.False);

		_Editor.SyntaxHighlighting = false;
		_Editor._ColorSyntax();
		Assert.That(_ColorAt(0), Is.EqualTo(Color.DarkSlateGray.ToArgb()));
		_Editor.Select(0, 1);
		Assert.That(_Editor.SelectionFont!.Bold, Is.False);
	}


	/// <summary>Tests the colors of client commands.</summary>
	[Test]
	public void SyntaxColorsClientCommand()
	{
		_SetColors();
		_Editor.Text = "/transactions on\nSELECT 1;";
		_Editor._ColorSyntax();

		Assert.That(_ColorAt(1), Is.EqualTo(Color.DeepPink.ToArgb()));
		Assert.That(_ColorAt(14), Is.EqualTo(Color.DeepPink.ToArgb()));
		Assert.That(_ColorAt(17), Is.EqualTo(Color.Blue.ToArgb()));
	}


	/// <summary>Tests the highlight of matching parentheses.</summary>
	[Test]
	public void MatchingBraces()
	{
		_Editor.Colors.MatchingBraceColor = Color.LightBlue;
		_Editor.Colors.UnmatchedBraceColor = Color.Pink;
		_Editor.Text = "SELECT (1 + (2)) FROM t;";

		_Editor.Select(16, 0);
		_Editor._UpdateHighlight();
		Assert.That(_BackColorAt(7), Is.EqualTo(Color.LightBlue.ToArgb()));
		Assert.That(_BackColorAt(15), Is.EqualTo(Color.LightBlue.ToArgb()));
		Assert.That(_BackColorAt(12), Is.Not.EqualTo(Color.LightBlue.ToArgb()));

		_Editor.Select(12, 0);
		_Editor._UpdateHighlight();
		Assert.That(_BackColorAt(12), Is.EqualTo(Color.LightBlue.ToArgb()));
		Assert.That(_BackColorAt(14), Is.EqualTo(Color.LightBlue.ToArgb()));
		Assert.That(_BackColorAt(7), Is.Not.EqualTo(Color.LightBlue.ToArgb()));

		_Editor.Text = "SELECT (1 FROM t; SELECT 2)";
		_Editor.Select(8, 0);
		_Editor._UpdateHighlight();
		Assert.That(_BackColorAt(7), Is.EqualTo(Color.Pink.ToArgb()));

		_Editor.HighlightMatchingBraces = false;
		_Editor._UpdateHighlight();
		Assert.That(_BackColorAt(7), Is.Not.EqualTo(Color.Pink.ToArgb()));
	}



	/// <summary>Tests that dropped files raise FilesDropped instead of being inserted, and are refused without a handler.</summary>
	[Test]
	public void FilesDropped()
	{
		string file = Path.GetTempFileName();
		try
		{
			_DropEditor editor = new() { Text = "SELECT 1;" };
			List<string> dropped = [];
			DataObject data = new(DataFormats.FileDrop, new[] { file, Path.GetTempPath() });

			DragEventArgs e = new(data, 0, 0, 0, DragDropEffects.Copy | DragDropEffects.Move, DragDropEffects.None);
			editor._DragOver(e);
			Assert.That(e.Effect, Is.EqualTo(DragDropEffects.None));

			editor.FilesDropped += (s, a) => dropped.AddRange(a.Files);
			editor._DragOver(e);
			Assert.That(e.Effect, Is.EqualTo(DragDropEffects.Copy));

			editor._Drop(e);
			Assert.That(dropped, Is.EqualTo(new[] { file }));
			Assert.That(editor.Text, Is.EqualTo("SELECT 1;"));
			editor.Dispose();
		}
		finally { File.Delete(file); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sends a window message.</summary>
	/// <param name="hWnd">Window handle.</param>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">Second parameter.</param>
	/// <returns>Returns the result of the message.</returns>
	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Types a text into the editor like the keyboard; a line feed is typed as Enter.</summary>
	/// <param name="text">Text.</param>
	private void _Type(string text)
	{
		foreach(char i in text)
		{
			if(i == '\n') { _Press(Keys.Return); } else { SendMessage(_Editor.Handle, 0x0102, i, IntPtr.Zero); }
		}
	}


	/// <summary>Presses a key in the editor like the keyboard: key down, the character of Backspace and Enter, key up.</summary>
	/// <param name="key">Key.</param>
	private void _Press(Keys key)
	{
		SendMessage(_Editor.Handle, 0x0100, (int) key, IntPtr.Zero);
		if(key is Keys.Back or Keys.Return) { SendMessage(_Editor.Handle, 0x0102, (key == Keys.Back) ? '\b' : '\r', IntPtr.Zero); }
		SendMessage(_Editor.Handle, 0x0101, (int) key, IntPtr.Zero);
	}


	/// <summary>Sets distinct syntax colors.</summary>
	private void _SetColors()
	{
		SqlEditorColors c = _Editor.Colors;

		c.TextColor = Color.Black;
		c.KeywordColor = Color.Blue;
		c.DataTypeColor = Color.Brown;
		c.FunctionColor = Color.Orange;
		c.QuotedIdentifierColor = Color.Navy;
		c.StringColor = Color.Red;
		c.NumberColor = Color.Teal;
		c.CommentColor = Color.Green;
		c.ParameterColor = Color.Purple;
		c.OperatorColor = Color.Gray;
		c.ClientCommandColor = Color.DeepPink;
		c.ErrorColor = Color.Magenta;
	}


	/// <summary>Gets the text color of a character.</summary>
	/// <param name="position">Position.</param>
	/// <returns>Returns the color as ARGB value.</returns>
	private int _ColorAt(int position)
	{
		_Editor.Select(position, 1);
		return _Editor.SelectionColor.ToArgb();
	}


	/// <summary>Gets the background color of a character.</summary>
	/// <param name="position">Position.</param>
	/// <returns>Returns the color as ARGB value.</returns>
	private int _BackColorAt(int position)
	{
		_Editor.Select(position, 1);
		return _Editor.SelectionBackColor.ToArgb();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _DropEditor                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class exposes the drag and drop handling of the editor.</summary>
	private sealed class _DropEditor: SqlEditor
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal methods                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Drags data over the editor.</summary>
		/// <param name="e">Event arguments.</param>
		internal void _DragOver(DragEventArgs e)
		{
			OnDragOver(e);
		}


		/// <summary>Drops data on the editor.</summary>
		/// <param name="e">Event arguments.</param>
		internal void _Drop(DragEventArgs e)
		{
			OnDragDrop(e);
		}
	}
}
