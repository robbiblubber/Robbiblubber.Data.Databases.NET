namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;

using Timer = System.Windows.Forms.Timer;



/// <summary>This control is a text editor for SQL scripts.</summary>
/// <remarks><para>The editor is a <see cref="RichTextBox"/> that behaves like a plain text editor: it uses a fixed-width font, does
///          not wrap lines, pastes and accepts dropped data as plain text and ignores the formatting shortcuts of the rich edit
///          control (for example Ctrl+E or Ctrl+1). Text dragged from a <see cref="CatalogTreeView"/> is inserted at the drop
///          position; files dragged onto the editor raise <see cref="FilesDropped"/>.</para>
///          <para>With a <see cref="Language"/>, the editor knows the tokens and statements of its text and updates them
///          incrementally (<see cref="Document"/>). It colors the syntax (<see cref="SyntaxHighlighting"/>, colors in
///          <see cref="Colors"/>): the visible part at once, the rest while the application is idle.
///          <see cref="GetCurrentStatement"/> gets the statement at the cursor, and <see cref="HighlightCurrentStatement"/>
///          underlays it with <see cref="SqlEditorColors.CurrentStatementColor"/> when the text contains more than one statement;
///          <see cref="HighlightMatchingBraces"/> underlays the parenthesis at the cursor and its partner. All highlights are format
///          changes that are neither recorded for undo nor raise <see cref="Control.TextChanged"/>.</para>
///          <para>Auto completion (<see cref="AutoCompletion"/>) suggests what fits at the cursor: keywords, functions and data
///          types of the language, client commands and, with a <see cref="CatalogCache"/>, tables, views, columns and join
///          conditions from foreign keys. It starts while typing a word, after a dot, after a space where a name is expected
///          (for example after <c>FROM</c>) or with Ctrl+Space. A dot accepts the selected item if the selection is
///          unambiguous.</para>
///          <para>Undo works by words: typing is collected into one undo step until a new word starts after a space, a line
///          break is typed, the editor switches between typing and deleting or the cursor has moved; deleting a selection is a
///          step of its own.</para></remarks>
/// <example><code>
/// editor.Language = provider.Language;
/// SqlStatement? statement = editor.GetCurrentStatement();
/// </code></example>
[SupportedOSPlatform("windows")]
[ToolboxBitmap(typeof(RichTextBox))]
public class SqlEditor: RichTextBox, IThemedControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window message: paste.</summary>
	private const int _WM_PASTE = 0x0302;

	/// <summary>Window message: a character has been typed.</summary>
	private const int _WM_CHAR = 0x0102;

	/// <summary>Window message: a key has been pressed.</summary>
	private const int _WM_KEYDOWN = 0x0100;

	/// <summary>Window message: the following typing starts a new undo step.</summary>
	private const int _EM_STOPGROUPTYPING = 0x0458;

	/// <summary>Last edit: none that typing can continue.</summary>
	private const int _EDIT_NONE = 0;

	/// <summary>Last edit: a character of a word typed.</summary>
	private const int _EDIT_WORD = 1;

	/// <summary>Last edit: a space or tab typed.</summary>
	private const int _EDIT_SPACE = 2;

	/// <summary>Last edit: a line break typed.</summary>
	private const int _EDIT_NEWLINE = 3;

	/// <summary>Last edit: a character deleted.</summary>
	private const int _EDIT_DELETE = 4;

	/// <summary>Window message: replaces the selection.</summary>
	private const int _EM_REPLACESEL = 0x00C2;

	/// <summary>Window message: pastes a specific clipboard format.</summary>
	private const int _EM_PASTESPECIAL = 0x0440;

	/// <summary>Clipboard format: Unicode text.</summary>
	private const int _CF_UNICODETEXT = 13;

	/// <summary>Delay of the statement and parenthesis highlight after a change, in milliseconds.</summary>
	private const int _HIGHLIGHT_DELAY = 60;

	/// <summary>Number of characters of a tab.</summary>
	private const int _TAB_WIDTH = 4;

	/// <summary>Characters that accept the selected auto completion item when typed.</summary>
	private const string _COMMIT_CHARACTERS = ".,();";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formatting shortcuts of the rich edit control that are ignored.</summary>
	private static readonly HashSet<Keys> _FormattingKeys =
	[
		Keys.Control | Keys.L, Keys.Control | Keys.E, Keys.Control | Keys.R, Keys.Control | Keys.J,
		Keys.Control | Keys.D1, Keys.Control | Keys.D2, Keys.Control | Keys.D5,
		Keys.Control | Keys.B, Keys.Control | Keys.I, Keys.Control | Keys.U,
		Keys.Control | Keys.Shift | Keys.A, Keys.Control | Keys.Shift | Keys.L,
		Keys.Control | Keys.Shift | Keys.Oemcomma, Keys.Control | Keys.Shift | Keys.OemPeriod,
		Keys.Control | Keys.Oemplus, Keys.Control | Keys.Shift | Keys.Oemplus,
		Keys.Control | Keys.Enter, Keys.Control | Keys.Shift | Keys.Enter
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Color table.</summary>
	private readonly SqlEditorColors _Colors = new();

	/// <summary>Syntax highlighter.</summary>
	private readonly _SqlHighlighter _Highlighter;

	/// <summary>Determines if the current statement is highlighted.</summary>
	private bool _HighlightCurrentStatement = true;

	/// <summary>Determines if matching parentheses are highlighted.</summary>
	private bool _HighlightMatchingBraces = true;

	/// <summary>Timer that updates the highlight after changes.</summary>
	private readonly Timer _Timer = new();

	/// <summary>Text object model of the control, NULL if not created or not available.</summary>
	private _TextDocument? _Document = null;

	/// <summary>Determines if the text object model is not available.</summary>
	private bool _NoDocument = false;

	/// <summary>Highlighted ranges with their background colors.</summary>
	private List<(int Start, int End, Color Color)> _Highlighted = [];

	/// <summary>Ranges whose background has to be cleared before the next highlight, because the text has changed.</summary>
	private readonly List<(int Start, int End)> _Clear = [];

	/// <summary>Determines if the background of the whole text has to be cleared before the next highlight.</summary>
	private bool _ClearAll = false;

	/// <summary>Determines if the editor is formatting; changes do not raise <see cref="Control.TextChanged"/> meanwhile.</summary>
	private bool _Formatting = false;

	/// <summary>Number of text changes, to find out if replacing the selection has raised <see cref="Control.TextChanged"/>.</summary>
	private int _TextChanges = 0;

	/// <summary>Kind of the last edit by keyboard (<c>_EDIT_*</c>).</summary>
	private int _LastEdit = _EDIT_NONE;

	/// <summary>Cursor position after the last edit by keyboard.</summary>
	private int _LastEditEnd = -1;

	/// <summary>Auto completion provider.</summary>
	private readonly AutoCompletionProvider _Completion = new();

	/// <summary>Parameter help provider.</summary>
	private readonly SignatureHelpProvider _SignatureHelp = new();

	/// <summary>Calls and signatures of the parameter help.</summary>
	private readonly _SqlSignatureSource _Signatures;

	/// <summary>Determines if the parameter help is enabled.</summary>
	private bool _ParameterHelp = true;

	/// <summary>Images of the auto completion list, NULL if not created yet.</summary>
	private CatalogImageList? _ImageList = null;

	/// <summary>Determines if auto completion is enabled.</summary>
	private bool _AutoCompletion = true;

	/// <summary>Determines if auto completion starts while typing.</summary>
	private bool _AutoCompletionOnTyping = true;

	/// <summary>Selected auto completion item, NULL if the list is closed.</summary>
	private IAutoCompletionItem? _CompletionItem = null;

	/// <summary>Character that is being typed, NUL outside of a key press.</summary>
	private char _CommitChar = '\0';

	/// <summary>Text that auto completion analyzes before the text, NULL for none.</summary>
	private string? _CompletionPrefix = null;

	/// <summary>Zoom factor.</summary>
	private float _ZoomValue = 1f;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqlEditor(): base()
	{
		_Highlighter = new(this, _Colors, true);
		_Colors.Changed += _Colors_Changed;

		Font = new Font("Consolas", 10f);
		WordWrap = false;
		AcceptsTab = true;
		DetectUrls = false;
		HideSelection = false;
		ScrollBars = RichTextBoxScrollBars.Both;
		AllowDrop = true;

		_Timer.Interval = _HIGHLIGHT_DELAY;
		_Timer.Tick += _Timer_Tick;

		_Completion.WordCharacters = "_$";
		_Completion.TriggerCharacters = ". (";
		_Completion.CommitCharacters = _COMMIT_CHARACTERS;
		_Completion.AcceptOnSpace = true;
		_Completion.MatchMode = ListMatchMode.FUZZY;
		_Completion.SelectionChanged += _Completion_SelectionChanged;
		_Completion.Accepting += _Completion_Accepting;
		_Completion.SetSource(this, new _SqlCompletionSource(this));
		_Completion.SetAutoCompletionEnabled(this, true);

		_Signatures = new(this);
		_SignatureHelp.AutoCompletion = _Completion;
		_SignatureHelp.HighlightStyle = ListHighlightStyle.COLOR;
		_SignatureHelp.Parser = _Signatures;
		_SignatureHelp.Source = _Signatures;
		_SignatureHelp.SetSignatureHelpEnabled(this, true);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when files are dropped on the editor.</summary>
	/// <remarks>Only while the event has a handler, the editor accepts dragged files; it does not insert them itself. Without a
	///          handler, dragged files are refused.</remarks>
	public event EventHandler<SqlEditorFilesEventArgs>? FilesDropped;


	/// <summary>Occurs when <see cref="Zoom"/> has changed, also by Ctrl and the mouse wheel or Ctrl+0.</summary>
	public event EventHandler? ZoomChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the SQL language of the text, NULL if none.</summary>
	/// <remarks>Without a language, the editor knows no statements.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ISqlLanguage? Language
	{
		get { return _Highlighter._Language; }
		set
		{
			if(_Highlighter._Language == value) return;

			_Highlighter._Language = value;
			_ScheduleHighlight(true);
		}
	}


	/// <summary>Gets or sets the zoom factor of the text, from 0.5 to 4 in tenths; other values are limited to it.</summary>
	/// <remarks>Ctrl and the mouse wheel change it by 0.1 per notch, Ctrl+0 resets it to 1. Unlike
	///          <see cref="RichTextBox.ZoomFactor"/>, it is kept when the font changes.</remarks>
	[Category("Appearance"), DefaultValue(1f), Description("Zoom factor of the text, from 0.5 to 4.")]
	public float Zoom
	{
		get { return _ZoomValue; }
		set
		{
			value = _Zoom._Clamp(value);
			if(value == _ZoomValue) return;

			_ZoomValue = value;
			_Zoom._Apply(this, value);
			OnZoomChanged(EventArgs.Empty);
		}
	}


	/// <summary>Gets the tokens and statements of the text, NULL if there is no <see cref="Language"/>.</summary>
	/// <remarks>The document is updated on every change of the text.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public SqlDocument? Document
	{
		get { return _Highlighter._SqlDocument; }
	}


	/// <summary>Gets the color table.</summary>
	[Category("Appearance")][Description("The colors of the editor: a theme and optional overrides of single colors.")]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
	public SqlEditorColors Colors
	{
		get { return _Colors; }
	}


	/// <summary>Gets or sets if the syntax is colored.</summary>
	[Category("Appearance"), DefaultValue(true)]
	public bool SyntaxHighlighting
	{
		get { return _Highlighter._Enabled; }
		set { _Highlighter._Enabled = value; }
	}


	/// <summary>Gets or sets if keywords are bold.</summary>
	[Category("Appearance"), DefaultValue(false)]
	public bool BoldKeywords
	{
		get { return _Highlighter._BoldKeywords; }
		set { _Highlighter._BoldKeywords = value; }
	}


	/// <summary>Gets or sets if the parenthesis at the cursor and its partner are highlighted.</summary>
	/// <remarks>A parenthesis without a partner is highlighted with <see cref="SqlEditorColors.UnmatchedBraceColor"/>.</remarks>
	[Category("Appearance"), DefaultValue(true)]
	public bool HighlightMatchingBraces
	{
		get { return _HighlightMatchingBraces; }
		set
		{
			if(_HighlightMatchingBraces == value) return;

			_HighlightMatchingBraces = value;
			_ScheduleHighlight();
		}
	}



	/// <summary>Gets or sets if auto completion is enabled.</summary>
	[Category("Behavior"), DefaultValue(true)]
	public bool AutoCompletion
	{
		get { return _AutoCompletion; }
		set
		{
			if(_AutoCompletion == value) return;

			_AutoCompletion = value;
			_Completion.SetAutoCompletionEnabled(this, value);
			if(!value) { _Completion.CloseCompletion(); }
		}
	}


	/// <summary>Gets or sets if auto completion starts while typing; otherwise it starts only with Ctrl+Space.</summary>
	[Category("Behavior"), DefaultValue(true)]
	public bool AutoCompletionOnTyping
	{
		get { return _AutoCompletionOnTyping; }
		set
		{
			_AutoCompletionOnTyping = value;
			_Completion.SetAutoStart(this, value);
		}
	}


	/// <summary>Gets or sets if the parameter help is enabled.</summary>
	/// <remarks>Within a function call, a <c>CAST</c> or a row of <c>INSERT … VALUES</c>, the parameter help shows the signature
	///          with the current parameter highlighted. It opens after <c>(</c> and <c>,</c> and with Ctrl+Shift+Space; Up and Down
	///          switch between overloads, Esc closes it.</remarks>
	[Category("Behavior"), DefaultValue(true)]
	public bool ParameterHelp
	{
		get { return _ParameterHelp; }
		set
		{
			if(_ParameterHelp == value) return;

			_ParameterHelp = value;
			_SignatureHelp.SetSignatureHelpEnabled(this, value);
			if(!value) { _SignatureHelp.CloseSignatureHelp(); }
		}
	}


	/// <summary>Gets or sets if Space accepts the selected auto completion item.</summary>
	/// <remarks>Like <c>.</c>, <c>,</c>, <c>(</c> and <c>)</c>, Space accepts the selected item if it starts with the typed text.
	///          After a table in a FROM clause, a word that looks like an alias of the table does not accept a keyword
	///          (<c>FROM customers c</c> keeps <c>c</c> instead of <c>CROSS JOIN</c>, <c>FROM customers w</c> becomes
	///          <c>WHERE</c>).</remarks>
	[Category("Behavior"), DefaultValue(true)]
	public bool CompletionAcceptOnSpace
	{
		get { return _Completion.AcceptOnSpace; }
		set { _Completion.AcceptOnSpace = value; }
	}


	/// <summary>Gets or sets how keywords, built-in functions and data types are written when auto completion inserts them.</summary>
	[Category("Behavior"), DefaultValue(SqlKeywordCase.UPPER)]
	public SqlKeywordCase KeywordCase
	{
		get; set;
	} = SqlKeywordCase.UPPER;


	/// <summary>Gets or sets the catalog cache that auto completion takes tables, views and columns from, NULL if none.</summary>
	/// <remarks>Several editors with the same connection can share a cache.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public SqlCatalogCache? CatalogCache
	{
		get; set;
	}


	/// <summary>Gets or sets the database that the connection of the editor currently uses, NULL if it is unknown.</summary>
	/// <remarks><para>The host sets it after each run, for example from <see cref="System.Data.Common.DbConnection.Database"/>,
	///          so that auto completion follows a <c>USE</c> that has been executed: unqualified names of tables, views and
	///          routines are then taken from this database instead of the default database of the connection.</para>
	///          <para>It only takes effect if the <see cref="CatalogCache"/> has a database of this name (ignoring the case) that is
	///          not the default database of the connection (<see cref="CatalogItemFlag.ON_DEMAND"/>); otherwise auto completion
	///          works as without it. A <c>USE</c> statement in the script before the cursor takes precedence
	///          (<see cref="SqlCompletionContext.Database"/>). Languages with their own auto completion
	///          (<see cref="ISqlCompletionSource"/>) receive it as it is.</para></remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string? CurrentDatabase
	{
		get; set;
	}


	/// <summary>Gets or sets a text that auto completion analyzes as if it preceded the text of the editor, NULL for none.</summary>
	/// <remarks>An editor for a part of a statement sets the statement before it, for example <c>SELECT * FROM t WHERE </c> for a
	///          condition on the table <c>t</c>, so its columns and functions are suggested. If it is NULL,
	///          <see cref="CompletionPrefixProvider"/> gives the text.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string? CompletionPrefix
	{
		get { return (_CompletionPrefix ?? CompletionPrefixProvider?.Invoke()); }
		set { _CompletionPrefix = value; }
	}


	/// <summary>Gets or sets the function that gives <see cref="CompletionPrefix"/> when auto completion starts, NULL for none.</summary>
	/// <remarks>It is used for prefixes that depend on other input, for example the columns of a table that is being edited; a
	///          <see cref="CompletionPrefix"/> that has been set takes precedence.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Func<string?>? CompletionPrefixProvider
	{
		get; set;
	}


	/// <summary>Gets or sets the client commands that auto completion suggests after the client command prefix.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IReadOnlyList<ISqlClientCommand> ClientCommands
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the usage history that ranks frequently accepted items higher.</summary>
	/// <remarks>Editors can share a history; it can be stored with <see cref="AutoCompletionUsageHistory.Export"/>.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the value is NULL.</exception>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public AutoCompletionUsageHistory CompletionUsage
	{
		get { return _Completion.UsageHistory; }
		set { _Completion.UsageHistory = value; }
	}


	/// <summary>Gets or sets if the current statement is highlighted when the text contains more than one statement.</summary>
	[Category("Appearance"), DefaultValue(true)]
	public bool HighlightCurrentStatement
	{
		get { return _HighlightCurrentStatement; }
		set
		{
			if(_HighlightCurrentStatement == value) return;

			_HighlightCurrentStatement = value;
			_ScheduleHighlight();
		}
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
	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);


	/// <summary>Sends a window message with a string.</summary>
	/// <param name="hWnd">Window handle.</param>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">String.</param>
	/// <returns>Returns the result of the message.</returns>
	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);


	/// <summary>Gets the index of a parenthesis token.</summary>
	/// <param name="doc">Document.</param>
	/// <param name="position">Position of the character.</param>
	/// <param name="brace">Parenthesis, <c>(</c> or <c>)</c>.</param>
	/// <returns>Returns the token index, -1 if the character at the position is not the parenthesis or is part of another token.</returns>
	private static int _GetBraceToken(SqlDocument doc, int position, char brace)
	{
		if((position < 0) || (position >= doc.Text.Length) || (doc.Text[position] != brace)) { return -1; }

		int rval = doc.GetTokenIndexAt(position);
		SqlToken t = doc.Tokens[rval];

		return (((t.Kind == SqlTokenKind.OPERATOR) && (t.Length == 1)) ? rval : -1);
	}


	/// <summary>Finds the partner of a parenthesis.</summary>
	/// <remarks>The search stops at statement delimiters.</remarks>
	/// <param name="doc">Document.</param>
	/// <param name="index">Token index of the parenthesis.</param>
	/// <returns>Returns the token index of the partner, -1 if there is none.</returns>
	private static int _FindPartner(SqlDocument doc, int index)
	{
		IReadOnlyList<SqlToken> tokens = doc.Tokens;
		bool forward = (doc.Text[tokens[index].Start] == '(');
		int step = (forward ? 1 : -1), depth = 0;

		for(int i = index; (i >= 0) && (i < tokens.Count); i += step)
		{
			SqlToken t = tokens[i];

			if(t.Kind == SqlTokenKind.DELIMITER) { return -1; }
			if((t.Kind != SqlTokenKind.OPERATOR) || (t.Length != 1)) { continue; }

			char c = doc.Text[t.Start];
			if(c == '(') { depth += step; }
			else if(c == ')') { depth -= step; }

			if(depth == 0) { return i; }
		}
		return -1;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the typed text of an auto completion item.</summary>
	/// <param name="start">Position where the item replaces text.</param>
	/// <returns>Returns the text from the position up to the cursor, NULL if the cursor is not behind the position or text is
	///          selected.</returns>
	private string? _GetCompletionPattern(int start)
	{
		int caret = SelectionStart;
		if((start < 0) || (start > caret) || (SelectionLength > 0)) { return null; }

		string text = Text;
		return ((caret > text.Length) ? null : text[start..caret]);
	}


	/// <summary>Accepts the selected auto completion item for a character that the provider does not accept it for, because
	///          other items start with the typed text as well.</summary>
	/// <param name="c">Typed character.</param>
	/// <remarks>The item must start with the typed text; the character is typed after the item as usual. Without typed text only
	///          a space accepts the item, and only if the list has been opened with the shortcut keys
	///          (<see cref="_CanAcceptUntyped"/>).</remarks>
	private void _AcceptEagerly(char c)
	{
		IAutoCompletionItem? item = _CompletionItem;
		if(item is null) { return; }

		string? pattern = _GetCompletionPattern(_CompletionStart);
		if(pattern is null) { return; }
		if((pattern.Length == 0) && (!_CanAcceptUntyped(c, _CompletionInvoked))) { return; }
		if(!(item.FilterText ?? item.Text).StartsWith(pattern, StringComparison.OrdinalIgnoreCase)) { return; }

		_SqlCompletionItemKind kind = ((item.Tag is _SqlCompletionItemKind k) ? k : _SqlCompletionItemKind.OTHER);
		if(!_CanCommit(kind, item.Text, pattern, c, _GetCompletionAliasTable(SelectionStart))) { return; }

		string key = (item.InsertText ?? item.Text);
		(string insert, int? _) = _GetCommitInsert(key, item.CaretPosition, kind, c);
		int start = _CompletionStart;

		_Completion.CloseCompletion();
		using(_Completion.SuspendTracking(this))
		{
			Select(start, pattern.Length);
			SelectedText = insert;
		}
		if(_Completion.UsageRanking) { _Completion.UsageHistory.Increment(Name ?? string.Empty, key); }
	}


	/// <summary>Gets the text object model.</summary>
	/// <returns>Returns the text object model, NULL if it is not available.</returns>
	private _TextDocument? _GetDocument()
	{
		if((_Document is null) && (!_NoDocument) && IsHandleCreated)
		{
			_Document = _TextDocument._Create(this);
			_NoDocument = (_Document is null);
			_SetTabWidth();
		}
		return _Document;
	}


	/// <summary>Sets the tab width to <see cref="_TAB_WIDTH"/> characters.</summary>
	private void _SetTabWidth()
	{
		if(_Document is null) return;

		try
		{
			float width = TextRenderer.MeasureText(new string('M', _TAB_WIDTH * 4), Font, Size.Empty, TextFormatFlags.NoPadding).Width / 4f;
			_Document._SetTabWidth(width * 72f / DeviceDpi);
		}
		catch(Exception) {}
	}


	/// <summary>Updates the highlight after a short delay.</summary>
	/// <param name="clearAll">Determines if the whole text is cleared before the next highlight.</param>
	private void _ScheduleHighlight(bool clearAll = false)
	{
		_ClearAll |= clearAll;
		if(!IsHandleCreated) return;

		_Timer.Stop();
		_Timer.Start();
	}


	/// <summary>Gets the range of the statement that is highlighted.</summary>
	/// <returns>Returns the range, NULL if no statement is highlighted.</returns>
	private (int Start, int End)? _GetHighlightRange()
	{
		SqlDocument? doc = Document;
		if((!_HighlightCurrentStatement) || (doc is null) || (doc.Text.Length == 0)) { return null; }
		if(doc.Statements.Count < 2) { return null; }

		SqlStatement? s = doc.GetStatementAt(SelectionStart);
		if(s is null) { return null; }

		return (s.Start, Math.Min(s.Start + s.Length, doc.Text.Length));
	}


	/// <summary>Gets the files that are dragged over the editor.</summary>
	/// <param name="e">Event arguments.</param>
	/// <returns>Returns the paths of the files, NULL if no files are dragged or nobody handles <see cref="FilesDropped"/>.
	///          Folders are left out.</returns>
	private string[]? _GetDroppedFiles(DragEventArgs e)
	{
		if((FilesDropped is null) || (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths)) { return null; }

		string[] rval = paths.Where(File.Exists).ToArray();
		return ((rval.Length == 0) ? null : rval);
	}


	/// <summary>Gets the ranges of the parenthesis at the cursor and its partner.</summary>
	/// <param name="ranges">List that receives the ranges with their background colors.</param>
	private void _GetBraceRanges(List<(int Start, int End, Color Color)> ranges)
	{
		SqlDocument? doc = Document;
		if((!_HighlightMatchingBraces) || (doc is null) || (SelectionLength > 0)) return;

		int caret = SelectionStart;
		int index = _GetBraceToken(doc, caret - 1, ')');
		if(index < 0) { index = _GetBraceToken(doc, caret, '('); }
		if(index < 0) { index = _GetBraceToken(doc, caret - 1, '('); }
		if(index < 0) { index = _GetBraceToken(doc, caret, ')'); }
		if(index < 0) return;

		int partner = _FindPartner(doc, index);
		if(partner < 0)
		{
			ranges.Add((doc.Tokens[index].Start, doc.Tokens[index].End, _Colors._Get(SqlEditorColorSlot.UNMATCHED_BRACE)));
			return;
		}

		Color color = _Colors._Get(SqlEditorColorSlot.MATCHING_BRACE);
		ranges.Add((doc.Tokens[index].Start, doc.Tokens[index].End, color));
		ranges.Add((doc.Tokens[partner].Start, doc.Tokens[partner].End, color));
	}


	/// <summary>Releases the text object model.</summary>
	private void _ReleaseDocument()
	{
		_Timer.Stop();
		_Document?.Dispose();
		_Document = null;
		_Highlighted = [];
		_Clear.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="FilesDropped"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnFilesDropped(SqlEditorFilesEventArgs e)
	{
		FilesDropped?.Invoke(this, e);
	}


	/// <summary>Raises the <see cref="ZoomChanged"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	protected virtual void OnZoomChanged(EventArgs e)
	{
		ZoomChanged?.Invoke(this, e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a typed character is a space that is not a plain space, for example the no-break space that some
	///          keyboard layouts type with Shift+Space.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character is typed as a plain space, otherwise returns FALSE.</returns>
	internal static bool _IsSpace(char c)
	{
		return ((c != ' ') && (c != '\t') && (char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.SpaceSeparator));
	}


	/// <summary>Gets the table whose alias the word at a position may be.</summary>
	/// <param name="position">Position, usually the cursor position.</param>
	/// <returns>Returns the name of the table, NULL if the word cannot be an alias or the language provides its own auto
	///          completion (<see cref="ISqlCompletionSource"/>).</returns>
	/// <remarks>The text is analyzed when a character is typed, not taken from the request of the list: the list may stem from
	///          an earlier request, and requests may finish in a different order.</remarks>
	internal string? _GetCompletionAliasTable(int position)
	{
		ISqlLanguage? language = Language;
		if((language is null) || (language is ISqlCompletionSource)) { return null; }

		string text = Text;
		if((position < 0) || (position > text.Length)) { return null; }

		string prefix = (CompletionPrefix ?? string.Empty);
		text = (prefix + text);
		position += prefix.Length;

		SqlDocument doc = ((Document is SqlDocument d) && string.Equals(d.Text, text, StringComparison.Ordinal)) ? d : new(language, text);
		return _SqlCompletionSource._GetAliasTable(SqlCompletionAnalyzer.Analyze(doc, position));
	}


	/// <summary>Returns if a typed character may accept an auto completion item.</summary>
	/// <param name="kind">Kind of the item.</param>
	/// <param name="text">Text of the item.</param>
	/// <param name="pattern">Typed text.</param>
	/// <param name="c">Typed character.</param>
	/// <param name="aliasTable">Name of the table whose alias the typed word may be, NULL if it cannot be an alias.</param>
	/// <returns>Returns TRUE if the item may be accepted, otherwise returns FALSE. A dot only accepts names that can be qualified.
	///          A keyword is not accepted if the typed word looks like an alias of the table: the start of its name or of its
	///          initials, for example <c>c</c> or <c>cu</c> for <c>customers</c> and <c>oi</c> for <c>order_items</c>, unless the
	///          typed word is the whole first word of the keyword.</returns>
	internal static bool _CanCommit(_SqlCompletionItemKind kind, string text, string pattern, char c, string? aliasTable)
	{
		if((c == '.') && (kind != _SqlCompletionItemKind.NAME)) { return false; }

		if((aliasTable is not null) && (kind == _SqlCompletionItemKind.KEYWORD) && (pattern.Length > 0))
		{
			int n = text.IndexOf(' ');
			if(string.Equals(pattern, ((n < 0) ? text : text[..n]), StringComparison.OrdinalIgnoreCase)) { return true; }

			string initials = string.Concat(aliasTable.Split(['_', ' ', '-', '$'], StringSplitOptions.RemoveEmptyEntries).Select(m => m[0]));
			return !(aliasTable.StartsWith(pattern, StringComparison.OrdinalIgnoreCase) || initials.StartsWith(pattern, StringComparison.OrdinalIgnoreCase));
		}
		return true;
	}


	/// <summary>Returns if a typed character accepts the selected auto completion item although no text has been typed.</summary>
	/// <param name="c">Typed character.</param>
	/// <param name="invoked">Determines if the list has been opened with the shortcut keys (<see cref="_CompletionInvoked"/>).</param>
	/// <returns>Returns TRUE for a space in a list opened with the shortcut keys, otherwise FALSE: a list that has opened by itself,
	///          for example after <c>FROM</c> and a space, does not take a second space as a choice, and punctuation never
	///          accepts an item that nothing has been typed for.</returns>
	internal static bool _CanAcceptUntyped(char c, bool invoked)
	{
		return ((c == ' ') && invoked);
	}


	/// <summary>Gets the text that is inserted when a typed character accepts an auto completion item.</summary>
	/// <param name="insert">Text of the item.</param>
	/// <param name="caret">Position of the cursor in the text, NULL for its end.</param>
	/// <param name="kind">Kind of the item.</param>
	/// <param name="c">Typed character.</param>
	/// <returns>Returns the text and the cursor position. A function is inserted without parentheses before a typed
	///          parenthesis or space; after the other characters, the cursor is placed at the end.</returns>
	internal static (string Insert, int? Caret) _GetCommitInsert(string insert, int? caret, _SqlCompletionItemKind kind, char c)
	{
		if((kind == _SqlCompletionItemKind.FUNCTION) && ((c == '(') || (c == ' ')) && insert.EndsWith("()", StringComparison.Ordinal))
		{
			return (insert[..^2], null);
		}
		return (insert, null);
	}


	/// <summary>Updates the highlight of the current statement and of the parentheses at the cursor now.</summary>
	/// <remarks>The highlight is usually updated shortly after a change; tests call this method directly.</remarks>
	internal void _UpdateHighlight()
	{
		List<(int Start, int End, Color Color)> ranges = [];
		if(_GetHighlightRange() is (int Start, int End) statement) { ranges.Add((statement.Start, statement.End, _Colors._Get(SqlEditorColorSlot.CURRENT_STATEMENT))); }
		_GetBraceRanges(ranges);

		if(ranges.SequenceEqual(_Highlighted) && (_Clear.Count == 0) && (!_ClearAll)) return;

		_TextDocument? doc = _GetDocument();
		if(doc is null) return;

		bool clearAll = _ClearAll;
		List<(int Start, int End)> clear = [.. _Clear, .. _Highlighted.Select(m => (m.Start, m.End))];
		int length = TextLength;

		_Formatting = true;
		try
		{
			bool done = doc._Format(() =>
			{
				if(clearAll)
				{
					doc._SetBackColor(0, length, Color.Empty);
				}
				else
				{
					foreach((int s, int e) in clear) { doc._SetBackColor(Math.Min(s, length), Math.Min(e, length), Color.Empty); }
				}

				foreach((int s, int e, Color c) in ranges) { doc._SetBackColor(Math.Min(s, length), Math.Min(e, length), c); }
			});

			if(done)
			{
				_Highlighted = ranges;
				_Clear.Clear();
				_ClearAll = false;
			}
			else { _NoDocument = true; }
		}
		catch(Exception)
		{
			_Highlighted = [];
			_ClearAll = true;
		}
		finally { _Formatting = false; }
	}


	/// <summary>Gets the images of the auto completion list.</summary>
	internal CatalogImageList _Images
	{
		get
		{
			if(_ImageList is null)
			{
				_ImageList = new(this);
				_Completion.ImageList = _ImageList.ImageList;
			}
			return _ImageList;
		}
	}


	/// <summary>Gets the parameter help provider; for tests.</summary>
	internal SignatureHelpProvider _SignatureHelpProvider
	{
		get { return _SignatureHelp; }
	}


	/// <summary>Gets the calls and signatures of the parameter help; for tests.</summary>
	internal _SqlSignatureSource _SignatureSource
	{
		get { return _Signatures; }
	}


	/// <summary>Gets the auto completion provider; for tests.</summary>
	internal AutoCompletionProvider _CompletionProvider
	{
		get { return _Completion; }
	}


	/// <summary>Gets or sets the position where the items of the current auto completion list replace text, -1 if items cannot
	///          be accepted by typed characters beyond the rules of the provider (in quoted names).</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _CompletionStart
	{
		get; set;
	} = -1;


	/// <summary>Gets or sets if the current auto completion list has been opened with the shortcut keys before a word has been
	///          typed; then a space accepts the selected item even though nothing has been typed.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _CompletionInvoked
	{
		get; set;
	}


	/// <summary>Gets or sets the error of the last auto completion request that has failed, NULL if none has failed.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string? _CompletionError
	{
		get; set;
	}


	/// <summary>Gets the auto completion items for a position; for tests.</summary>
	/// <param name="position">Position.</param>
	/// <param name="space">Determines if the request is started by typing a space.</param>
	/// <param name="trigger">Typed trigger character other than a space, NULL if none.</param>
	/// <returns>Returns the result, NULL if nothing fits.</returns>
	internal Task<AutoCompletionResult?> _GetCompletionAsync(int position, bool space = false, char? trigger = null)
	{
		return new _SqlCompletionSource(this)._GetItemsAsync(Text, position, CancellationToken.None, space, trigger);
	}


	/// <summary>Gets the error of the last syntax coloring that has failed, NULL if none has failed; for tests.</summary>
	internal string? _SyntaxError
	{
		get { return _Highlighter._LastError; }
	}


	/// <summary>Gets a description of the state of the syntax coloring; for tests.</summary>
	internal string _SyntaxState
	{
		get { return _Highlighter._State; }
	}


	/// <summary>Colors the syntax of the whole text now.</summary>
	/// <remarks>The text is usually colored step by step; tests call this method directly.</remarks>
	internal void _ColorSyntax()
	{
		_Highlighter._ColorAll();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement at the cursor.</summary>
	/// <returns>Returns the statement, NULL if there is no language or no statement at the cursor.</returns>
	public SqlStatement? GetCurrentStatement()
	{
		return Document?.GetStatementAt(SelectionStart);
	}


	/// <summary>Gets the text that is executed: the selection, or the whole text if nothing is selected.</summary>
	/// <param name="offset">Receives the position of the text in the editor.</param>
	/// <returns>Returns the text.</returns>
	public string GetExecutionText(out int offset)
	{
		if(SelectionLength > 0)
		{
			offset = SelectionStart;
			return SelectedText.Replace('\v', '\n');
		}

		offset = 0;
		return Text;
	}


	/// <summary>Replaces the selection with a text; the change can be undone.</summary>
	/// <param name="text">Text.</param>
	/// <exception cref="ArgumentNullException">Thrown when the text is NULL.</exception>
	/// <remarks><see cref="Control.TextChanged"/> is raised in any case; the control does not always report a replacement that was
	///          not typed.</remarks>
	public void InsertText(string text)
	{
		ArgumentNullException.ThrowIfNull(text);
		if(ReadOnly) return;

		int changes = _TextChanges;
		bool change = ((text.Length > 0) || (SelectionLength > 0));

		if(IsHandleCreated)
		{
			SendMessage(Handle, _EM_REPLACESEL, 1, text);
		}
		else { SelectedText = text; }

		if(change && (_TextChanges == changes)) { OnTextChanged(EventArgs.Empty); }
	}


	/// <summary>Shows the auto completion list for the cursor position.</summary>
	/// <remarks>If only one item fits, it is inserted at once.</remarks>
	public void ShowCompletion()
	{
		if(_AutoCompletion && (!ReadOnly)) { _Completion.ShowCompletion(this); }
	}


	/// <summary>Resets the color table.</summary>
	public void ResetColors()
	{
		_Colors.Reset();
	}


	/// <summary>Determines if the color table has to be serialized by the designer.</summary>
	/// <returns>Returns TRUE if a theme or a color is set, otherwise returns FALSE.</returns>
	public bool ShouldSerializeColors()
	{
		return (!_Colors.IsDefault);
	}


	/// <summary>Pastes the text of the clipboard as plain text.</summary>
	public void PastePlainText()
	{
		if(ReadOnly || (!IsHandleCreated)) return;

		SendMessage(Handle, _EM_PASTESPECIAL, _CF_UNICODETEXT, IntPtr.Zero);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RichTextBox                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks><para>Setting the text replaces the whole text and its formats, so the syntax is colored again.</para>
	///          <para>Soft line breaks of the rich edit control (vertical tab, inserted by Shift+Enter or pasted, for example from
	///          Word) are returned as <c>\n</c>: they look like line breaks, and DBMS such as Oracle reject them in statements.</para></remarks>
	[AllowNull]
	public override string Text
	{
		get { return base.Text.Replace('\v', '\n'); }
		set
		{
			base.Text = value;
			_Highlighter._InvalidateAll();
		}
	}


	/// <inheritdoc/>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if(base.ProcessCmdKey(ref msg, keyData)) { return true; }

		if(_Zoom._IsReset(keyData))
		{
			Zoom = 1f;
			return true;
		}

		if((keyData == (Keys.Control | Keys.V)) || (keyData == (Keys.Shift | Keys.Insert)))
		{
			PastePlainText();
			return true;
		}
		if(keyData == (Keys.Shift | Keys.Enter))
		{
			InsertText("\r");
			return true;
		}
		return _FormattingKeys.Contains(keyData);
	}


	/// <inheritdoc/>
	/// <remarks>Typed characters and the Enter, Delete and Backspace keys start new undo steps as described for the class. The
	///          control may insert the line break or delete with the character that follows the key, so the cursor position is
	///          taken after that character as well.</remarks>
	protected override void WndProc(ref Message m)
	{
		int edit = _EDIT_NONE;

		switch(m.Msg)
		{
			case _WM_PASTE:
				PastePlainText();
				return;
			case _WM_CHAR:
				char c = (char) m.WParam;
				if(((c == '\b') && (_LastEdit == _EDIT_DELETE)) || (((c == '\r') || (c == '\n')) && (_LastEdit == _EDIT_NEWLINE)))
				{
					base.WndProc(ref m);
					if(IsHandleCreated) { _LastEditEnd = SelectionStart; }
					return;
				}
				if((c == '\r') || (c == '\n')) { edit = _EDIT_NEWLINE; }
				else if((c == ' ') || (c == '\t')) { edit = _EDIT_SPACE; }
				else if(!char.IsControl(c)) { edit = _EDIT_WORD; }
				break;
			case _WM_KEYDOWN:
				switch((Keys) (int) m.WParam)
				{
					case Keys.Delete:
					case Keys.Back:
						edit = _EDIT_DELETE;
						break;
					case Keys.Return:
						edit = _EDIT_NEWLINE;
						break;
				}
				break;
		}
		if((edit == _EDIT_NONE) || (!IsHandleCreated) || ReadOnly)
		{
			base.WndProc(ref m);
			return;
		}

		bool selection = (SelectionLength > 0);
		if(selection || (SelectionStart != _LastEditEnd) || ((edit != _LastEdit) && (!((edit == _EDIT_SPACE) && (_LastEdit == _EDIT_WORD)))))
		{
			SendMessage(Handle, _EM_STOPGROUPTYPING, IntPtr.Zero, IntPtr.Zero);
		}

		base.WndProc(ref m);

		_LastEdit = ((selection && (edit == _EDIT_DELETE)) ? _EDIT_NONE : edit);
		_LastEditEnd = SelectionStart;
	}


	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		if(_ZoomValue != 1f) { _Zoom._Apply(this, _ZoomValue); }
		_ScheduleHighlight(true);
	}


	/// <inheritdoc/>
	/// <remarks>With Ctrl, the mouse wheel changes <see cref="Zoom"/>.</remarks>
	protected override void OnMouseWheel(MouseEventArgs e)
	{
		if(_Zoom._HandleWheel(e, _ZoomValue) is float zoom)
		{
			Zoom = zoom;
			return;
		}
		base.OnMouseWheel(e);
	}


	/// <inheritdoc/>
	protected override void OnHandleDestroyed(EventArgs e)
	{
		_ReleaseDocument();
		base.OnHandleDestroyed(e);
	}


	/// <inheritdoc/>
	protected override void OnTextChanged(EventArgs e)
	{
		_TextChanges++;
		if(_Formatting || _Highlighter._IsFormatting) return;

		if(_Highlighter._Update() is SqlDocumentChange change)
		{
			foreach((int s, int end, Color _) in _Highlighted) { _Clear.Add((change.Map(s), change.Map(end))); }
			_Clear.Add((change.Position, change.Position + change.InsertedLength));
			_Highlighted = [];
			_ScheduleHighlight();
		}
		else { _ScheduleHighlight(true); }

		base.OnTextChanged(e);
	}


	/// <inheritdoc/>
	/// <remarks>The auto completion provider accepts the selected item for <c>.</c>, <c>,</c>, <c>(</c>, <c>)</c> and Space if the
	///          selection is unambiguous; otherwise the editor accepts it if it starts with the typed text.</remarks>
	protected override void OnKeyPress(KeyPressEventArgs e)
	{
		if(_IsSpace(e.KeyChar)) { e.KeyChar = ' '; }

		_CommitChar = e.KeyChar;
		try
		{
			base.OnKeyPress(e);
			if((!e.Handled) && (_CompletionItem is not null) && (_COMMIT_CHARACTERS.Contains(e.KeyChar) || ((e.KeyChar == ' ') && CompletionAcceptOnSpace)))
			{
				_AcceptEagerly(e.KeyChar);
			}
		}
		finally { _CommitChar = '\0'; }
	}


	/// <inheritdoc/>
	protected override void OnSelectionChanged(EventArgs e)
	{
		if(_Formatting || _Highlighter._IsFormatting) return;

		_ScheduleHighlight();
		base.OnSelectionChanged(e);
	}


	/// <inheritdoc/>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		if(_ZoomValue != 1f) { _Zoom._Apply(this, _ZoomValue); }
		_SetTabWidth();
	}


	/// <inheritdoc/>
	protected override void OnBackColorChanged(EventArgs e)
	{
		base.OnBackColorChanged(e);
		_ScheduleHighlight(true);
	}


	/// <inheritdoc/>
	protected override void OnDragEnter(DragEventArgs e)
	{
		base.OnDragEnter(e);
		OnDragOver(e);
	}


	/// <inheritdoc/>
	protected override void OnDragOver(DragEventArgs e)
	{
		base.OnDragOver(e);
		if(_GetDroppedFiles(e) is not null)
		{
			e.Effect = DragDropEffects.Copy;
			return;
		}

		if(ReadOnly || (e.Data?.GetDataPresent(DataFormats.UnicodeText) != true))
		{
			e.Effect = DragDropEffects.None;
			return;
		}

		e.Effect = DragDropEffects.Copy;
		Select(GetCharIndexFromPosition(PointToClient(new Point(e.X, e.Y))), 0);
	}


	/// <inheritdoc/>
	protected override void OnDragDrop(DragEventArgs e)
	{
		base.OnDragDrop(e);
		if(_GetDroppedFiles(e) is string[] files)
		{
			OnFilesDropped(new SqlEditorFilesEventArgs(files));
			return;
		}

		if(ReadOnly || (e.Data?.GetData(DataFormats.UnicodeText) is not string text)) return;

		Select(GetCharIndexFromPosition(PointToClient(new Point(e.X, e.Y))), 0);
		InsertText(text);
		Focus();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_ReleaseDocument();
			_Timer.Dispose();
			_Highlighter.Dispose();
			_Completion.SelectionChanged -= _Completion_SelectionChanged;
			_Completion.Accepting -= _Completion_Accepting;
			_SignatureHelp.Dispose();
			_Completion.Dispose();
			_ImageList?.Dispose();
			_Colors.Changed -= _Colors_Changed;
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IThemedControl                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the color table for the theme manager.</summary>
	ControlColorTable IThemedControl.ThemeColors
	{
		get { return _Colors; }
	}


	/// <summary>Gets if the theme manager applies the theme to the child controls.</summary>
	bool IThemedControl.ThemesChildren
	{
		get { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Tick event of the timer.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Timer_Tick(object? sender, EventArgs e)
	{
		_Timer.Stop();
		if(IsDisposed || (!IsHandleCreated)) return;

		_UpdateHighlight();
	}


	/// <summary>Handles the SelectionChanged event of the auto completion provider.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Completion_SelectionChanged(object? sender, AutoCompletionSelectionChangedEventArgs e)
	{
		if(e.Control == this) { _CompletionItem = e.Item; }
	}


	/// <summary>Handles the Accepting event of the auto completion provider.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Items accepted with Enter, Tab or the mouse are inserted unchanged; a typed character may refuse the item or
	///          change the inserted text.</remarks>
	private void _Completion_Accepting(object? sender, AutoCompletionAcceptingEventArgs e)
	{
		char c = _CommitChar;
		if((e.Control != this) || (c == '\0')) { return; }

		_SqlCompletionItemKind kind = ((e.Item.Tag is _SqlCompletionItemKind k) ? k : _SqlCompletionItemKind.OTHER);
		string pattern = (_GetCompletionPattern(e.ReplaceStart) ?? string.Empty);

		if(!_CanCommit(kind, e.Item.Text, pattern, c, _GetCompletionAliasTable(SelectionStart)))
		{
			e.Cancel = true;
			return;
		}
		(e.InsertText, e.CaretPosition) = _GetCommitInsert(e.InsertText, e.CaretPosition, kind, c);
	}


	/// <summary>Handles the Changed event of the color table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Colors_Changed(object? sender, EventArgs e)
	{
		_ScheduleHighlight(true);
	}
}
