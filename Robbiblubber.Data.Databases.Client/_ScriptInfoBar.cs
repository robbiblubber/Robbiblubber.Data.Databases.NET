namespace Robbiblubber.Data.Databases.Client;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the info bar below the editor of a script tab: the cursor position, the selection, the statement
///          at the cursor, the size of the script, and the encoding and line breaks of its file.</summary>
/// <remarks><para>The bar is updated shortly after the text or the selection has changed, so that typing does not wait for it.</para>
///          <para>Columns count a tab as <see cref="_TAB_WIDTH"/> characters, like the editor shows it. Lines and characters are
///          counted in the text of the editor, which has LF line breaks; a script without a file shows the encoding and line breaks
///          it would be saved with.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ScriptInfoBar: StatusStrip
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Tab width in characters.</summary>
	private const int _TAB_WIDTH = 4;

	/// <summary>Delay after a change before the bar is updated, in milliseconds.</summary>
	private const int _DELAY = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Script tab.</summary>
	private readonly _ScriptPage _Page;

	/// <summary>Timer that delays updates.</summary>
	private readonly System.Windows.Forms.Timer _Timer = new() { Interval = _DELAY };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="page">Script tab.</param>
	internal _ScriptInfoBar(_ScriptPage page): base()
	{
		_Page = page;

		Dock = DockStyle.Bottom;
		SizingGrip = false;
		ShowItemToolTips = true;
		TabStop = false;

		_LabelPosition = _CreateLabel();
		_LabelSelection = _CreateLabel();
		_LabelStatement = _CreateLabel();
		_LabelSize = _CreateLabel();
		_LabelEncoding = _CreateLabel();
		_LabelNewLine = _CreateLabel();
		Items.AddRange([_LabelPosition, _LabelSelection, _LabelStatement, new ToolStripStatusLabel() { Spring = true }, _LabelSize, _LabelEncoding, _LabelNewLine]);

		_Timer.Tick += _Timer_Tick;
		_Page._Editor.TextChanged += _Editor_Changed;
		_Page._Editor.SelectionChanged += _Editor_Changed;
		_Update();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the label that shows the cursor position.</summary>
	internal ToolStripStatusLabel _LabelPosition
	{
		get;
	}


	/// <summary>Gets the label that shows the selection; it is hidden while nothing is selected.</summary>
	internal ToolStripStatusLabel _LabelSelection
	{
		get;
	}


	/// <summary>Gets the label that shows the statement at the cursor; it is hidden while the editor has no SQL language.</summary>
	internal ToolStripStatusLabel _LabelStatement
	{
		get;
	}


	/// <summary>Gets the label that shows the number of lines and characters.</summary>
	internal ToolStripStatusLabel _LabelSize
	{
		get;
	}


	/// <summary>Gets the label that shows the encoding.</summary>
	internal ToolStripStatusLabel _LabelEncoding
	{
		get;
	}


	/// <summary>Gets the label that shows the line breaks.</summary>
	internal ToolStripStatusLabel _LabelNewLine
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the name of an encoding as the bar shows it.</summary>
	/// <param name="encoding">Encoding.</param>
	/// <returns>Returns the name, for example <c>UTF-8</c>, <c>UTF-8 BOM</c>, <c>UTF-16 LE</c> or <c>ANSI 1252</c>.</returns>
	internal static string _GetEncodingName(Encoding encoding)
	{
		bool bom = (encoding.Preamble.Length > 0);

		return encoding.CodePage switch
		{
			65001 => (bom ? "UTF-8 BOM" : "UTF-8"),
			1200 => "UTF-16 LE",
			1201 => "UTF-16 BE",
			_ => ("ANSI " + encoding.CodePage.ToString(CultureInfo.InvariantCulture))
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Updates the bar now.</summary>
	internal void _Update()
	{
		_Timer.Stop();

		SqlEditor editor = _Page._Editor;
		SqlDocument? doc = editor.Document;
		string text = (doc?.Text ?? editor.Text);
		int start = Math.Min(editor.SelectionStart, text.Length);
		int length = Math.Min(editor.SelectionLength, text.Length - start);

		int lineStart = (text.LastIndexOf('\n', Math.Max(start - 1, 0), start) + 1);
		int line = (text.AsSpan(0, lineStart).Count('\n') + 1);
		_LabelPosition.Text = "rqoon:info.position".LookUp("Ln $LINE, Col $COL", ("LINE", _Format(line)), ("COL", _Format(_GetColumn(text, lineStart, start))));

		_LabelSelection.Visible = (length > 0);
		if(length > 0)
		{
			int lines = (text.AsSpan(start, length).Count('\n') + 1);
			_LabelSelection.Text = ((lines > 1) ? "rqoon:info.selectionlines".LookUp("$COUNT selected ($LINES lines)", ("COUNT", _Format(length)), ("LINES", _Format(lines)))
												: "rqoon:info.selection".LookUp("$COUNT selected", ("COUNT", _Format(length))));
		}

		_LabelStatement.Visible = (doc is not null);
		if(doc is not null)
		{
			IReadOnlyList<SqlStatement> statements = doc.Statements;
			SqlStatement? statement = doc.GetStatementAt(start);
			int index = ((statement is null) ? -1 : _IndexOf(statements, statement));

			_LabelStatement.Text = ((index < 0) ? "rqoon:info.statements".LookUp("$COUNT statements", ("COUNT", _Format(statements.Count)))
												: "rqoon:info.statement".LookUp("Statement $N of $COUNT", ("N", _Format(index + 1)), ("COUNT", _Format(statements.Count))));
		}

		_LabelSize.Text = "rqoon:info.size".LookUp("$LINES lines, $CHARS characters", ("LINES", _Format(text.AsSpan().Count('\n') + 1)), ("CHARS", _Format(text.Length)));

		_ScriptFile? file = _Page._File;
		Encoding encoding = (file?._Encoding ?? new UTF8Encoding(false));
		string newLine = (file?._NewLine ?? "\r\n");
		_LabelEncoding.Text = _GetEncodingName(encoding);
		_LabelEncoding.ToolTipText = ((file is null) ? "rqoon:info.newencoding".LookUp("The script will be saved in this encoding.") : encoding.EncodingName);
		_LabelNewLine.Text = ((newLine == "\n") ? "LF" : "CRLF");
		_LabelNewLine.ToolTipText = ((file is null) ? "rqoon:info.newnewline".LookUp("The script will be saved with these line breaks.") : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a label.</summary>
	/// <returns>Returns the label.</returns>
	private static ToolStripStatusLabel _CreateLabel()
	{
		return new ToolStripStatusLabel() { Padding = new Padding(6, 0, 6, 0) };
	}


	/// <summary>Formats a number.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the number with group separators of the current culture.</returns>
	private static string _Format(int value)
	{
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}


	/// <summary>Gets the column of a position, counting a tab as up to <see cref="_TAB_WIDTH"/> characters.</summary>
	/// <param name="text">Text.</param>
	/// <param name="lineStart">Start of the line.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the column, starting at 1.</returns>
	private static int _GetColumn(string text, int lineStart, int position)
	{
		int rval = 0;

		for(int i = lineStart; i < position; i++)
		{
			rval = ((text[i] == '\t') ? ((rval / _TAB_WIDTH + 1) * _TAB_WIDTH) : (rval + 1));
		}
		return (rval + 1);
	}


	/// <summary>Gets the index of a statement.</summary>
	/// <param name="statements">Statements, in the order of the text.</param>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the index, -1 if the statement is not in the list.</returns>
	private static int _IndexOf(IReadOnlyList<SqlStatement> statements, SqlStatement statement)
	{
		int lo = 0, hi = statements.Count;

		while(lo < hi)
		{
			int mid = (lo + hi) >> 1;
			if(statements[mid].Start < statement.Start) { lo = mid + 1; } else { hi = mid; }
		}
		return (((lo < statements.Count) && (statements[lo] == statement)) ? lo : -1);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] StatusStrip                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Page._Editor.TextChanged -= _Editor_Changed;
			_Page._Editor.SelectionChanged -= _Editor_Changed;
			_Timer.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Editor text or selection changed: the bar is updated shortly.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_Changed(object? sender, EventArgs e)
	{
		_Timer.Stop();
		_Timer.Start();
	}


	/// <summary>Timer elapsed: the bar is updated.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Timer_Tick(object? sender, EventArgs e)
	{
		_Update();
	}
}
