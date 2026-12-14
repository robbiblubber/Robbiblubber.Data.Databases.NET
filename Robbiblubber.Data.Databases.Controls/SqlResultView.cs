namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows the results of a script execution (<see cref="SqlRun"/>).</summary>
/// <remarks><para>The control has an output tab with the results as text (as in the shell, see <see cref="TextResultWriter"/>):
///          every statement followed by its results, tables with all rows and full values. It has a tab for every table, and a run
///          log tab with a line for every statement: its result, messages, errors and the time it took. Double-click or Enter on a
///          statement in the run log raises <see cref="StatementActivated"/>.</para>
///          <para>Results are shown while the script is running. When it has finished, <see cref="Activation"/> determines which tab
///          is shown.</para>
///          <para>The definition tab after the run log shows the definition (DDL) of a catalog item (<see cref="ShowDefinitionAsync"/>);
///          it is hidden while there is no item with a definition and comes to the front when it appears. The details tab after
///          it lists the properties of a catalog item as names and values (<see cref="ShowDetailsAsync"/>); it is shown on request
///          and stays until it is closed.</para>
///          <para>Every tab can be closed with the cross in its header, the middle mouse button or "Close" in its context menu. The
///          table tabs and the definition tab are replaced by the next execution or definition; the pin in their header (or "Pin" in
///          the context menu) pins them: they stay until they are closed. Tabs that stay, the output and the run log as well, show
///          a filled pin. Closing the output or the run log hides it until it is shown again (<see cref="ShowOutput"/>,
///          <see cref="ShowLog"/>) or the tab is needed after an execution.</para>
///          <para>The transaction log tab after the run log shows a <see cref="TransactionLog"/>: the changes of transactions,
///          savepoints and the ends of transactions. It is shown while the log has entries; closing it hides it until it is shown
///          again (<see cref="ShowTransactionLog"/>) or a new transaction is recorded. Its context menu copies the selected or all
///          statements as a script and clears the closed transactions.</para>
///          <para>Tables are shown in virtual mode, so large tables do not slow down the user interface. Changing the tabs does not
///          take the focus from the control that has it, for example the editor.</para></remarks>
/// <example><code>
/// SqlRun run = new(script);
/// results.Show(run);
/// await run.CollectAsync(interpreter.ExecuteAsync(script));
/// </code></example>
[SupportedOSPlatform("windows")]
[ToolboxBitmap(typeof(TabControl))]
public class SqlResultView: ThemedTabControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum width of a table column when it is sized automatically, in pixels at 96 dpi.</summary>
	private const int _MAX_COLUMN_WIDTH = 320;

	/// <summary>Number of rows measured when the columns of a table are sized.</summary>
	private const int _MEASURED_ROWS = 100;

	/// <summary>Maximum number of bytes shown for a binary value.</summary>
	private const int _MAX_BYTES = 64;

	/// <summary>Maximum length of the statement text in the run log.</summary>
	private const int _MAX_STATEMENT_LENGTH = 200;

	/// <summary>Space appended to the text of tabs, to make room for the pin and the cross in their header.</summary>
	private const string _BUTTON_SPACE = "          ";


	/// <summary>Space appended to the text of table tabs, to make room for the pencil, the pin and the cross in their header.</summary>
	private const string _TABLE_BUTTON_SPACE = "               ";

	/// <summary>Space for the pencil of a fixed table tab (see <see cref="FixedTables"/>).</summary>
	private const string _FIXED_BUTTON_SPACE = "     ";

	/// <summary>Size of a header button, in pixels at 96 dpi.</summary>
	private const int _BUTTON_SIZE = 12;

	/// <summary>Space between header buttons and after the last button, in pixels at 96 dpi.</summary>
	private const int _BUTTON_GAP = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Output tab.</summary>
	private readonly TabPage _PageOutput = new();

	/// <summary>Text box of the output tab.</summary>
	private readonly RichTextBox _Output = new();

	/// <summary>Run log tab.</summary>
	private readonly TabPage _PageLog = new();

	/// <summary>List of the run log tab.</summary>
	private readonly ListView _Log = new();

	/// <summary>Transaction log tab.</summary>
	private readonly TabPage _PageTransactions = new();

	/// <summary>List of the transaction log tab; the tags of the items are the entries.</summary>
	private readonly ListView _Transactions = new();

	/// <summary>Transaction log that is shown, NULL if none.</summary>
	private SqlTransactionLog? _TransactionLog = null;

	/// <summary>Determines if the transaction log tab is shown while it has entries.</summary>
	private bool _TransactionLogVisible = true;

	/// <summary>Determines if the transaction log tab is shown even if it has no entries (<see cref="ShowTransactionLog"/>).</summary>
	private bool _TransactionLogRequested = false;

	/// <summary>Determines if the transaction log shown last ends with a closed transaction or is empty.</summary>
	private bool _TransactionEnded = true;

	/// <summary>Determines if an update of the transaction log is pending, 1 if it is.</summary>
	private int _TransactionPending = 0;

	/// <summary>Fonts of the transaction log entries by style, for the font of the list they have been created for.</summary>
	private readonly Dictionary<FontStyle, Font> _TransactionFonts = [];

	/// <summary>Font the fonts of the transaction log entries have been created for, NULL if none.</summary>
	private Font? _TransactionFontBase = null;

	/// <summary>Definition tab.</summary>
	private readonly TabPage _PageDefinition = new();

	/// <summary>Text box of the definition tab.</summary>
	private readonly RichTextBox _Definition = new();

	/// <summary>Syntax highlighter of the definition tab.</summary>
	private readonly _SqlHighlighter _DefinitionHighlighter;

	/// <summary>Properties tab.</summary>
	private readonly TabPage _PageDetails = new();

	/// <summary>List of the details tab.</summary>
	private readonly ListView _Details = new();

	/// <summary>Syntax highlighters of the definition tab and the pinned definitions.</summary>
	private readonly List<_SqlHighlighter> _Highlighters = [];

	/// <summary>Syntax colors of the definitions.</summary>
	private readonly SqlEditorColors _SyntaxColors = new();

	/// <summary>Determines if the syntax of definitions is colored.</summary>
	private bool _SyntaxHighlighting = true;

	/// <summary>Determines if keywords in definitions are bold.</summary>
	private bool _BoldKeywords = false;

	/// <summary>Pinned tabs: definitions (the tag is the catalog item) and tables (the tag is the table).</summary>
	private readonly List<TabPage> _Pinned = new();

	/// <summary>Determines if the output tab is shown.</summary>
	private bool _OutputVisible = true;

	/// <summary>Determines if the run log tab is shown.</summary>
	private bool _LogVisible = true;

	/// <summary>Tabs in the order they have been shown, the last one shown at the end.</summary>
	private readonly List<TabPage> _History = new();

	/// <summary>Determines if the tabs are being arranged; changes of the selection are not recorded meanwhile.</summary>
	private bool _Arranging = false;

	/// <summary>Context menu of the tab headers.</summary>
	private readonly ContextMenuStrip _TabMenu = new();

	/// <summary>Pin item of the tab context menu.</summary>
	private readonly ToolStripMenuItem _MenuPin = new();

	/// <summary>Close item of the tab context menu.</summary>
	private readonly ToolStripMenuItem _MenuClose = new();

	/// <summary>Context menu of the transaction log.</summary>
	private readonly ContextMenuStrip _TransactionMenu = new();

	/// <summary>Context menu of the tables.</summary>
	private ContextMenuStrip? _TableMenu = null;

	/// <summary>Tag of the items of row commands in the context menu of the tables.</summary>
	private static readonly object _RowCommandTag = new();

	/// <summary>Copy item of the transaction log context menu.</summary>
	private readonly ToolStripMenuItem _MenuTransactionCopy = new() { ShortcutKeyDisplayString = "Ctrl+C" };

	/// <summary>Copy All item of the transaction log context menu.</summary>
	private readonly ToolStripMenuItem _MenuTransactionCopyAll = new();

	/// <summary>Clear item of the transaction log context menu.</summary>
	private readonly ToolStripMenuItem _MenuTransactionClear = new();

	/// <summary>Tab the context menu has been opened for, NULL if none.</summary>
	private TabPage? _MenuPage = null;

	/// <summary>Catalog item of the definition tab, NULL if the tab is hidden.</summary>
	private ICatalogItem? _DefinitionItem = null;

	/// <summary>Version of the definition request; a load that has been overtaken by a newer request is discarded.</summary>
	private int _DefinitionVersion = 0;

	/// <summary>Catalog item of the details tab, NULL if the tab is hidden.</summary>
	private ICatalogItem? _DetailsItem = null;

	/// <summary>Version of the properties request; a load that has been overtaken by a newer request is discarded.</summary>
	private int _DetailsVersion = 0;

	/// <summary>Table and plan tabs of the run.</summary>
	private readonly List<TabPage> _Tables = new();

	/// <summary>Text boxes of the output and the definitions, which zoom with <see cref="OutputZoom"/>.</summary>
	private readonly List<RichTextBox> _TextBoxes = [];

	/// <summary>Zoom factor of the text output and the definitions.</summary>
	private float _OutputZoom = 1f;

	/// <summary>Zoom factor of the tables.</summary>
	private float _TableZoom = 1f;

	/// <summary>Number of tables of the run.</summary>
	private int _TableNumber = 0;

	/// <summary>Number of the last plan tab of the run.</summary>
	private int _PlanNumber = 0;

	/// <summary>Time the run has started.</summary>
	private DateTime _RunStarted = DateTime.MinValue;

	/// <summary>Run that is shown, NULL if none.</summary>
	private SqlRun? _Run = null;

	/// <summary>Writer for the output tab.</summary>
	private TextResultWriter? _Writer = null;

	/// <summary>Buffer of the writer for the output tab.</summary>
	private readonly StringWriter _Buffer = new(CultureInfo.CurrentCulture);

	/// <summary>Number of results of the run that have been shown.</summary>
	private int _Shown = 0;

	/// <summary>Determines if an update is pending, 1 if it is.</summary>
	private int _Pending = 0;

	/// <summary>Determines if the run has been completed in the view.</summary>
	private bool _Completed = false;

	/// <summary>Tab that was shown when the run started, NULL if none or if no run was shown before.</summary>
	private TabPage? _StartPage = null;

	/// <summary>Run log item of the running statement, NULL if none.</summary>
	private ListViewItem? _Current = null;

	/// <summary>Number of statements shown.</summary>
	private int _StatementCount = 0;

	/// <summary>Determines if an error has occurred.</summary>
	private bool _HasError = false;

	/// <summary>Text of NULL values.</summary>
	private string _NullText = "NULL";

	/// <summary>Tab shown after an execution.</summary>
	private SqlResultActivation _Activation = SqlResultActivation.DYNAMIC;

	/// <summary>Function that computes the edit target of a table, NULL if tables cannot be edited.</summary>
	private Func<SqlTable, CancellationToken, Task<SqlEditTarget>>? _EditTargetFactory = null;

	/// <summary>Language that converts edited texts to values, NULL if tables cannot be edited.</summary>
	private ISqlLanguage? _Language = null;

	/// <summary>Determines if edited tables cannot be changed, because changes are being applied.</summary>
	private bool _EditingSuspended = false;

	/// <summary>Determines if the run that is shown has been appended to the results (<see cref="Append"/>).</summary>
	private bool _Appending = false;

	/// <summary>Determines if tables are edited as soon as their edit target allows it.</summary>
	private bool _EditImmediately = false;

	/// <summary>Determines if table tabs cannot be closed or pinned.</summary>
	private bool _FixedTables = false;

	/// <summary>Determines if every second row of the tables has a slightly different background.</summary>
	private bool _AlternatingRowColors = false;

	/// <summary>Column whose sort glyph is shown, NULL for none.</summary>
	private string? _SortColumn = null;

	/// <summary>Determines if the sort glyph shows a descending order.</summary>
	private bool _SortDescending = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqlResultView(): base()
	{
		_SetUpTextBox(_Output);
		_TrackTextBox(_Output);
		_PageOutput.Controls.Add(_Output);
		_PageOutput.Padding = new Padding(3);

		_SetUpTextBox(_Definition);
		_TrackTextBox(_Definition);
		_DefinitionHighlighter = _AddHighlighter(_Definition);
		_PageDefinition.Controls.Add(_Definition);
		_PageDefinition.Padding = new Padding(3);

		_Details.Dock = DockStyle.Fill;
		_Details.View = View.Details;
		_Details.FullRowSelect = true;
		_Details.HideSelection = false;
		_Details.HeaderStyle = ColumnHeaderStyle.Nonclickable;
		_Details.BorderStyle = BorderStyle.None;
		_Details.ShowItemToolTips = true;
		_Details.Columns.Add(string.Empty, 200);
		_Details.Columns.Add(string.Empty, 480);
		_Details.KeyDown += _Details_KeyDown;
		_PageDetails.Controls.Add(_Details);

		_MenuPin.Click += _MenuPin_Click;
		_MenuClose.Click += _MenuClose_Click;
		_TabMenu.Items.AddRange([_MenuPin, _MenuClose]);

		_Log.Dock = DockStyle.Fill;
		_Log.View = View.Details;
		_Log.FullRowSelect = true;
		_Log.HideSelection = false;
		_Log.MultiSelect = false;
		_Log.HeaderStyle = ColumnHeaderStyle.Nonclickable;
		_Log.BorderStyle = BorderStyle.None;
		_Log.ShowItemToolTips = true;
		_Log.Columns.Add(string.Empty, 36, HorizontalAlignment.Right);
		_Log.Columns.Add(string.Empty, 320);
		_Log.Columns.Add(string.Empty, 320);
		_Log.Columns.Add(string.Empty, 72, HorizontalAlignment.Right);
		_Log.Columns.Add(string.Empty, 240);
		_Log.ItemActivate += _Log_ItemActivate;
		_PageLog.Controls.Add(_Log);

		_Transactions.Dock = DockStyle.Fill;
		_Transactions.View = View.Details;
		_Transactions.FullRowSelect = true;
		_Transactions.HideSelection = false;
		_Transactions.HeaderStyle = ColumnHeaderStyle.Nonclickable;
		_Transactions.BorderStyle = BorderStyle.None;
		_Transactions.ShowItemToolTips = true;
		_Transactions.Columns.Add(string.Empty, 36, HorizontalAlignment.Right);
		_Transactions.Columns.Add(string.Empty, 320);
		_Transactions.Columns.Add(string.Empty, 320);
		_Transactions.Columns.Add(string.Empty, 72, HorizontalAlignment.Right);
		_Transactions.Columns.Add(string.Empty, 240);
		_Transactions.KeyDown += _Transactions_KeyDown;
		_MenuTransactionCopy.Click += _MenuTransactionCopy_Click;
		_MenuTransactionCopyAll.Click += _MenuTransactionCopyAll_Click;
		_MenuTransactionClear.Click += _MenuTransactionClear_Click;
		_TransactionMenu.Items.AddRange([_MenuTransactionCopy, _MenuTransactionCopyAll, new ToolStripSeparator(), _MenuTransactionClear]);
		_TransactionMenu.Opening += _TransactionMenu_Opening;
		_Transactions.ContextMenuStrip = _TransactionMenu;
		_PageTransactions.Controls.Add(_Transactions);

		ShowToolTips = true;
		TabPages.Add(_PageOutput);
		TabPages.Add(_PageLog);

		_UpdateTexts();
		Locale.LocaleChanged += _Locale_LocaleChanged;
		ThemeManager.ThemeChanged += _ThemeManager_ThemeChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a statement is activated in the run log.</summary>
	public event EventHandler<SqlStatementEventArgs>? StatementActivated;


	/// <summary>Occurs when the edit state of the tables has changed: a table has been added, the edit target of a table has
	///          been computed, editing has begun or ended, the changes have changed, or another tab has been selected.</summary>
	public event EventHandler? EditStateChanged;


	/// <summary>Occurs when Ctrl+S is pressed in a table that is edited: its changes are to be applied.</summary>
	/// <remarks><see cref="SelectedChanges"/> gets the changes.</remarks>
	public event EventHandler? ApplyRequested;


	/// <summary>Occurs when the header of a column of a table is clicked with the left mouse button.</summary>
	public event EventHandler<SqlColumnEventArgs>? ColumnHeaderClicked;


	/// <summary>Occurs when <see cref="OutputZoom"/> has changed, also by Ctrl and the mouse wheel or Ctrl+0.</summary>
	public event EventHandler? OutputZoomChanged;


	/// <summary>Occurs when <see cref="TableZoom"/> has changed, also by Ctrl and the mouse wheel or Ctrl+0.</summary>
	public event EventHandler? TableZoomChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the run that is shown, NULL if none.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public SqlRun? Run
	{
		get { return _Run; }
	}


	/// <summary>Gets the syntax colors of definitions.</summary>
	[Category("Appearance")][Description("The syntax colors of definitions: a theme and optional overrides of single colors.")]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
	public SqlEditorColors SyntaxColors
	{
		get { return _SyntaxColors; }
	}


	/// <summary>Gets or sets if the syntax of definitions is colored.</summary>
	[Category("Appearance"), DefaultValue(true)]
	public bool SyntaxHighlighting
	{
		get { return _SyntaxHighlighting; }
		set
		{
			_SyntaxHighlighting = value;
			foreach(_SqlHighlighter i in _Highlighters) { i._Enabled = value; }
		}
	}


	/// <summary>Gets or sets if keywords in definitions are bold.</summary>
	[Category("Appearance"), DefaultValue(false)]
	public bool BoldKeywords
	{
		get { return _BoldKeywords; }
		set
		{
			_BoldKeywords = value;
			foreach(_SqlHighlighter i in _Highlighters) { i._BoldKeywords = value; }
		}
	}


	/// <summary>Gets or sets the text of NULL values in tables.</summary>
	[Category("Appearance"), DefaultValue("NULL")]
	public string NullText
	{
		get { return _NullText; }
		set { _NullText = (value ?? string.Empty); }
	}


	/// <summary>Gets or sets which tab is shown after a script has been executed.</summary>
	[Category("Behavior"), DefaultValue(SqlResultActivation.DYNAMIC)]
	public SqlResultActivation Activation
	{
		get { return _Activation; }
		set { _Activation = value; }
	}


	/// <summary>Gets or sets the context menu of the run log, NULL for none.</summary>
	/// <remarks>Right-clicking an entry selects it; <see cref="SelectedLogStatement"/> gets its statement.</remarks>
	[Category("Behavior"), DefaultValue(null)]
	public ContextMenuStrip? LogContextMenuStrip
	{
		get { return _Log.ContextMenuStrip; }
		set { _Log.ContextMenuStrip = value; }
	}


	/// <summary>Gets or sets the context menu of the result tables, NULL for none.</summary>
	/// <remarks>The menu applies to the tables shown already and to new ones; <see cref="SelectedTable"/> gets the table.</remarks>
	[Category("Behavior"), DefaultValue(null)]
	public ContextMenuStrip? TableContextMenuStrip
	{
		get { return _TableMenu; }
		set
		{
			if(_TableMenu is not null) { _TableMenu.Opening -= _TableMenu_Opening; }
			_TableMenu = value;
			if(value is not null) { value.Opening += _TableMenu_Opening; }
			foreach(_ResultGrid i in TabPages.Cast<TabPage>().Concat(_Tables).Concat(_Pinned).Distinct().SelectMany(m => m.Controls.OfType<_ResultGrid>())) { i.ContextMenuStrip = value; }
		}
	}


	/// <summary>Gets or sets the function that returns the interpreter that row commands (<see cref="ISqlRowCommand"/>) write with,
	///          NULL if no row commands are offered.</summary>
	/// <remarks>While a table is edited, the context menu of the tables (<see cref="TableContextMenuStrip"/>) shows the row commands
	///          of the provider of the interpreter at its end; the function returns NULL while there is no interpreter.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Func<ISqlInterpreter?>? RowCommandInterpreter
	{
		get; set;
	}


	/// <summary>Gets or sets the function that adds the services of the application to the context of a row command before it is
	///          executed, for example the editor settings; NULL for none.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Action<SqlRowCommandContext>? ConfigureRowCommand
	{
		get; set;
	}


	/// <summary>Gets the statement of the entry selected in the run log, NULL if none is selected or the entry has no
	///          statement.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public SqlStatement? SelectedLogStatement
	{
		get { return ((_Log.SelectedItems.Count == 0) ? null : (_Log.SelectedItems[0].Tag as SqlStatement)); }
	}


	/// <summary>Gets the results of the statement of the entry selected in the run log, in the order they have arrived; empty if
	///          no entry with a statement is selected.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IReadOnlyList<SqlResult> SelectedLogResults
	{
		get
		{
			SqlStatement? statement = SelectedLogStatement;
			if((statement is null) || (_Run is null)) { return []; }

			return _Run.Results.Where(m => ReferenceEquals(m.Statement, statement)).ToArray();
		}
	}


	/// <summary>Gets or sets if the output tab shows every statement before its results.</summary>
	/// <remarks>The setting applies from the next execution on.</remarks>
	[Category("Appearance"), DefaultValue(true)]
	public bool EchoStatements
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the columns of tables in the output tab are separated by vertical lines.</summary>
	/// <remarks>The setting applies from the next execution on.</remarks>
	[Category("Appearance"), DefaultValue(true)]
	public bool ColumnSeparators
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if tables in the output tab have a header with the column names.</summary>
	/// <remarks>The setting applies from the next execution on.</remarks>
	[Category("Appearance"), DefaultValue(true)]
	public bool ColumnNames
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the output tab is shown.</summary>
	[Category("Appearance"), DefaultValue(true)]
	public bool OutputVisible
	{
		get { return _OutputVisible; }
		set
		{
			if(value == _OutputVisible) return;

			_OutputVisible = value;
			_ArrangePages();
		}
	}


	/// <summary>Gets or sets if the run log tab is shown.</summary>
	[Category("Appearance"), DefaultValue(true)]
	public bool LogVisible
	{
		get { return _LogVisible; }
		set
		{
			if(value == _LogVisible) return;

			_LogVisible = value;
			_ArrangePages();
		}
	}


	/// <summary>Gets or sets the transaction log that is shown, NULL for none.</summary>
	/// <remarks>The transaction log tab after the run log shows the entries of the log while it has entries; the log can belong to
	///          several interpreters (see <see cref="ISqlInterpreter.TransactionLog"/>). Entries of closed transactions are gray,
	///          changes undone by a rollback to a savepoint are struck out. The log can change on any thread.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public SqlTransactionLog? TransactionLog
	{
		get { return _TransactionLog; }
		set
		{
			if(value == _TransactionLog) return;

			if(_TransactionLog is not null) { _TransactionLog.Changed -= _TransactionLog_Changed; }
			_TransactionLog = value;
			if(value is not null) { value.Changed += _TransactionLog_Changed; }
			_TransactionEnded = true;
			_UpdateTransactionLog();
		}
	}


	/// <summary>Gets or sets if the transaction log tab is shown while the log has entries.</summary>
	/// <remarks>Closing the tab hides it until it is shown again (<see cref="ShowTransactionLog"/>) or a new transaction is
	///          recorded.</remarks>
	[Category("Appearance"), DefaultValue(true)]
	public bool TransactionLogVisible
	{
		get { return _TransactionLogVisible; }
		set
		{
			if(value == _TransactionLogVisible) return;

			_TransactionLogVisible = value;
			if(!value) { _TransactionLogRequested = false; }
			_ArrangePages();
		}
	}


	/// <summary>Gets the number of tables of the run that are shown; pinned tables are not counted.</summary>
	[Browsable(false)]
	public int TableCount
	{
		get { return _Tables.Count; }
	}


	/// <summary>Gets the table of the selected tab, NULL if the selected tab is not a table tab.</summary>
	[Browsable(false)]
	public SqlTable? SelectedTable
	{
		get { return (_GetSelectedPage()?.Tag as SqlTable); }
	}


	/// <summary>Gets if the selected tab can be pinned: it is a table of the run or the definition tab.</summary>
	[Browsable(false)]
	public bool CanPinSelected
	{
		get { return ((_GetSelectedPage() is TabPage page) && _IsTransient(page) && (!_IsFixed(page))); }
	}


	/// <summary>Gets the catalog item whose definition is shown in the definition tab, NULL if the tab is hidden.</summary>
	[Browsable(false)]
	public ICatalogItem? DefinitionItem
	{
		get { return _DefinitionItem; }
	}


	/// <summary>Gets the text of the definition tab.</summary>
	[Browsable(false)]
	public string DefinitionText
	{
		get { return _Definition.Text; }
	}


	/// <summary>Gets the catalog item whose properties are shown in the details tab, NULL if the tab is hidden.</summary>
	[Browsable(false)]
	public ICatalogItem? DetailsItem
	{
		get { return _DetailsItem; }
	}


	/// <summary>Gets the properties that the details tab shows as text: a line with the name and the value, separated by a tab,
	///          for every property.</summary>
	[Browsable(false)]
	public string DetailsText
	{
		get { return _GetDetailsText(_Details.Items.Cast<ListViewItem>()); }
	}


	/// <summary>Gets if the definition tab is shown and can be pinned.</summary>
	[Browsable(false)]
	public bool CanPinDefinition
	{
		get { return (_DefinitionItem is not null); }
	}


	/// <summary>Gets the number of pinned tabs, definitions and tables.</summary>
	[Browsable(false)]
	public int PinnedCount
	{
		get { return _Pinned.Count; }
	}


	/// <summary>Gets the text of the output tab.</summary>
	[Browsable(false)]
	public string OutputText
	{
		get { return _Output.Text; }
	}


	/// <summary>Gets or sets the function that computes the edit target of a table (see
	///          <see cref="ISqlInterpreter.GetEditTargetAsync"/>), NULL if tables cannot be edited.</summary>
	/// <remarks>The target is computed in the background when a table is shown. Tables can only be edited with a
	///          <see cref="Language"/>.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Func<SqlTable, CancellationToken, Task<SqlEditTarget>>? EditTargetFactory
	{
		get { return _EditTargetFactory; }
		set
		{
			_EditTargetFactory = value;
			if(value is null) return;
			foreach(_ResultGrid i in _GetGrids(false).Where(m => m._Target is null)) { _LoadTargetAsync(i).Forget("SqlResultView: edit target"); }
		}
	}


	/// <summary>Gets or sets the language that converts edited texts to values (see <see cref="ISqlLanguage.ParseValue"/>), NULL
	///          if tables cannot be edited.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ISqlLanguage? Language
	{
		get { return _Language; }
		set
		{
			_Language = value;
			_OnEditStateChanged();
		}
	}


	/// <summary>Gets or sets if edited tables cannot be changed, for example while their changes are applied.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool EditingSuspended
	{
		get { return _EditingSuspended; }
		set
		{
			if(value == _EditingSuspended) return;

			_EditingSuspended = value;
			foreach(_ResultGrid i in _GetGrids(false)) { i._Suspended = value; }
			_OnEditStateChanged();
		}
	}


	/// <summary>Gets or sets if tables are edited as soon as their edit target has been computed and allows it, without F2, a
	///          double-click or the pencil.</summary>
	/// <remarks>Setting it applies to the tables of the run, not to pinned tables.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool EditImmediately
	{
		get { return _EditImmediately; }
		set
		{
			_EditImmediately = value;
			if(!value) return;
			foreach(_ResultGrid i in _GetGrids(true)) { _BeginEditImmediately(i); }
		}
	}


	/// <summary>Gets or sets the zoom factor of the text output and the definitions, from 0.5 to 4 in tenths; other values are
	///          limited to it.</summary>
	/// <remarks>Ctrl and the mouse wheel change it by 0.1 per notch, Ctrl+0 resets it to 1.</remarks>
	[Category("Appearance"), DefaultValue(1f), Description("Zoom factor of the text output and the definitions, from 0.5 to 4.")]
	public float OutputZoom
	{
		get { return _OutputZoom; }
		set
		{
			value = _Zoom._Clamp(value);
			if(value == _OutputZoom) return;

			_OutputZoom = value;
			foreach(RichTextBox i in _TextBoxes) { _Zoom._Apply(i, value); }
			OutputZoomChanged?.Invoke(this, EventArgs.Empty);
		}
	}


	/// <summary>Gets or sets the zoom factor of the tables, from 0.5 to 4 in tenths; other values are limited to it.</summary>
	/// <remarks>The font, the row height and the column widths are scaled. Ctrl and the mouse wheel change it by 0.1 per notch,
	///          Ctrl+0 resets it to 1 (while a table is edited, Ctrl+0 sets the selected cells to NULL instead).</remarks>
	[Category("Appearance"), DefaultValue(1f), Description("Zoom factor of the tables, from 0.5 to 4.")]
	public float TableZoom
	{
		get { return _TableZoom; }
		set
		{
			value = _Zoom._Clamp(value);
			if(value == _TableZoom) return;

			_TableZoom = value;
			foreach(_ResultGrid i in _GetGrids(false)) { i._SetZoom(value); }
			TableZoomChanged?.Invoke(this, EventArgs.Empty);
		}
	}


	/// <summary>Gets or sets if every second row of the tables has a slightly different background, derived from the colors of the
	///          theme.</summary>
	[Category("Appearance"), DefaultValue(false), Description("Determines if every second row of the tables has a slightly different background.")]
	public bool AlternatingRowColors
	{
		get { return _AlternatingRowColors; }
		set
		{
			if(_AlternatingRowColors == value) return;
			_AlternatingRowColors = value;
			foreach(_ResultGrid i in _GetGrids(false)) { i.Invalidate(); }
		}
	}


	/// <summary>Gets or sets if table tabs cannot be closed or pinned, for example when the control shows the data of one table;
	///          their headers only have the pencil.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool FixedTables
	{
		get { return _FixedTables; }
		set
		{
			if(value == _FixedTables) return;

			_FixedTables = value;
			foreach(_ResultGrid i in _GetGrids(false)) { _UpdateTablePage(i); }
			Invalidate();
		}
	}


	/// <summary>Gets the edit target of the selected table, NULL if the selected tab is no table or the target has not been
	///          computed yet.</summary>
	[Browsable(false)]
	public SqlEditTarget? SelectedEditTarget
	{
		get { return _GetSelectedGrid()?._Target; }
	}


	/// <summary>Gets if the selected table can be edited and is not edited yet.</summary>
	[Browsable(false)]
	public bool CanEditSelected
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) && (!grid._IsEditing) && _CanEdit(grid)); }
	}


	/// <summary>Gets if the selected table is edited.</summary>
	[Browsable(false)]
	public bool IsEditingSelected
	{
		get { return (_GetSelectedGrid()?._IsEditing ?? false); }
	}


	/// <summary>Gets the changes of the selected table, NULL if it is not edited.</summary>
	[Browsable(false)]
	public SqlTableChanges? SelectedChanges
	{
		get { return _GetSelectedGrid()?._EditChanges; }
	}


	/// <summary>Gets why the selected table cannot be edited, NULL if it can or the selected tab is no table.</summary>
	[Browsable(false)]
	public string? SelectedEditRestrictionText
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) ? _GetRestrictionText(grid) : null); }
	}


	/// <summary>Gets if a table has pending changes, a table of the run or a pinned table.</summary>
	[Browsable(false)]
	public bool HasPendingChanges
	{
		get { return _GetGrids(false).Any(m => m._HasChanges); }
	}


	/// <summary>Gets the number of rows with pending changes in all tables.</summary>
	[Browsable(false)]
	public int PendingChangeCount
	{
		get { return _GetGrids(false).Sum(m => (m._EditChanges?.ChangeCount ?? 0)); }
	}


	/// <summary>Gets the number of rows of the selected table, NULL if the selected tab is no table; while the table is edited,
	///          new rows are counted.</summary>
	[Browsable(false)]
	public int? SelectedRowCount
	{
		get { return _GetSelectedGrid()?.RowCount; }
	}


	/// <summary>Gets the text of the number of rows of the selected table, for example "42 rows (more available)", NULL if the
	///          selected tab is no table.</summary>
	[Browsable(false)]
	public string? SelectedRowsText
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) ? _GetRowsText(grid.RowCount, grid._Table.HasMoreRows) : null); }
	}


	/// <summary>Gets if the selected table has a current cell, whose value <see cref="EditValueSelected"/> shows.</summary>
	[Browsable(false)]
	public bool HasCurrentCellSelected
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) && grid._GetCurrentCell(out _, out _)); }
	}


	/// <summary>Gets if the current cell of the selected table has a value other than NULL, which <see cref="SaveValueSelected"/>
	///          saves.</summary>
	[Browsable(false)]
	public bool HasValueSelected
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) && grid._GetCurrentCell(out int row, out int column) && grid._TryGetValue(row, column, out object? value) &&
					  (value is not (null or DBNull))); }
	}


	/// <summary>Gets if the value of the current cell of the selected table can be changed: the table is edited and the cell can be
	///          changed; binary values as well.</summary>
	[Browsable(false)]
	public bool CanChangeValueSelected
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) && grid._CanChangeCurrent); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the output tab.</summary>
	internal TabPage _OutputPage
	{
		get { return _PageOutput; }
	}


	/// <summary>Gets the run log tab.</summary>
	internal TabPage _LogPage
	{
		get { return _PageLog; }
	}


	/// <summary>Gets the list of the run log tab.</summary>
	internal ListView _LogList
	{
		get { return _Log; }
	}


	/// <summary>Gets the transaction log tab.</summary>
	internal TabPage _TransactionPage
	{
		get { return _PageTransactions; }
	}


	/// <summary>Gets the list of the transaction log tab.</summary>
	internal ListView _TransactionList
	{
		get { return _Transactions; }
	}


	/// <summary>Gets the context menu of the transaction log.</summary>
	internal ContextMenuStrip _TransactionMenuStrip
	{
		get { return _TransactionMenu; }
	}


	/// <summary>Gets the table tabs of the run.</summary>
	internal IReadOnlyList<TabPage> _TablePages
	{
		get { return _Tables; }
	}


	/// <summary>Gets the grid of the selected table, NULL if the selected tab is no table; for tests.</summary>
	internal DataGridView? _SelectedGrid
	{
		get { return _GetSelectedGrid(); }
	}


	/// <summary>Gets or sets the function that answers the question to discard the changes of a table that is closed, NULL to
	///          ask the user; for tests.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string, DialogResult>? _ConfirmForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the function that shows the dialog of <see cref="EditValueSelected"/>, NULL to show it to the user;
	///          for tests.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<_ValueDialog, DialogResult>? _ValueDialogForTest
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the background of a row of the selected table, before the tints of pending changes; for tests.</summary>
	/// <param name="row">Row index.</param>
	/// <returns>Returns the color, <see cref="Color.Empty"/> if the selected tab is no table.</returns>
	internal Color _GetRowBackColorForTest(int row)
	{
		return (_GetSelectedGrid()?._GetBackColor(row) ?? Color.Empty);
	}


	/// <summary>Handles typing in the selected table as if the user typed while it is not edited; for tests.</summary>
	/// <returns>Returns the hint shown, NULL if none.</returns>
	internal string? _AttemptEditSelectedForTest()
	{
		return ((_GetSelectedGrid() is _ResultGrid grid) ? _ShowEditHint(grid) : null);
	}



	/// <summary>Gets the statements of transaction log entries as a script: every change on its own line, ended with a
	///          semicolon. Savepoints and ends of transactions are left out.</summary>
	/// <param name="entries">Entries.</param>
	/// <param name="undone">Determines if changes undone by a rollback to a savepoint are included.</param>
	/// <returns>Returns the script, empty if there are no changes.</returns>
	internal static string _GetTransactionScript(IEnumerable<SqlTransactionLogEntry> entries, bool undone)
	{
		return string.Concat(entries.Where(m => (m.Kind == SqlTransactionLogEntryKind.CHANGE) && (m.Statement is not null) &&
												(undone || (m.State != SqlTransactionLogEntryState.UNDONE)))
									.Select(m => m.Statement!.Text.Trim() + ";" + Environment.NewLine));
	}


	/// <summary>Copies the statements of the selected transaction log entries to the clipboard.</summary>
	/// <returns>Returns TRUE if statements have been copied, FALSE if no change is selected.</returns>
	internal bool _CopyTransactions()
	{
		return _SetClipboard(_GetTransactionScript(_Transactions.SelectedItems.Cast<ListViewItem>().Select(m => (SqlTransactionLogEntry) m.Tag!), true));
	}


	/// <summary>Copies the statements of all transaction log entries to the clipboard; undone changes are left out.</summary>
	/// <returns>Returns TRUE if statements have been copied, FALSE if the log has no changes.</returns>
	internal bool _CopyAllTransactions()
	{
		return _SetClipboard(_GetTransactionScript(_TransactionLog?.Entries ?? [], false));
	}


	/// <summary>Replaces text in the cells of the selected table while it is edited; the replaced texts become pending changes.</summary>
	/// <param name="replace">Function that returns the new text of a cell for its text, NULL if the cell is not changed.</param>
	/// <param name="scope">Cells: the current cell, the selected cells, or all cells.</param>
	/// <param name="error">Returns the first error, for example a text that is no value of its column; NULL if there is none.</param>
	/// <returns>Returns the number of cells that have changed.</returns>
	/// <remarks>Cells that cannot be edited in the cell (see F2) and NULL values are skipped; texts that are no valid value are
	///          skipped and reported.</remarks>
	internal int _ReplaceInSelected(Func<string, string?> replace, _ReplaceScope scope, out string? error)
	{
		error = null;
		if(_GetSelectedGrid() is not _ResultGrid grid) { return 0; }
		if(!grid._IsEditing)
		{
			error = (_GetRestrictionText(grid) ?? "dbclient:results.edit.notediting".LookUp("The table is not edited."));
			return 0;
		}
		return grid._Replace(replace, scope, out error);
	}


	/// <summary>Gets if cells of the selected table are selected.</summary>
	internal bool _HasSelectedCells
	{
		get { return ((_GetSelectedGrid() is _ResultGrid grid) && (grid.SelectedCells.Count > 0)); }
	}


	/// <summary>Gets the search targets of the tabs, in the order of the tabs.</summary>
	/// <param name="kinds">Kinds of tabs that are searched: <see cref="_SearchTargets.OUTPUT"/>, <see cref="_SearchTargets.TABLES"/>,
	///                     <see cref="_SearchTargets.LOG"/> and <see cref="_SearchTargets.DEFINITIONS"/>.</param>
	/// <returns>Returns the targets. A match selects its tab; the control that has the focus keeps it.</returns>
	/// <remarks>Tables are searched cell by cell, row by row, in the order the columns are shown, with the text the cells show. In
	///          the run log and the transaction log, the statement, the result and the bind variables are searched.</remarks>
	internal IReadOnlyList<_SearchTarget> _GetSearchTargets(_SearchTargets kinds)
	{
		List<_SearchTarget> rval = [];

		foreach(TabPage i in TabPages)
		{
			TabPage page = i;
			Action show = () => _ShowPage(page);

			if(page == _PageOutput)
			{
				if(kinds.HasFlag(_SearchTargets.OUTPUT)) { rval.Add(_SearchTargetFactory._ForTextBox(_Output, _SearchTargets.OUTPUT, show)); }
			}
			else if(page == _PageLog)
			{
				if(kinds.HasFlag(_SearchTargets.LOG)) { rval.Add(_SearchTargetFactory._ForListView(_Log, _SearchTargets.LOG, [1, 2, 4], show)); }
			}
			else if(page == _PageTransactions)
			{
				if(kinds.HasFlag(_SearchTargets.LOG)) { rval.Add(_SearchTargetFactory._ForListView(_Transactions, _SearchTargets.LOG, [1, 2, 4], show)); }
			}
			else if(page.Controls.OfType<_ResultGrid>().FirstOrDefault() is _ResultGrid grid)
			{
				if(kinds.HasFlag(_SearchTargets.TABLES)) { rval.Add(grid._CreateSearchTarget(show)); }
			}
			else if(page.Controls.OfType<RichTextBox>().FirstOrDefault() is RichTextBox box)
			{
				if(kinds.HasFlag(_SearchTargets.DEFINITIONS)) { rval.Add(_SearchTargetFactory._ForTextBox(box, _SearchTargets.DEFINITIONS, show)); }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a type is numeric.</summary>
	/// <param name="type">Type.</param>
	/// <returns>Returns TRUE if the type is numeric, otherwise returns FALSE.</returns>
	private static bool _IsNumeric(Type type)
	{
		switch(Type.GetTypeCode(Nullable.GetUnderlyingType(type) ?? type))
		{
			case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16: case TypeCode.Int32: case TypeCode.UInt32:
			case TypeCode.Int64: case TypeCode.UInt64: case TypeCode.Single: case TypeCode.Double: case TypeCode.Decimal:
				return true;
		}
		return false;
	}


	/// <summary>Gets the name of the table or view a query reads from, as it is written in the query, for the title of its table
	///          tab.</summary>
	/// <param name="statement">Statement, NULL if unknown.</param>
	/// <param name="language">Language, NULL if unknown.</param>
	/// <returns>Returns the name, for example <c>cust</c> for <c>SELECT * FROM cust c WHERE ...</c>; NULL if the query reads from
	///          no or several tables (joins, several tables after <c>FROM</c>, <c>UNION</c>), from a subquery or from a
	///          function.</returns>
	/// <remarks>Only the outermost level of the statement counts; names in parentheses, for example in subqueries in the
	///          condition or in common table expressions, are skipped.</remarks>
	private static string? _GetSourceName(SqlStatement? statement, ISqlLanguage? language)
	{
		if((statement is null) || (language is null)) { return null; }

		string text = statement.Text;
		SqlToken[] t;
		try
		{
			t = language.Tokenize(text).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();
		}
		catch(Exception) { return null; }

		static bool isName(SqlToken token) => (token.Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER);

		string? rval = null;
		int depth = 0;
		for(int i = 0; i < t.Length; i++)
		{
			string word = t[i].GetText(text);
			if(word == "(") { depth++; continue; }
			if(word == ")") { depth--; continue; }
			if((depth != 0) || (t[i].Kind != SqlTokenKind.KEYWORD)) { continue; }

			if(word.Equals("JOIN", StringComparison.OrdinalIgnoreCase) || word.Equals("UNION", StringComparison.OrdinalIgnoreCase) ||
			   word.Equals("INTERSECT", StringComparison.OrdinalIgnoreCase) || word.Equals("EXCEPT", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			if(!word.Equals("FROM", StringComparison.OrdinalIgnoreCase)) { continue; }
			if(rval is not null) { return null; }

			int j = (i + 1);
			List<string> parts = [];
			while((j < t.Length) && isName(t[j]))
			{
				parts.Add(SqlCompletionAnalyzer.Unquote(t[j].GetText(text)));
				if(((j + 2) < t.Length) && (t[j + 1].GetText(text) == ".")) { j += 2; }
				else
				{
					j++;
					break;
				}
			}
			if((parts.Count == 0) || ((j < t.Length) && (t[j].GetText(text) == "("))) { return null; }

			rval = string.Join(".", parts);
			if((j < t.Length) && t[j].GetText(text).Equals("AS", StringComparison.OrdinalIgnoreCase)) { j++; }
			if((j < t.Length) && isName(t[j])) { j++; }
			if((j < t.Length) && (t[j].GetText(text) == ",")) { return null; }
			i = (j - 1);
		}
		return rval;
	}


	/// <summary>Gets the title of a definition tab, for example "customers - Definition".</summary>
	/// <param name="item">Catalog item, NULL if none.</param>
	/// <returns>Returns the title, followed by space for the buttons in the header.</returns>
	private static string _GetDefinitionTitle(ICatalogItem? item)
	{
		string rval = ((item is null) ? "dbclient:results.definition".LookUp("Definition")
									  : "dbclient:results.definitionof".LookUp("$name - Definition", ("name", item.DisplayName)));
		return (rval + _BUTTON_SPACE);
	}


	/// <summary>Gets the title of the details tab, for example "customers - Details".</summary>
	/// <param name="item">Catalog item, NULL if none.</param>
	/// <returns>Returns the title, followed by space for the buttons in the header.</returns>
	private static string _GetDetailsTitle(ICatalogItem? item)
	{
		string rval = ((item is null) ? "dbclient:results.details".LookUp("Details")
									  : "dbclient:results.detailsof".LookUp("$name - Details", ("name", item.DisplayName)));
		return (rval + _BUTTON_SPACE);
	}


	/// <summary>Gets properties as text.</summary>
	/// <param name="items">Items of the properties list.</param>
	/// <returns>Returns a line with the name and the value, separated by a tab, for every property.</returns>
	private static string _GetDetailsText(IEnumerable<ListViewItem> items)
	{
		return string.Join(Environment.NewLine, items.Select(m => m.Text + "\t" + m.SubItems[1].Text));
	}


	/// <summary>Sets up a read-only text box for output or definitions.</summary>
	/// <param name="box">Text box.</param>
	private static void _SetUpTextBox(RichTextBox box)
	{
		box.Dock = DockStyle.Fill;
		box.Multiline = true;
		box.ReadOnly = true;
		box.WordWrap = false;
		box.DetectUrls = false;
		box.HideSelection = false;
		box.ScrollBars = RichTextBoxScrollBars.Both;
		box.MaxLength = int.MaxValue;
		box.BorderStyle = BorderStyle.None;
		box.BackColor = SystemColors.Window;
		box.Font = new Font("Consolas", 9.75f);
	}


	/// <summary>Gets the statement text for the run log, on one line.</summary>
	/// <param name="statement">Statement, NULL if none.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetStatementText(SqlStatement? statement)
	{
		if(statement is null) { return string.Empty; }

		string text = string.Join(' ', statement.Text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		return ((text.Length > _MAX_STATEMENT_LENGTH) ? (text[.._MAX_STATEMENT_LENGTH] + "…") : text);
	}


	/// <summary>Gets the text of the bind variables of a statement for the run log, for example <c>id = 1, name = 'Bob'</c>.</summary>
	/// <param name="variables">Variables.</param>
	/// <returns>Returns the text, empty if there are no variables.</returns>
	internal static string _GetBindText(IReadOnlyList<SqlBindVariable> variables)
	{
		return string.Join(", ", variables.Select(m => m.Name + " = " + m.Value switch
		{
			null => "NULL",
			string t => "'" + t.Replace("'", "''") + "'",
			byte[] b => "X'" + Convert.ToHexString(b) + "'",
			IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
			object o => (o.ToString() ?? string.Empty)
		}));
	}


	/// <summary>Gets the text of a number of affected rows.</summary>
	/// <param name="count">Number of rows, negative if unknown.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetAffectedText(long count)
	{
		return ((count < 0) ? "dbclient:results.done".LookUp("Done")
							: ((count == 1) ? "dbclient:results.affected1".LookUp("1 row affected")
											: "dbclient:results.affected".LookUp("$count rows affected", ("count", count))));
	}


	/// <summary>Gets the text of a row count.</summary>
	/// <param name="count">Number of rows.</param>
	/// <param name="more">Determines if more rows are available.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetRowsText(long count, bool more)
	{
		string rval = ((count == 1) ? "dbclient:results.row".LookUp("1 row") : "dbclient:results.rows".LookUp("$count rows", ("count", count)));
		if(more) { rval += " " + "dbclient:results.more".LookUp("(more available)"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a syntax highlighter to a definition text box.</summary>
	/// <param name="box">Text box.</param>
	/// <returns>Returns the highlighter; it is released with the text box.</returns>
	private _SqlHighlighter _AddHighlighter(RichTextBox box)
	{
		_SqlHighlighter rval = new(box, _SyntaxColors, false) { _Enabled = _SyntaxHighlighting, _BoldKeywords = _BoldKeywords };

		_Highlighters.Add(rval);
		box.Disposed += (s, e) => _Highlighters.Remove(rval);
		return rval;
	}


	/// <summary>Updates the localized texts.</summary>
	private void _UpdateTexts()
	{
		_PageOutput.Text = "dbclient:results.output".LookUp("Output") + _BUTTON_SPACE;
		_PageLog.Text = "dbclient:results.log".LookUp("Run Log") + _BUTTON_SPACE;
		_PageDefinition.Text = _GetDefinitionTitle(_DefinitionItem);
		_PageDetails.Text = _GetDetailsTitle(_DetailsItem);
		_Details.Columns[0].Text = "dbclient:results.property".LookUp("Property");
		_Details.Columns[1].Text = "dbclient:results.value".LookUp("Value");
		foreach(TabPage i in _Pinned)
		{
			if(i.Tag is ICatalogItem item) { i.Text = _GetDefinitionTitle(item); }
		}
		_MenuPin.Text = "dbclient:results.pin".LookUp("&Pin");
		_MenuClose.Text = "dbclient:results.close".LookUp("&Close");
		_MenuTransactionCopy.Text = "dbclient:results.copy".LookUp("&Copy");
		_MenuTransactionCopyAll.Text = "dbclient:results.copyall".LookUp("Copy &All");
		_MenuTransactionClear.Text = "dbclient:results.clear".LookUp("C&lear Closed Transactions");
		_Log.Columns[0].Text = "#";
		_Log.Columns[1].Text = "dbclient:results.statement".LookUp("Statement");
		_Log.Columns[2].Text = "dbclient:results.result".LookUp("Result");
		_Log.Columns[3].Text = "dbclient:results.time".LookUp("Time");
		_Log.Columns[4].Text = "dbclient:results.bind".LookUp("Bind Variables");
		_PageTransactions.Text = "dbclient:results.transactions".LookUp("Transaction Log") + _BUTTON_SPACE;
		for(int i = 0; i < _Log.Columns.Count; i++) { _Transactions.Columns[i].Text = _Log.Columns[i].Text; }
		_UpdateTransactionLog();
		foreach(_ResultGrid i in _GetGrids(false)) { _UpdateTablePage(i); }
	}


	/// <summary>Formats the value of a property.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text: empty for NULL, lists separated by commas, other values as in table cells.</returns>
	private string _FormatProperty(object? value)
	{
		if(value is null) { return string.Empty; }
		if((value is System.Collections.IEnumerable e) && (value is not string) && (value is not byte[])) { return string.Join(", ", e.Cast<object?>().Select(_FormatProperty)); }
		return _FormatValue(value);
	}


	/// <summary>Formats a value for a table cell.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	private string _FormatValue(object? value)
	{
		switch(value)
		{
			case null:
			case DBNull:
				return _NullText;
			case string s:
				return s;
			case byte[] bytes:
				return "0x" + Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, _MAX_BYTES)) + ((bytes.Length > _MAX_BYTES) ? "…" : string.Empty);
			case bool flag:
				return (flag ? "true" : "false");
			case DateTime d:
				return d.ToString(((d.TimeOfDay == TimeSpan.Zero) ? "yyyy-MM-dd" : ((d.Millisecond == 0) ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd HH:mm:ss.fff")),
								  CultureInfo.InvariantCulture);
			case DateTimeOffset o:
				return o.ToString(((o.Millisecond == 0) ? "yyyy-MM-dd HH:mm:sszzz" : "yyyy-MM-dd HH:mm:ss.fffzzz"), CultureInfo.InvariantCulture);
			case DateOnly da:
				return da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			case TimeOnly ti:
				return ti.ToString(((ti.Millisecond == 0) ? "HH:mm:ss" : "HH:mm:ss.fff"), CultureInfo.InvariantCulture);
			case IFormattable f:
				return f.ToString(null, CultureInfo.CurrentCulture);
		}
		return (value.ToString() ?? string.Empty);
	}


	/// <summary>Sets the result text of the run log item of a statement.</summary>
	/// <param name="statement">Statement, NULL if none.</param>
	/// <param name="text">Text.</param>
	/// <param name="error">Determines if the text is an error.</param>
	private void _SetInfo(SqlStatement? statement, string text, bool error = false)
	{
		ListViewItem item;

		if((_Current is not null) && (statement is not null) && (_Current.Tag == statement))
		{
			item = _Current;
			string old = item.SubItems[2].Text;
			item.SubItems[2].Text = (string.IsNullOrEmpty(old) ? text : (old + "; " + text));
		}
		else
		{
			item = new ListViewItem([string.Empty, _GetStatementText(statement), text, string.Empty, string.Empty]) { Tag = statement };
			_Log.Items.Add(item);
		}

		if(error)
		{
			item.ForeColor = Color.Firebrick;
			_HasError = true;
		}
		item.ToolTipText = item.SubItems[2].Text;
	}


	/// <summary>Adds a table tab.</summary>
	/// <param name="table">Table.</param>
	private void _AddTable(SqlTable table)
	{
		TabPage page = new();
		string? name = _GetSourceName(table.Statement, _Language);
		_TableNumber++;

		_ResultGrid grid = new(this, table, _FormatValue, _NullText, (string.IsNullOrEmpty(name) ? "dbclient:results.table".LookUp("Result $n", ("n", _TableNumber)) : name))
		{
			ContextMenuStrip = _TableMenu,
			_Suspended = _EditingSuspended
		};
		grid._StateChanged += _Grid_StateChanged;
		grid._EditRequested += _Grid_EditRequested;
		grid._EditAttempted += _Grid_EditAttempted;
		grid._ZoomRequested += _Grid_ZoomRequested;
		grid._SetZoom(_TableZoom);
		grid._ApplyRequested += _Grid_ApplyRequested;
		grid._ColumnHeaderClicked += _Grid_ColumnHeaderClicked;
		grid._SetSortGlyph(_SortColumn, _SortDescending);
		page.Tag = table;
		page.Controls.Add(grid);
		_UpdateTablePage(grid);

		_Tables.Add(page);
		_ArrangePages();
		grid._SizeColumns();
		if(_EditTargetFactory is not null) { _LoadTargetAsync(grid).Forget("SqlResultView: edit target"); }
		_OnEditStateChanged();
	}


	/// <summary>Adds a plan tab: the steps of the plan in a tree, all expanded. Steps with a warning (<see cref="SqlPlanNode.Warning"/>)
	///          are highlighted and show it in their tooltip. Ctrl+C and the context menu copy the plan as indented text; if the plan
	///          has a document of the DBMS (<see cref="SqlPlan.Document"/>), the context menu saves it to a file.</summary>
	/// <param name="plan">Plan.</param>
	private void _AddPlan(SqlPlan plan)
	{
		_PlanNumber++;
		TreeView tree = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, HideSelection = false, ShowNodeToolTips = true, FullRowSelect = true };

		void add(TreeNodeCollection nodes, IEnumerable<SqlPlanNode> steps)
		{
			foreach(SqlPlanNode i in steps)
			{
				string text = i.GetDisplayText(_FormatValue);
				TreeNode node = new(text) { Tag = i, ToolTipText = text };
				if(i.Warning is not null)
				{
					node.ForeColor = Color.Firebrick;
					node.ToolTipText = (text + "\n\n" + i.Warning);
				}
				nodes.Add(node);
				add(node.Nodes, i.Children);
			}
		}

		tree.BeginUpdate();
		try
		{
			add(tree.Nodes, plan.Nodes);
			if(tree.Nodes.Count == 0) { tree.Nodes.Add(new TreeNode("dbclient:results.plan.empty".LookUp("(The statement has no plan.)"))); }
			tree.ExpandAll();
			tree.SelectedNode = tree.Nodes[0];
		}
		finally { tree.EndUpdate(); }

		tree.KeyDown += (s, e) =>
		{
			if(e.KeyData != (Keys.Control | Keys.C)) return;

			e.Handled = e.SuppressKeyPress = true;
			string text = plan.ToText(_FormatValue);
			if(text.Length > 0) { Clipboard.SetText(text); }
		};

		ContextMenuStrip menu = new();
		ToolStripMenuItem copy = new("dbclient:results.plan.copy".LookUp("&Copy Plan")) { ShortcutKeyDisplayString = "Ctrl+C" };
		copy.Click += (s, e) =>
		{
			string text = plan.ToText(_FormatValue);
			if(text.Length > 0) { Clipboard.SetText(text); }
		};
		menu.Items.Add(copy);
		if(plan.Document is SqlPlanDocument document)
		{
			ToolStripMenuItem save = new("dbclient:results.plan.save".LookUp("&Save Plan As…"));
			save.Click += (s, e) => _SavePlan(document);
			menu.Items.Add(save);
		}
		menu.Opening += (s, e) => ThemeManager.Apply(menu, ThemeManager.GetTheme(this));
		tree.ContextMenuStrip = menu;
		tree.Disposed += (s, e) => menu.Dispose();

		TabPage page = new() { Tag = plan, Text = ("dbclient:results.plan".LookUp("Plan $n", ("n", _PlanNumber)) + _BUTTON_SPACE),
							   ToolTipText = ((plan.Statement is null) ? string.Empty : _GetStatementText(plan.Statement)) };
		page.Controls.Add(tree);

		_Tables.Add(page);
		_ArrangePages();
	}


	/// <summary>Saves the document of a plan (<see cref="SqlPlan.Document"/>) to a file the user chooses, for example a
	///          <c>.sqlplan</c> file that SQL Server Management Studio opens.</summary>
	/// <param name="document">Document.</param>
	private void _SavePlan(SqlPlanDocument document)
	{
		string extension = document.Extension;
		using SaveFileDialog dialog = new()
		{
			Filter = (document.Description + " (*" + extension + ")|*" + extension + "|" + "dbclient:results.plan.allfiles".LookUp("All files") + " (*.*)|*.*"),
			DefaultExt = extension.TrimStart('.'), AddExtension = true, OverwritePrompt = true, FileName = ("plan" + extension)
		};
		if(dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }

		try { _WritePlan(dialog.FileName, document); }
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
		{
			ThemedMessageBox.Show(FindForm(), "dbclient:results.plan.savefailed".LookUp("The plan could not be saved: $message", ("message", ex.Message)),
								  "dbclient:results.plan.savecaption".LookUp("Save Plan"), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}


	/// <summary>Writes the document of a plan to a file, as UTF-8 without byte order mark.</summary>
	/// <param name="path">Path of the file.</param>
	/// <param name="document">Document.</param>
	internal static void _WritePlan(string path, SqlPlanDocument document)
	{
		File.WriteAllText(path, document.Text, new UTF8Encoding(false));
	}


	/// <summary>Counts the steps of a plan.</summary>
	/// <param name="steps">Steps.</param>
	/// <returns>Returns the number of the steps and of all their children.</returns>
	private static int _CountSteps(IEnumerable<SqlPlanNode> steps)
	{
		return steps.Sum(m => 1 + _CountSteps(m.Children));
	}


	/// <summary>Shows a result.</summary>
	/// <param name="result">Result.</param>
	private void _ShowResult(SqlResult result)
	{
		switch(result)
		{
			case SqlStatementStarted s:
				_StatementCount++;
				_Current = new ListViewItem([_StatementCount.ToString(CultureInfo.CurrentCulture), _GetStatementText(s.Statement), string.Empty, string.Empty,
											 _GetBindText(s.BindValues)])
				{
					Tag = s.Statement
				};
				_Log.Items.Add(_Current);
				break;
			case SqlTable t:
				_AddTable(t);
				_SetInfo(t.Statement, _GetRowsText(t.Rows.Count, t.HasMoreRows));
				break;
			case SqlRowsAffected r:
				_SetInfo(r.Statement, _GetAffectedText(r.Count));
				break;
			case SqlPlan p:
				_AddPlan(p);
				_SetInfo(p.Statement, "dbclient:results.plan.info".LookUp("Plan: $n steps", ("n", _CountSteps(p.Nodes))));
				break;
			case SqlMessage m:
				_SetInfo(m.Statement, m.Text);
				break;
			case SqlError e:
				_SetInfo(e.Statement, "dbclient:results.error".LookUp("Error: $message", ("message", e.Message)), true);
				break;
			case SqlStatementFinished f:
				if((_Current is not null) && (_Current.Tag == f.Statement))
				{
					_Current.SubItems[3].Text = f.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture) + " s";
					if(string.IsNullOrEmpty(_Current.SubItems[2].Text)) { _Current.SubItems[2].Text = "dbclient:results.done".LookUp("Done"); }
				}
				_Current = null;
				break;
		}

		_Writer?.Write([result]);
	}


	/// <summary>Shows the results that have not been shown yet.</summary>
	private void _Update()
	{
		Interlocked.Exchange(ref _Pending, 0);
		if((_Run is null) || IsDisposed) return;

		SqlRun run = _Run;
		bool completed = run.IsCompleted;
		IReadOnlyList<SqlResult> results = run.Results;
		if(results.Count > _Shown)
		{
			_Log.BeginUpdate();
			try
			{
				for(int i = _Shown; i < results.Count; i++) { _ShowResult(results[i]); }
			}
			finally { _Log.EndUpdate(); }
			_Shown = results.Count;
		}

		if(completed && (!_Completed)) { _Complete(run); }
		_FlushOutput();
	}


	/// <summary>Appends the text written so far to the output tab.</summary>
	private void _FlushOutput()
	{
		StringBuilder text = _Buffer.GetStringBuilder();
		if(text.Length == 0) return;

		_Output.AppendText(text.ToString().ReplaceLineEndings("\n"));
		text.Clear();
	}


	/// <summary>Completes the run: the statement that has not finished is marked, a cancellation is written to the output and the
	///          default tab is shown.</summary>
	/// <param name="run">Run.</param>
	private void _Complete(SqlRun run)
	{
		_Completed = true;

		if(run.IsCancelled)
		{
			_Buffer.WriteLine("dbclient:results.cancelledafter".LookUp("Execution cancelled after $time s.",
																	   ("time", run.Elapsed.TotalSeconds.ToString("0.000", CultureInfo.CurrentCulture))));

			if(_Current is not null)
			{
				_Current.SubItems[2].Text = "dbclient:results.cancelled".LookUp("Cancelled");
			}
			else { _Log.Items.Add(new ListViewItem([string.Empty, string.Empty, "dbclient:results.cancelled".LookUp("Cancelled"), string.Empty, string.Empty])); }
		}
		_Current = null;

		if(_Log.Items.Count > 0) { _Log.Items[^1].EnsureVisible(); }
		if(_Appending) return;

		TabPage page = _Activation switch
		{
			SqlResultActivation.OUTPUT => _PageOutput,
			SqlResultActivation.LOG => _PageLog,
			SqlResultActivation.DYNAMIC when ((_StartPage == _PageOutput) || (_StartPage == _PageLog)) => _StartPage,
			_ => (((_Tables.Count > 0) && (!_HasError)) ? _Tables[0] : _PageLog)
		};
		_ShowPage(page);
	}


	/// <summary>Removes the table tabs and empties the other tabs.</summary>
	private void _Reset()
	{
		if(_Run is not null) { _Run.Changed -= _Run_Changed; }
		_Run = null;
		_Writer = null;
		_Buffer.GetStringBuilder().Clear();
		_Shown = 0;
		_Completed = false;
		_Current = null;
		_StatementCount = 0;
		_TableNumber = 0;
		_PlanNumber = 0;
		_HasError = false;
		_Appending = false;

		TabPage[] tables = _Tables.ToArray();
		_Tables.Clear();
		_ArrangePages();
		foreach(TabPage i in tables) { i.Dispose(); }
		if(tables.Length > 0) { _OnEditStateChanged(); }

		_Output.Clear();
		_Log.Items.Clear();
	}


	/// <summary>Gets the control with the focus in a container.</summary>
	/// <param name="container">Container.</param>
	/// <returns>Returns the innermost active control, NULL if none.</returns>
	private static Control? _GetFocused(ContainerControl container)
	{
		Control? rval = container.ActiveControl;
		while(rval is ContainerControl c && (c.ActiveControl is not null)) { rval = c.ActiveControl; }
		return rval;
	}


	/// <summary>Gets the selected tab.</summary>
	/// <returns>Returns the selected tab, NULL if none is selected.</returns>
	/// <remarks>Unlike <see cref="TabControl.SelectedTab"/>, this method does not throw while the tabs are changed.</remarks>
	private TabPage? _GetSelectedPage()
	{
		int i = SelectedIndex;
		return (((i >= 0) && (i < TabPages.Count)) ? TabPages[i] : null);
	}


	/// <summary>Selects a tab; the focus stays with the control outside the result view that has it.</summary>
	/// <param name="page">Tab.</param>
	private void _SelectPage(TabPage page)
	{
		_KeepFocus(() => SelectedTab = page);
	}


	/// <summary>Carries out an action that changes the tabs; if a control outside the result view has the focus, it keeps it.</summary>
	/// <param name="action">Action.</param>
	private void _KeepFocus(Action action)
	{
		Form? form = FindForm();
		Control? focused = ((ContainsFocus || (form is null)) ? null : _GetFocused(form));

		action();
		if((focused is not null) && (!focused.IsDisposed) && ContainsFocus && focused.CanFocus) { focused.Focus(); }
	}


	/// <summary>Shows a tab and selects it; the output and the run log are shown again if they have been closed.</summary>
	/// <param name="page">Tab.</param>
	private void _ShowPage(TabPage page)
	{
		if(((page == _PageOutput) && (!_OutputVisible)) || ((page == _PageLog) && (!_LogVisible)))
		{
			if(page == _PageOutput) { _OutputVisible = true; } else { _LogVisible = true; }
			_ArrangePages();
		}
		else if((page == _PageTransactions) && (!TabPages.Contains(page)))
		{
			_TransactionLogVisible = _TransactionLogRequested = true;
			_ArrangePages();
		}
		if(TabPages.Contains(page)) { _SelectPage(page); }
	}


	/// <summary>Gets if a tab is replaced by the next execution or definition: a table of the run or the definition tab.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the tab can be pinned, otherwise returns FALSE.</returns>
	private bool _IsTransient(TabPage page)
	{
		return ((page == _PageDefinition) || _Tables.Contains(page));
	}


	/// <summary>Gets if a tab stays until it is closed: the output, the run log, the transaction log and pinned tabs. Its pin is
	///          filled.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the tab is pinned, otherwise returns FALSE.</returns>
	private bool _IsPinned(TabPage page)
	{
		return ((page == _PageOutput) || (page == _PageLog) || (page == _PageTransactions) || (page == _PageDetails) || _Pinned.Contains(page));
	}


	/// <summary>Gets the area of a button in the header of a tab: every tab has a cross and a pin left of it, table tabs have a
	///          pencil left of the pin.</summary>
	/// <param name="index">Index of the tab.</param>
	/// <param name="slot">Button from the right: 0 for the cross, 1 for the pin, 2 for the pencil.</param>
	/// <returns>Returns the area, an empty rectangle if there is no such tab.</returns>
	private Rectangle _GetButtonRect(int index, int slot)
	{
		if((index < 0) || (index >= TabPages.Count)) { return Rectangle.Empty; }

		Rectangle tab = GetTabRect(index);
		int size = LogicalToDeviceUnits(_BUTTON_SIZE);
		int gap = LogicalToDeviceUnits(_BUTTON_GAP);
		int x = (tab.Right - size - gap - (slot * (size + gap)));
		return new Rectangle(x, tab.Top + ((tab.Height - size) / 2), size, size);
	}


	/// <summary>Gets the index of the tab at a point.</summary>
	/// <param name="point">Point.</param>
	/// <returns>Returns the index, -1 if there is no tab at the point.</returns>
	private int _GetPageIndex(Point point)
	{
		for(int i = 0; i < TabPages.Count; i++)
		{
			if(GetTabRect(i).Contains(point)) { return i; }
		}
		return -1;
	}


	/// <summary>Draws a pin.</summary>
	/// <param name="g">Graphics.</param>
	/// <param name="r">Area.</param>
	/// <param name="color">Color.</param>
	/// <param name="filled">Determines if the head of the pin is filled, which marks a pinned tab.</param>
	private static void _DrawPin(Graphics g, Rectangle r, Color color, bool filled)
	{
		using Pen pen = new(color, Math.Max(1f, r.Width / 12f));
		float x = r.Left, y = r.Top, w = r.Width;

		if(filled)
		{
			using SolidBrush brush = new(color);
			g.FillRectangle(brush, x + (w * .3f), y, w * .4f, w * .45f);
		}
		g.DrawRectangle(pen, x + (w * .3f), y, w * .4f, w * .45f);
		g.DrawLine(pen, x + (w * .15f), y + (w * .5f), x + (w * .85f), y + (w * .5f));
		g.DrawLine(pen, x + (w * .5f), y + (w * .5f), x + (w * .5f), y + w);
	}


	/// <summary>Draws a cross.</summary>
	/// <param name="g">Graphics.</param>
	/// <param name="r">Area.</param>
	/// <param name="color">Color.</param>
	private static void _DrawCross(Graphics g, Rectangle r, Color color)
	{
		using Pen pen = new(color, Math.Max(1f, r.Width / 8f));
		float d = (r.Width * .2f);

		g.DrawLine(pen, r.Left + d, r.Top + d, r.Right - d, r.Bottom - d);
		g.DrawLine(pen, r.Right - d, r.Top + d, r.Left + d, r.Bottom - d);
	}


	/// <summary>Draws a pencil.</summary>
	/// <param name="g">Graphics.</param>
	/// <param name="r">Area.</param>
	/// <param name="color">Color.</param>
	/// <param name="active">Determines if the pencil is highlighted, which marks a table that is edited.</param>
	private static void _DrawPencil(Graphics g, Rectangle r, Color color, bool active)
	{
		float x = r.Left, y = r.Top, w = r.Width;

		if(active)
		{
			using SolidBrush back = new(Color.FromArgb(80, color));
			g.FillRectangle(back, r);
		}
		using Pen body = new(color, Math.Max(2f, w / 5f));
		using Pen tip = new(color, Math.Max(1f, w / 12f));
		g.DrawLine(body, x + (w * .38f), y + (w * .62f), x + (w * .85f), y + (w * .15f));
		g.DrawLine(tip, x + (w * .15f), y + (w * .85f), x + (w * .38f), y + (w * .62f));
	}


	/// <summary>Pins a tab: a table of the run stays in its tab, a definition moves to a tab of its own.</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the tab has been pinned, FALSE if it is neither a table of the run nor the definition tab.</returns>
	private bool _Pin(TabPage page)
	{
		if(_IsFixed(page)) { return false; }
		if(_Tables.Contains(page))
		{
			_Tables.Remove(page);
			if(_GetGrid(page) is _ResultGrid grid)
			{
				grid._Title += " (" + _RunStarted.ToString("t", CultureInfo.CurrentCulture) + ")";
				_UpdateTablePage(grid);
			}
			_Pinned.Add(page);
			_ArrangePages();
			_SelectPage(page);
			return true;
		}
		if((page != _PageDefinition) || (_DefinitionItem is null)) { return false; }

		RichTextBox box = new();
		_SetUpTextBox(box);
		_TrackTextBox(box);
		_AddHighlighter(box)._Language = _DefinitionHighlighter._Language;
		box.Text = _Definition.Text;

		TabPage pinned = new() { Text = _GetDefinitionTitle(_DefinitionItem), ToolTipText = _DefinitionItem.QualifiedName, Tag = _DefinitionItem,
								 Padding = new Padding(3) };
		pinned.Controls.Add(box);

		_Pinned.Add(pinned);
		_DefinitionItem = null;
		_Definition.Clear();
		_ArrangePages();
		_SelectPage(pinned);
		return true;
	}


	/// <summary>Closes a tab. Pinned tabs and tables are removed, the definition tab is hidden until the next definition, the output
	///          the run log and the transaction log are hidden until they are shown again.</summary>
	/// <param name="page">Tab.</param>
	private void _Close(TabPage page)
	{
		if(_IsFixed(page)) return;

		if(page == _PageOutput)
		{
			_OutputVisible = false;
		}
		else if(page == _PageLog)
		{
			_LogVisible = false;
		}
		else if(page == _PageTransactions)
		{
			_TransactionLogVisible = _TransactionLogRequested = false;
		}
		else if(page == _PageDefinition)
		{
			_DefinitionVersion++;
			_DefinitionItem = null;
			_Definition.Clear();
		}
		else if(page == _PageDetails)
		{
			_DetailsVersion++;
			_DetailsItem = null;
			_Details.Items.Clear();
		}
		else if((_GetGrid(page) is _ResultGrid grid) && grid._HasChanges && (!_ConfirmDiscard(grid))) { return; }
		else if(!(_Tables.Remove(page) || _Pinned.Remove(page))) { return; }

		bool table = (_GetGrid(page) is not null);
		_ArrangePages();
		if((page != _PageOutput) && (page != _PageLog) && (page != _PageTransactions) && (page != _PageDefinition) && (page != _PageDetails)) { page.Dispose(); }
		if(table) { _OnEditStateChanged(); }
	}


	/// <summary>Gets if the transaction log tab is shown: there is a log, the tab has not been closed, and the log has entries
	///          or the tab has been requested.</summary>
	private bool _ShowsTransactions
	{
		get { return ((_TransactionLog is not null) && _TransactionLogVisible && (_TransactionLogRequested || (_Transactions.Items.Count > 0))); }
	}


	/// <summary>Gets a font for transaction log entries.</summary>
	/// <param name="style">Style.</param>
	/// <returns>Returns the font; it is released with the control.</returns>
	private Font _GetTransactionFont(FontStyle style)
	{
		if(_TransactionFontBase != _Transactions.Font)
		{
			foreach(Font i in _TransactionFonts.Values) { i.Dispose(); }
			_TransactionFonts.Clear();
			_TransactionFontBase = _Transactions.Font;
		}

		if(!_TransactionFonts.TryGetValue(style, out Font? rval))
		{
			rval = new Font(_Transactions.Font, style);
			_TransactionFonts.Add(style, rval);
		}
		return rval;
	}


	/// <summary>Creates the item of a transaction log entry: a change with its result, or a line for a savepoint or the end of a
	///          transaction.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="gray">Color of entries of closed transactions.</param>
	/// <returns>Returns the item.</returns>
	private ListViewItem _CreateTransactionItem(SqlTransactionLogEntry entry, Color gray)
	{
		string time = entry.Time.ToLocalTime().ToString("T", CultureInfo.CurrentCulture);
		FontStyle style = FontStyle.Regular;
		ListViewItem rval;

		switch(entry.Kind)
		{
			case SqlTransactionLogEntryKind.CHANGE:
				rval = new ListViewItem([entry.Number.ToString(CultureInfo.CurrentCulture), _GetStatementText(entry.Statement), _GetAffectedText(entry.RowsAffected ?? -1),
										 time, _GetBindText(entry.BindValues)]);
				break;
			case SqlTransactionLogEntryKind.SAVEPOINT:
				rval = new ListViewItem([string.Empty, (entry.Released ? "dbclient:results.savepointreleased".LookUp("Savepoint $name (released)", ("name", entry.Savepoint ?? string.Empty))
																	   : "dbclient:results.savepoint".LookUp("Savepoint $name", ("name", entry.Savepoint ?? string.Empty))),
										 string.Empty, time, string.Empty]);
				style = FontStyle.Italic;
				break;
			default:
				rval = new ListViewItem([string.Empty, entry.End switch
				{
					SqlTransactionEnd.COMMITTED => "dbclient:results.committed".LookUp("Committed"),
					SqlTransactionEnd.DDL_COMMITTED => "dbclient:results.ddlcommitted".LookUp("Committed (DDL)"),
					SqlTransactionEnd.CONNECTION_CLOSED => "dbclient:results.connectionclosed".LookUp("Connection closed, rolled back"),
					_ => "dbclient:results.rolledback".LookUp("Rolled back")
				}, string.Empty, time, string.Empty]);
				style = FontStyle.Bold;
				break;
		}

		if(entry.State == SqlTransactionLogEntryState.UNDONE) { style |= FontStyle.Strikeout; }
		if(style != FontStyle.Regular) { rval.Font = _GetTransactionFont(style); }
		if(entry.State != SqlTransactionLogEntryState.OPEN) { rval.ForeColor = gray; }
		rval.Tag = entry;
		rval.ToolTipText = (entry.Statement?.Text ?? rval.SubItems[1].Text);
		return rval;
	}


	/// <summary>Shows the entries of the transaction log; the selected entries stay selected. The tab is shown when a new
	///          transaction has been recorded and hidden when the log has no entries.</summary>
	private void _UpdateTransactionLog()
	{
		Interlocked.Exchange(ref _TransactionPending, 0);
		if(IsDisposed) return;

		IReadOnlyList<SqlTransactionLogEntry> entries = (_TransactionLog?.Entries ?? []);
		HashSet<object> selected = _Transactions.SelectedItems.Cast<ListViewItem>().Select(m => m.Tag!).ToHashSet();
		int count = _Transactions.Items.Count;
		Color gray = Colors.EffectiveTheme[ThemeColor.GRAY_TEXT];
		if(gray.IsEmpty) { gray = SystemColors.GrayText; }

		_Transactions.BeginUpdate();
		try
		{
			_Transactions.Items.Clear();
			foreach(SqlTransactionLogEntry i in entries)
			{
				ListViewItem item = _CreateTransactionItem(i, gray);
				_Transactions.Items.Add(item);
				if(selected.Contains(i)) { item.Selected = true; }
			}
			if(_Transactions.Items.Count > count) { _Transactions.Items[^1].EnsureVisible(); }
		}
		finally { _Transactions.EndUpdate(); }

		bool ended = ((entries.Count == 0) || (entries[^1].Kind == SqlTransactionLogEntryKind.END));
		if(_TransactionEnded && (!ended)) { _TransactionLogVisible = true; }
		_TransactionEnded = ended;

		if(TabPages.Contains(_PageTransactions) != _ShowsTransactions) { _ArrangePages(); }
	}


	/// <summary>Puts a text on the clipboard.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the text has been put on the clipboard, FALSE if it is empty.</returns>
	private static bool _SetClipboard(string text)
	{
		if(text.Length == 0) { return false; }

		Clipboard.SetText(text);
		return true;
	}


	/// <summary>Records the selected tab as the last one shown.</summary>
	private void _RecordSelection()
	{
		if(_Arranging || (_GetSelectedPage() is not TabPage page)) return;

		_History.Remove(page);
		_History.Add(page);
	}


	/// <summary>Puts the tabs in their order: output, tables, run log, transaction log, definition, properties, pinned tabs. The selected tab stays selected if it
	///          is still shown, otherwise the tab shown last before it is selected.</summary>
	/// <remarks>The tabs are added again instead of inserted, because inserting a tab before the selected tab leaves the tab control
	///          with a selected index beyond its tabs.</remarks>
	private void _ArrangePages()
	{
		TabPage? selected = _GetSelectedPage();
		int index = SelectedIndex;

		_History.RemoveAll(m => (m != _PageOutput) && (m != _PageLog) && (m != _PageTransactions) && (m != _PageDefinition) && (m != _PageDetails) && (!_Tables.Contains(m)) &&
								(!_Pinned.Contains(m)));
		_Arranging = true;
		try
		{
			_KeepFocus(() =>
			{
				SuspendLayout();
				try
				{
					TabPages.Clear();
					if(_OutputVisible) { TabPages.Add(_PageOutput); }
					foreach(TabPage i in _Tables) { TabPages.Add(i); }
					if(_LogVisible) { TabPages.Add(_PageLog); }
					if(_ShowsTransactions) { TabPages.Add(_PageTransactions); }
					if(_DefinitionItem is not null) { TabPages.Add(_PageDefinition); }
					if(_DetailsItem is not null) { TabPages.Add(_PageDetails); }
					foreach(TabPage i in _Pinned) { TabPages.Add(i); }
				}
				finally { ResumeLayout(); }

				TabPage? last = _History.LastOrDefault(TabPages.Contains);
				if((selected is not null) && TabPages.Contains(selected))
				{
					SelectedTab = selected;
				}
				else if(last is not null)
				{
					SelectedTab = last;
				}
				else if(TabPages.Count > 0) { SelectedIndex = Math.Clamp(index, 0, TabPages.Count - 1); }
			});
		}
		finally { _Arranging = false; }
		_RecordSelection();
	}


	/// <summary>Creates the writer for the output tab.</summary>
	/// <returns>Returns the writer.</returns>
	private TextResultWriter _CreateWriter()
	{
		return new TextResultWriter(_Buffer, new TextResultOptions()
		{
			EchoStatements = EchoStatements, ColumnSeparators = ColumnSeparators, ColumnNames = ColumnNames, MaxColumnWidth = 0, NullText = _NullText
		});
	}


	/// <summary>Gets the grid of a table tab.</summary>
	/// <param name="page">Tab, NULL for none.</param>
	/// <returns>Returns the grid, NULL if the tab is no table tab.</returns>
	private static _ResultGrid? _GetGrid(TabPage? page)
	{
		return (((page is null) || page.IsDisposed) ? null : page.Controls.OfType<_ResultGrid>().FirstOrDefault());
	}


	/// <summary>Gets the grid of the selected tab.</summary>
	/// <returns>Returns the grid, NULL if the selected tab is no table tab.</returns>
	private _ResultGrid? _GetSelectedGrid()
	{
		return _GetGrid(_GetSelectedPage());
	}


	/// <summary>Gets the grids of the tables.</summary>
	/// <param name="runOnly">Determines if only the tables of the run are returned, otherwise pinned tables as well.</param>
	/// <returns>Returns the grids.</returns>
	private IEnumerable<_ResultGrid> _GetGrids(bool runOnly)
	{
		return (runOnly ? _Tables : _Tables.Concat(_Pinned)).Select(_GetGrid).OfType<_ResultGrid>().ToList();
	}


	/// <summary>Gets if a table can be edited: its edit target allows it and there is a language.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns TRUE if the table can be edited, otherwise returns FALSE.</returns>
	private bool _CanEdit(_ResultGrid grid)
	{
		return ((_Language is not null) && (_EditTargetFactory is not null) && (grid._Target?.IsEditable ?? false));
	}


	/// <summary>Gets why a table cannot be edited.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns the text, NULL if the table can be edited.</returns>
	private string? _GetRestrictionText(_ResultGrid grid)
	{
		if((_Language is null) || (_EditTargetFactory is null)) { return "dbclient:results.edit.unavailable".LookUp("Editing is not available."); }
		if(grid._Target is not SqlEditTarget target) { return "dbclient:results.edit.checking".LookUp("Checking if the data can be edited…"); }
		return target.RestrictionText;
	}


	/// <summary>Updates the text and the tool tip of a table tab: the title, a star while the table has pending changes, and
	///          whether the data can be edited.</summary>
	/// <param name="grid">Grid.</param>
	private void _UpdateTablePage(_ResultGrid grid)
	{
		if(grid.Parent is not TabPage page) return;

		string text = (grid._Title + (grid._HasChanges ? " *" : string.Empty) + (_FixedTables ? _FIXED_BUTTON_SPACE : _TABLE_BUTTON_SPACE));
		if(page.Text != text) { page.Text = text; }

		string tip = ((grid._Table.Statement is null) ? string.Empty : _GetStatementText(grid._Table.Statement));
		string edit = (grid._IsEditing ? "dbclient:results.edit.editing".LookUp("The data is edited. Apply or discard the changes to end editing.")
									   : (_GetRestrictionText(grid) ?? "dbclient:results.edit.hint".LookUp("F2, a double-click or the pencil edits the data.")));
		if(grid._Target?.Note is string note) { edit += "\n" + note; }
		tip = ((tip.Length == 0) ? edit : (tip + "\n" + edit));
		if(page.ToolTipText != tip) { page.ToolTipText = tip; }
	}


	/// <summary>Shows below the current cell why a table that is not edited cannot be edited, or how editing starts.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns the hint, NULL if the table is edited.</returns>
	private string? _ShowEditHint(_ResultGrid grid)
	{
		if(grid._IsEditing || grid.IsDisposed) { return null; }

		string rval = (_GetRestrictionText(grid) ?? "dbclient:results.edit.hint".LookUp("F2, a double-click or the pencil edits the data."));
		grid._ShowTip(rval);
		return rval;
	}


	/// <summary>Raises the <see cref="EditStateChanged"/> event.</summary>
	private void _OnEditStateChanged()
	{
		if(IsDisposed || Disposing) return;
		EditStateChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Lets a text box zoom with <see cref="OutputZoom"/>: Ctrl and the mouse wheel and Ctrl+0 change the zoom of all text
	///          boxes.</summary>
	/// <param name="box">Text box.</param>
	private void _TrackTextBox(RichTextBox box)
	{
		_TextBoxes.Add(box);
		box.MouseWheel += _TextBox_MouseWheel;
		box.KeyDown += _TextBox_KeyDown;
		box.HandleCreated += (s, e) => { if(_OutputZoom != 1f) { _Zoom._Apply(box, _OutputZoom); } };
		box.Disposed += (s, e) => _TextBoxes.Remove(box);
		if(_OutputZoom != 1f) { _Zoom._Apply(box, _OutputZoom); }
	}


	/// <summary>Starts to compute the edit target of a table, unless it is computed already.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns the task that computes the target.</returns>
	private Task _LoadTargetAsync(_ResultGrid grid)
	{
		if((grid._TargetTask is null) || (grid._TargetTask.IsCompleted && (grid._Target is null))) { grid._TargetTask = _ComputeTargetAsync(grid); }
		return grid._TargetTask;
	}


	/// <summary>Computes the edit target of a table in the background; a table whose target cannot be computed cannot be
	///          edited.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns a task that completes on the thread of the control.</returns>
	private async Task _ComputeTargetAsync(_ResultGrid grid)
	{
		if((_EditTargetFactory is not Func<SqlTable, CancellationToken, Task<SqlEditTarget>> factory) || grid.IsDisposed) return;

		SqlTable table = grid._Table;
		CancellationToken token = grid._CancellationToken;
		SqlEditTarget target;
		try
		{
			target = await Task.Run(() => factory(table, token), token).ConfigureAwait(false);
		}
		catch(OperationCanceledException) { return; }
		catch(Exception) { target = SqlEditTarget.CreateReadOnly(table, SqlEditRestriction.UNKNOWN_TABLE); }

		await new _ControlThreadAwaiter(this);
		if(IsDisposed || grid.IsDisposed) return;

		grid._Target = target;
		_BeginEditImmediately(grid);
		_Grid_StateChanged(grid, EventArgs.Empty);
	}


	/// <summary>Begins to edit a table if <see cref="EditImmediately"/> is set and its edit target allows it; the current cell is
	///          not edited.</summary>
	/// <param name="grid">Grid.</param>
	private void _BeginEditImmediately(_ResultGrid grid)
	{
		if(_EditImmediately && (!grid._IsEditing) && (!_EditingSuspended) && _CanEdit(grid)) { grid._BeginEdit(); }
	}


	/// <summary>Gets if a tab is a table tab that cannot be closed or pinned (see <see cref="FixedTables"/>).</summary>
	/// <param name="page">Tab.</param>
	/// <returns>Returns TRUE if the tab is fixed, otherwise returns FALSE.</returns>
	private bool _IsFixed(TabPage page)
	{
		return (_FixedTables && (_GetGrid(page) is not null));
	}


	/// <summary>Begins to edit a table; if it cannot be edited, the reason is shown.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="editCell">Determines if the current cell is edited at once, if it can be edited.</param>
	/// <returns>Returns TRUE if the table is edited, otherwise returns FALSE.</returns>
	/// <remarks>The edit target is computed first if it is not known yet.</remarks>
	private async Task<bool> _BeginEditAsync(_ResultGrid grid, bool editCell)
	{
		if(grid._IsEditing)
		{
			if(editCell) { grid._EditCurrentCell(); }
			return true;
		}
		if((_EditTargetFactory is not null) && (_Language is not null) && (grid._Target is null))
		{
			await _LoadTargetAsync(grid);
			await new _ControlThreadAwaiter(this);
		}
		if(IsDisposed || grid.IsDisposed) { return false; }

		if(_EditingSuspended || (!_CanEdit(grid)) || (!grid._BeginEdit()))
		{
			if(_GetRestrictionText(grid) is string text) { grid._ShowTip(text); }
			return false;
		}
		if(grid.Visible && grid.CanFocus) { grid.Focus(); }
		if(grid._Target?.Note is string note) { grid._ShowTip(note); }
		if(editCell) { grid._EditCurrentCell(); }
		return true;
	}


	/// <summary>Begins or ends editing a table; editing a table with pending changes does not end.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns TRUE if the table is edited afterwards, otherwise returns FALSE.</returns>
	private async Task<bool> _ToggleEditAsync(_ResultGrid grid)
	{
		if(!grid._IsEditing) { return await _BeginEditAsync(grid, false); }
		if(grid._EndEdit(false)) { return false; }

		grid._ShowTip("dbclient:results.edit.pending".LookUp("The table has pending changes. Apply or discard them to end editing."));
		return true;
	}


	/// <summary>Asks to discard the changes of a table that is closed.</summary>
	/// <param name="grid">Grid.</param>
	/// <returns>Returns TRUE if the changes are discarded, FALSE if the table is not closed.</returns>
	private bool _ConfirmDiscard(_ResultGrid grid)
	{
		string text = "dbclient:results.edit.discardclose".LookUp("The table $name has pending changes. Close it and discard them?", ("name", grid._Title));
		DialogResult answer = (_ConfirmForTest?.Invoke(text) ?? ThemedMessageBox.Show(FindForm(), text, "dbclient:results.edit.caption".LookUp("Edit Data"),
																					   MessageBoxButtons.OKCancel, MessageBoxIcon.Warning));
		return (answer == DialogResult.OK);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a run; its results are shown as they arrive.</summary>
	/// <param name="run">Run.</param>
	/// <exception cref="ArgumentNullException">Thrown when the run is NULL.</exception>
	public void Show(SqlRun run)
	{
		ArgumentNullException.ThrowIfNull(run);

		_StartPage = ((_Run is null) ? null : _GetSelectedPage());
		_Reset();

		_Run = run;
		_RunStarted = DateTime.Now;
		_Writer = _CreateWriter();
		run.Changed += _Run_Changed;

		bool output = ((_Activation == SqlResultActivation.OUTPUT) || ((_Activation == SqlResultActivation.DYNAMIC) && (_StartPage == _PageOutput)));
		if(output && _OutputVisible)
		{
			_SelectPage(_PageOutput);
		}
		else if(_LogVisible) { _SelectPage(_PageLog); }

		_Update();
	}


	/// <summary>Shows the definition of a catalog item in the definition tab.</summary>
	/// <param name="item">Catalog item, NULL to hide the tab.</param>
	/// <param name="activate">Determines if the definition tab is brought to the front; it is always brought to the front when it
	///                        appears.</param>
	/// <returns>Returns TRUE if the definition is shown, FALSE if the item has none or a newer request has overtaken this one; the
	///          tab is hidden if the item has no definition.</returns>
	/// <remarks>The definition is loaded in the background. An error is shown in the tab. The method continues on the thread of the
	///          control, whatever the synchronization context of the caller.</remarks>
	public async Task<bool> ShowDefinitionAsync(ICatalogItem? item, bool activate = false)
	{
		int version = ++_DefinitionVersion;
		string? text = null;
		bool failed = false;

		if(item is not null)
		{
			try
			{
				text = await Task.Run(() => item.GetDefinitionAsync().AsTask()).ConfigureAwait(false);
			}
			catch(Exception ex)
			{
				text = "dbclient:results.definitionfailed".LookUp("The definition could not be loaded: $message", ("message", ex.Message));
				failed = true;
			}
			await new _ControlThreadAwaiter(this);
		}
		if((version != _DefinitionVersion) || IsDisposed) { return false; }

		if(string.IsNullOrWhiteSpace(text))
		{
			if(_DefinitionItem is not null)
			{
				_DefinitionItem = null;
				_Definition.Clear();
				_ArrangePages();
			}
			return false;
		}

		bool added = (_DefinitionItem is null);
		_DefinitionItem = item;
		_DefinitionHighlighter._Language = (failed ? null : item!.Catalog.Provider.Language);
		_Definition.Text = text.ReplaceLineEndings("\n").TrimEnd();
		_PageDefinition.Text = _GetDefinitionTitle(item);
		_PageDefinition.ToolTipText = item!.QualifiedName;
		if(added) { _ArrangePages(); }
		if(added || activate) { _SelectPage(_PageDefinition); }
		return true;
	}


	/// <summary>Shows the properties of a catalog item in the details tab (<see cref="ICatalogItem.GetPropertiesAsync"/>).</summary>
	/// <param name="item">Catalog item, NULL to hide the tab.</param>
	/// <param name="activate">Determines if the details tab is brought to the front; it is always brought to the front when it
	///                        appears.</param>
	/// <returns>Returns TRUE if the properties are shown, FALSE if the tab is hidden or a newer request has overtaken this one.</returns>
	/// <remarks>The properties are loaded in the background; an error is shown in the tab. The method continues on the thread of the
	///          control, whatever the synchronization context of the caller.</remarks>
	public async Task<bool> ShowDetailsAsync(ICatalogItem? item, bool activate = false)
	{
		int version = ++_DetailsVersion;
		IReadOnlyList<CatalogProperty> properties = [];
		string? error = null;

		if(item is not null)
		{
			try
			{
				properties = await Task.Run(() => item.GetPropertiesAsync().AsTask()).ConfigureAwait(false);
			}
			catch(Exception ex)
			{
				error = "dbclient:results.propertiesfailed".LookUp("The properties could not be loaded: $message", ("message", ex.Message));
			}
			await new _ControlThreadAwaiter(this);
		}
		if((version != _DetailsVersion) || IsDisposed) { return false; }

		if(item is null)
		{
			if(_DetailsItem is not null)
			{
				_DetailsItem = null;
				_Details.Items.Clear();
				_ArrangePages();
			}
			return false;
		}

		_Details.BeginUpdate();
		try
		{
			_Details.Items.Clear();
			_Details.Groups.Clear();
			if(error is not null)
			{
				_Details.Items.Add(new ListViewItem(["dbclient:results.propertyerror".LookUp("Error"), error]) { ToolTipText = error });
			}
			else if(properties.Count == 0)
			{
				_Details.Items.Add(new ListViewItem(["dbclient:results.noproperties".LookUp("(no properties)"), string.Empty]));
			}
			foreach(CatalogProperty i in properties)
			{
				string value = _FormatProperty(i.Value);
				ListViewItem row = new([i.Text, value]) { Tag = i, ToolTipText = value };
				if(i.Group is not null)
				{
					row.Group = (_Details.Groups[i.Group] ?? _Details.Groups.Add(i.Group, i.Group));
				}
				_Details.Items.Add(row);
			}
		}
		finally { _Details.EndUpdate(); }

		bool added = (_DetailsItem is null);
		_DetailsItem = item;
		_PageDetails.Text = _GetDetailsTitle(item);
		_PageDetails.ToolTipText = item.QualifiedName;
		if(added) { _ArrangePages(); }
		if(added || activate) { _SelectPage(_PageDetails); }
		return true;
	}


	/// <summary>Pins the definition that is shown in the definition tab: it moves to a tab of its own, which stays until it is
	///          closed.</summary>
	/// <returns>Returns TRUE if the definition has been pinned, FALSE if the definition tab is hidden.</returns>
	public bool PinDefinition()
	{
		return _Pin(_PageDefinition);
	}


	/// <summary>Pins a table of the run: its tab stays until it is closed.</summary>
	/// <param name="index">Index of the table, from 0.</param>
	/// <returns>Returns TRUE if the table has been pinned, FALSE if there is no such table.</returns>
	public bool PinTable(int index)
	{
		return (((index >= 0) && (index < _Tables.Count)) && _Pin(_Tables[index]));
	}


	/// <summary>Pins the selected tab, if it is a table of the run or the definition tab.</summary>
	/// <returns>Returns TRUE if the tab has been pinned, otherwise returns FALSE.</returns>
	public bool PinSelected()
	{
		return ((_GetSelectedPage() is TabPage page) && _Pin(page));
	}


	/// <summary>Closes the selected tab.</summary>
	/// <returns>Returns TRUE if a tab has been closed, FALSE if no tab is selected.</returns>
	public bool CloseSelected()
	{
		if(_GetSelectedPage() is not TabPage page) { return false; }

		_Close(page);
		return true;
	}


	/// <summary>Closes all pinned tabs.</summary>
	public void ClosePinned()
	{
		foreach(TabPage i in _Pinned.ToArray()) { _Close(i); }
	}


	/// <summary>Shows the output tab and brings it to the front.</summary>
	public void ShowOutput()
	{
		_ShowPage(_PageOutput);
	}


	/// <summary>Shows the run log tab and brings it to the front.</summary>
	public void ShowLog()
	{
		_ShowPage(_PageLog);
	}


	/// <summary>Shows the transaction log tab and brings it to the front, even if the log has no entries.</summary>
	/// <remarks>The tab is not shown if there is no <see cref="TransactionLog"/>.</remarks>
	public void ShowTransactionLog()
	{
		_ShowPage(_PageTransactions);
	}


	/// <summary>Removes all results; the transaction log is kept.</summary>
	public void Clear()
	{
		_Reset();
	}


	/// <summary>Shows a message that belongs to no run, for example a notification that arrived while the connection was idle: it is
	///          written to the output tab and added to the log; the tabs and the run that is shown stay.</summary>
	/// <param name="message">Message.</param>
	/// <exception cref="ArgumentNullException">Thrown when the message is NULL.</exception>
	/// <remarks>Must be called on the thread of the control.</remarks>
	public void ShowMessage(SqlMessage message)
	{
		ArgumentNullException.ThrowIfNull(message);
		if(IsDisposed) { return; }

		_Update();
		_CreateWriter().Write([message]);
		_FlushOutput();
		_Log.Items.Add(new ListViewItem([DateTime.Now.ToString("T", CultureInfo.CurrentCulture), string.Empty, message.Text, string.Empty, string.Empty]));
		_Log.Items[^1].EnsureVisible();
	}


	/// <summary>Shows the results of a run after the results that are shown, for example the statements that apply the changes
	///          of a table; tables and the selected tab stay.</summary>
	/// <param name="run">Run.</param>
	/// <exception cref="ArgumentNullException">Thrown when the run is NULL.</exception>
	public void Append(SqlRun run)
	{
		ArgumentNullException.ThrowIfNull(run);

		if(_Run is not null)
		{
			_Run.Changed -= _Run_Changed;
			_Update();
		}
		_FlushOutput();
		if(_Output.TextLength > 0) { _Buffer.WriteLine(); }

		_Run = run;
		_Shown = 0;
		_Completed = false;
		_Current = null;
		_Appending = true;
		_Writer = _CreateWriter();
		run.Changed += _Run_Changed;
		_Update();
	}


	/// <summary>Begins to edit the selected table and its current cell; if it cannot be edited, the reason is shown.</summary>
	/// <returns>Returns TRUE if the table is edited, FALSE if the selected tab is no table or the table cannot be edited.</returns>
	public Task<bool> EditSelectedAsync()
	{
		return ((_GetSelectedGrid() is _ResultGrid grid) ? _BeginEditAsync(grid, true) : Task.FromResult(false));
	}


	/// <summary>Ends editing the selected table, if it has no pending changes.</summary>
	/// <returns>Returns TRUE if the table is not edited anymore, FALSE if it has pending changes or the selected tab is no
	///          table.</returns>
	public bool EndEditSelected()
	{
		return ((_GetSelectedGrid() is _ResultGrid grid) && grid._EndEdit(false));
	}


	/// <summary>Ends editing a table, if it has no pending changes; for example after its changes have been applied.</summary>
	/// <param name="changes">Changes of the table.</param>
	/// <returns>Returns TRUE if the table is not edited anymore, FALSE if it has pending changes or no table is edited with
	///          these changes.</returns>
	public bool EndEdit(SqlTableChanges changes)
	{
		return (_GetGrids(false).FirstOrDefault(m => m._EditChanges == changes) is _ResultGrid grid) && grid._EndEdit(false);
	}


	/// <summary>Takes over the text of the cell that is edited in the selected table.</summary>
	/// <returns>Returns TRUE if no cell is edited anymore, FALSE if the text is no valid value; the error is shown at the
	///          cell.</returns>
	public bool EndCellEdit()
	{
		return ((_GetSelectedGrid() is not _ResultGrid grid) || grid._StopCellEdit(true));
	}


	/// <summary>Ends editing the cells of all tables, for example before the window is closed: a valid text is taken over, an invalid
	///          text is discarded.</summary>
	public void EndCellEdits()
	{
		foreach(_ResultGrid i in _GetGrids(false))
		{
			if(!i._StopCellEdit(true)) { i._StopCellEdit(false); }
		}
	}


	/// <summary>Sets the selected cells of the selected table to NULL; cells that cannot be changed are skipped.</summary>
	/// <returns>Returns TRUE if a cell has changed, otherwise returns FALSE.</returns>
	public bool SetNullSelected()
	{
		return (_GetSelectedGrid()?._SetNull() ?? false);
	}


	/// <summary>Adds a new row at the end of the selected table.</summary>
	/// <returns>Returns TRUE if a row has been added, FALSE if the table is not edited or rows cannot be inserted.</returns>
	public bool AddRowSelected()
	{
		if(_GetSelectedGrid() is not _ResultGrid grid) { return false; }
		if(grid._IsEditing && (!grid._EditChanges!.Target.CanInsert))
		{
			grid._ShowTip("databases:edit.error.insert".LookUp("Rows cannot be inserted into this result."));
			return false;
		}
		return grid._AddRow();
	}


	/// <summary>Marks the rows of the selected cells of the selected table as deleted; new rows are removed. <see cref="RevertSelected"/>
	///          clears the mark.</summary>
	/// <returns>Returns TRUE if a row has changed, otherwise returns FALSE.</returns>
	public bool DeleteSelectedRows()
	{
		if(_GetSelectedGrid() is not _ResultGrid grid) { return false; }

		bool rval = grid._DeleteRows();
		if((!rval) && grid._IsEditing && (!grid._EditChanges!.Target.CanDelete))
		{
			grid._ShowTip("databases:edit.error.delete".LookUp("Rows cannot be deleted from this result."));
		}
		return rval;
	}


	/// <summary>Reverts the selected cells of the selected table; whole rows are reverted if their header is selected, if they
	///          are new or if they are marked as deleted.</summary>
	/// <returns>Returns TRUE if a row has changed, otherwise returns FALSE.</returns>
	public bool RevertSelected()
	{
		return (_GetSelectedGrid()?._Revert() ?? false);
	}


	/// <summary>Shows the value of the current cell of the selected table in a dialog with several lines, for long texts; while the
	///          table is edited and the cell can be changed, the value can be changed there, binary values as hexadecimal digits.
	///          Otherwise the value is shown read-only.</summary>
	/// <returns>Returns TRUE if the value has changed, otherwise returns FALSE.</returns>
	public bool EditValueSelected()
	{
		return (_GetSelectedGrid()?._EditValue() ?? false);
	}


	/// <summary>Sets the value of the current cell of the selected table to the content of a file: the bytes for binary columns
	///          and binary values, otherwise the text (UTF-8, unless the file has another byte order mark) converted to a value of
	///          the column.</summary>
	/// <param name="path">File.</param>
	/// <returns>Returns TRUE if the value has changed, FALSE if it has not or cannot be changed (see
	///          <see cref="CanChangeValueSelected"/>).</returns>
	/// <exception cref="IOException">Thrown when the file cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be read.</exception>
	/// <exception cref="FormatException">Thrown when the text is no value of the column type.</exception>
	public bool LoadValueSelected(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		return (_GetSelectedGrid()?._LoadValue(path) ?? false);
	}


	/// <summary>Saves the value of the current cell of the selected table to a file: binary values as bytes, other values as the text
	///          they are edited with (UTF-8 without byte order mark).</summary>
	/// <param name="path">File.</param>
	/// <returns>Returns TRUE if the value has been saved, FALSE if there is no current cell or its value is NULL (see
	///          <see cref="HasValueSelected"/>).</returns>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be written.</exception>
	public bool SaveValueSelected(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		return (_GetSelectedGrid()?._SaveValue(path) ?? false);
	}


	/// <summary>Discards the changes of the selected table and ends editing it.</summary>
	/// <returns>Returns TRUE if the table was edited, otherwise returns FALSE.</returns>
	public bool DiscardSelected()
	{
		return ((_GetSelectedGrid() is _ResultGrid grid) && grid._IsEditing && grid._EndEdit(true));
	}


	/// <summary>Gets the changes of the tables that have pending changes.</summary>
	/// <param name="runOnly">Determines if only the tables of the run are included, which the next run replaces; otherwise pinned
	///                       tables as well.</param>
	/// <returns>Returns the changes.</returns>
	public IReadOnlyList<SqlTableChanges> GetPendingChanges(bool runOnly = false)
	{
		return _GetGrids(runOnly).Where(m => m._HasChanges).Select(m => m._EditChanges!).ToList();
	}


	/// <summary>Shows the sort glyph in the header of a column of the tables, also of tables that are shown later; the rows are not
	///          sorted.</summary>
	/// <param name="column">Name of the column, NULL to show no glyph.</param>
	/// <param name="descending">Determines if the glyph shows a descending order.</param>
	public void SetSortGlyph(string? column, bool descending)
	{
		_SortColumn = column;
		_SortDescending = descending;
		foreach(_ResultGrid i in _GetGrids(false)) { i._SetSortGlyph(column, descending); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TabControl                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The transaction log is shown again, because changes are not shown while the control has no handle.</remarks>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		_UpdateTransactionLog();
	}


	/// <inheritdoc/>
	/// <remarks>Nothing is painted while the selected index is beyond the tabs. The pins and crosses are drawn over the
	///          headers.</remarks>
	protected override void OnPaint(PaintEventArgs e)
	{
		if(SelectedIndex >= TabPages.Count) return;
		base.OnPaint(e);

		Color color = Colors.TextColor;
		if(color.IsEmpty) { color = Colors.EffectiveTheme[ThemeColor.TEXT]; }
		Color gray = Colors.EffectiveTheme[ThemeColor.GRAY_TEXT];
		if(gray.IsEmpty) { gray = SystemColors.GrayText; }

		e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		for(int i = 0; i < TabPages.Count; i++)
		{
			if(_IsFixed(TabPages[i]))
			{
				_ResultGrid fixedGrid = _GetGrid(TabPages[i])!;
				_DrawPencil(e.Graphics, _GetButtonRect(i, 0), ((fixedGrid._IsEditing || _CanEdit(fixedGrid)) ? color : gray), fixedGrid._IsEditing);
				continue;
			}
			_DrawCross(e.Graphics, _GetButtonRect(i, 0), color);
			_DrawPin(e.Graphics, _GetButtonRect(i, 1), color, _IsPinned(TabPages[i]));
			if(_GetGrid(TabPages[i]) is _ResultGrid grid) { _DrawPencil(e.Graphics, _GetButtonRect(i, 2), ((grid._IsEditing || _CanEdit(grid)) ? color : gray), grid._IsEditing); }
		}
	}


	/// <inheritdoc/>
	/// <remarks>The selected tab is recorded, so that closing a tab shows the tab shown last before it. <see cref="EditStateChanged"/>
	///          is raised.</remarks>
	protected override void OnSelectedIndexChanged(EventArgs e)
	{
		base.OnSelectedIndexChanged(e);
		_RecordSelection();
		_OnEditStateChanged();
	}


	/// <inheritdoc/>
	/// <remarks>A click on a cross or a middle click closes a tab, a click on the pin of a table or definition pins it, a click on
	///          the pencil of a table begins or ends editing it; a right click opens the context menu of the tab.</remarks>
	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);

		int i = _GetPageIndex(e.Location);
		if(i < 0) return;

		TabPage page = TabPages[i];
		if(_IsFixed(page))
		{
			if((e.Button == MouseButtons.Left) && _GetButtonRect(i, 0).Contains(e.Location)) { _ToggleEditAsync(_GetGrid(page)!).Forget("SqlResultView: editing"); }
			return;
		}
		if(e.Button == MouseButtons.Left)
		{
			if(_GetButtonRect(i, 0).Contains(e.Location))
			{
				_Close(page);
			}
			else if(_GetButtonRect(i, 1).Contains(e.Location))
			{
				_Pin(page);
			}
			else if((_GetGrid(page) is _ResultGrid grid) && _GetButtonRect(i, 2).Contains(e.Location)) { _ToggleEditAsync(grid).Forget("SqlResultView: editing"); }
		}
		else if(e.Button == MouseButtons.Middle)
		{
			_Close(page);
		}
		else if(e.Button == MouseButtons.Right)
		{
			_MenuPage = page;
			_MenuPin.Available = _IsTransient(page);
			ThemeManager.Apply(_TabMenu, ThemeManager.GetTheme(this));
			_TabMenu.Show(this, e.Location);
		}
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			Locale.LocaleChanged -= _Locale_LocaleChanged;
			ThemeManager.ThemeChanged -= _ThemeManager_ThemeChanged;
			if(_Run is not null) { _Run.Changed -= _Run_Changed; }
			if(_TransactionLog is not null) { _TransactionLog.Changed -= _TransactionLog_Changed; }
			_TransactionLog = null;
			_Run = null;
			_Buffer.Dispose();
			_TabMenu.Dispose();
			_TransactionMenu.Dispose();
			foreach(TabPage i in new[] { _PageOutput, _PageLog, _PageTransactions, _PageDefinition, _PageDetails })
			{
				if(!TabPages.Contains(i)) { i.Dispose(); }
			}
			foreach(Font i in _TransactionFonts.Values) { i.Dispose(); }
			_TransactionFonts.Clear();
		}
		base.Dispose(disposing);
	}



	/// <summary>Creates the context of a row command for the selected table.</summary>
	/// <param name="grid">Returns the grid of the table.</param>
	/// <returns>Returns the context, NULL if the selected table is not edited, its changes are applied or there is no interpreter.</returns>
	private SqlRowCommandContext? _CreateRowCommandContext(out _ResultGrid? grid)
	{
		grid = _GetSelectedGrid();
		if((grid?._EditChanges is not SqlTableChanges changes) || _EditingSuspended || (RowCommandInterpreter?.Invoke() is not ISqlInterpreter interpreter)) { return null; }

		SqlEditRow? row = (grid._GetCurrentCell(out int r, out _) ? grid._GetEditRow(r) : null);
		return new SqlRowCommandContext(interpreter, changes, row, FindForm());
	}


	/// <summary>Executes a row command for the current row of the selected table and takes its result over.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>Errors are shown in a message box.</remarks>
	private async Task _ExecuteRowCommandAsync(ISqlRowCommand command)
	{
		if(_CreateRowCommandContext(out _) is not SqlRowCommandContext context) { return; }

		try
		{
			ConfigureRowCommand?.Invoke(context);
			SqlRowCommandResult result = await command.ExecuteAsync(context);
			if(IsDisposed) { return; }

			if(result.RefreshesRow && (context.Row is SqlEditRow row) && context.Changes.Rows.Contains(row)) { context.Changes.RefreshRow(row, result.Values); }
			if(result.AddsRow && (result.Values is IReadOnlyList<object?> values)) { context.Changes.AddExistingRow(values); }
			_OnEditStateChanged();
		}
		catch(Exception ex) when (!IsDisposed)
		{
			ThemedMessageBox.Show(FindForm(), ex.Message, command.Text.Replace("&", string.Empty).TrimEnd('…', '.'), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the MouseWheel event of a text box: with Ctrl, <see cref="OutputZoom"/> is changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextBox_MouseWheel(object? sender, MouseEventArgs e)
	{
		if(_Zoom._HandleWheel(e, _OutputZoom) is float zoom) { OutputZoom = zoom; }
	}


	/// <summary>Handles the KeyDown event of a text box: Ctrl+0 resets <see cref="OutputZoom"/>.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextBox_KeyDown(object? sender, KeyEventArgs e)
	{
		if(!_Zoom._IsReset(e.KeyData)) return;

		e.Handled = e.SuppressKeyPress = true;
		OutputZoom = 1f;
	}


	/// <summary>Handles the request of a grid to change <see cref="TableZoom"/>.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">New zoom factor.</param>
	private void _Grid_ZoomRequested(object? sender, float e)
	{
		TableZoom = e;
	}


	/// <summary>Handles the Opening event of the context menu of the tables: the row commands of the provider are added at its end
	///          while the selected table is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Several result views may share the menu; only the view of the table the menu is opened on changes it.</remarks>
	private void _TableMenu_Opening(object? sender, CancelEventArgs e)
	{
		if((sender is not ContextMenuStrip menu) || (menu.SourceControl is not Control source) || ((source != this) && (!Contains(source)))) { return; }

		foreach(ToolStripItem i in menu.Items.Cast<ToolStripItem>().Where(m => ReferenceEquals(m.Tag, _RowCommandTag)).ToList())
		{
			menu.Items.Remove(i);
			i.Dispose();
		}
		if(_CreateRowCommandContext(out _) is not SqlRowCommandContext context) { return; }

		IReadOnlyList<ISqlRowCommand> commands = SqlRowCommands.GetCommands(context);
		if(commands.Count == 0) { return; }

		menu.Items.Add(new ToolStripSeparator() { Tag = _RowCommandTag });
		foreach(ISqlRowCommand i in commands)
		{
			string? disabled = null;
			try
			{
				disabled = i.GetDisabledText(context);
			}
			catch(Exception ex) { disabled = ex.Message; }

			ToolStripMenuItem item = new(i.Text) { Tag = _RowCommandTag, Enabled = (disabled is null), ToolTipText = disabled };
			ISqlRowCommand command = i;
			item.Click += async (s, a) => await _ExecuteRowCommandAsync(command);
			menu.Items.Add(item);
		}
		ThemeManager.Apply(menu, ThemeManager.GetTheme(this));
	}


	/// <summary>Handles the Changed event of the run.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on any thread; updates are combined.</remarks>
	private void _Run_Changed(object? sender, EventArgs e)
	{
		if(IsDisposed || (!IsHandleCreated) || (sender != _Run)) return;
		if(Interlocked.Exchange(ref _Pending, 1) != 0) return;

		try
		{
			BeginInvoke(_Update);
		}
		catch(InvalidOperationException) { Interlocked.Exchange(ref _Pending, 0); }
	}


	/// <summary>Handles the Changed event of the transaction log.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The event is raised on any thread; updates are combined.</remarks>
	private void _TransactionLog_Changed(object? sender, EventArgs e)
	{
		if(IsDisposed || (!IsHandleCreated) || (sender != _TransactionLog)) return;
		if(Interlocked.Exchange(ref _TransactionPending, 1) != 0) return;

		try
		{
			BeginInvoke(_UpdateTransactionLog);
		}
		catch(InvalidOperationException) { Interlocked.Exchange(ref _TransactionPending, 0); }
	}


	/// <summary>Handles the KeyDown event of the transaction log: Ctrl+C copies the selected statements, Ctrl+A selects all
	///          entries.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Transactions_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyData == (Keys.Control | Keys.C))
		{
			_CopyTransactions();
		}
		else if(e.KeyData == (Keys.Control | Keys.A))
		{
			foreach(ListViewItem i in _Transactions.Items) { i.Selected = true; }
		}
		else { return; }

		e.Handled = e.SuppressKeyPress = true;
	}


	/// <summary>Handles the KeyDown event of the properties list: Ctrl+C copies the selected properties, Ctrl+A selects all.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Details_KeyDown(object? sender, KeyEventArgs e)
	{
		if(e.KeyData == (Keys.Control | Keys.C))
		{
			string text = _GetDetailsText(_Details.SelectedItems.Cast<ListViewItem>());
			if(text.Length > 0) { Clipboard.SetText(text); }
		}
		else if(e.KeyData == (Keys.Control | Keys.A))
		{
			foreach(ListViewItem i in _Details.Items) { i.Selected = true; }
		}
		else { return; }

		e.Handled = e.SuppressKeyPress = true;
	}


	/// <summary>Handles the Opening event of the transaction log context menu: the items are enabled.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TransactionMenu_Opening(object? sender, CancelEventArgs e)
	{
		IReadOnlyList<SqlTransactionLogEntry> entries = (_TransactionLog?.Entries ?? []);

		_MenuTransactionCopy.Enabled = _Transactions.SelectedItems.Cast<ListViewItem>().Any(m => ((SqlTransactionLogEntry) m.Tag!).Kind == SqlTransactionLogEntryKind.CHANGE);
		_MenuTransactionCopyAll.Enabled = entries.Any(m => (m.Kind == SqlTransactionLogEntryKind.CHANGE) && (m.State != SqlTransactionLogEntryState.UNDONE));
		_MenuTransactionClear.Enabled = entries.Any(m => m.Kind == SqlTransactionLogEntryKind.END);
	}


	/// <summary>Handles the Click event of the Copy item of the transaction log context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuTransactionCopy_Click(object? sender, EventArgs e)
	{
		_CopyTransactions();
	}


	/// <summary>Handles the Click event of the Copy All item of the transaction log context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuTransactionCopyAll_Click(object? sender, EventArgs e)
	{
		_CopyAllTransactions();
	}


	/// <summary>Handles the Click event of the Clear item of the transaction log context menu: the closed transactions are
	///          removed, the open transaction stays.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuTransactionClear_Click(object? sender, EventArgs e)
	{
		_TransactionLog?.Clear();
	}


	/// <summary>Handles the ThemeChanged event of the theme manager: the colors of the transaction log are updated.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ThemeManager_ThemeChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || Disposing || (!IsHandleCreated)) return;

		BeginInvoke(_UpdateTransactionLog);
	}


	/// <summary>Handles the Click event of the pin item of the tab context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuPin_Click(object? sender, EventArgs e)
	{
		if(_MenuPage is not null) { _Pin(_MenuPage); }
		_MenuPage = null;
	}


	/// <summary>Handles the Click event of the close item of the tab context menu.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MenuClose_Click(object? sender, EventArgs e)
	{
		if(_MenuPage is not null) { _Close(_MenuPage); }
		_MenuPage = null;
	}


	/// <summary>Handles the ItemActivate event of the run log.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Log_ItemActivate(object? sender, EventArgs e)
	{
		if((_Log.SelectedItems.Count == 0) || (_Log.SelectedItems[0].Tag is not SqlStatement s)) return;

		StatementActivated?.Invoke(this, new SqlStatementEventArgs(s));
	}


	/// <summary>Handles the LocaleChanged event of the locale.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		if(IsDisposed || Disposing) return;

		if(InvokeRequired)
		{
			BeginInvoke(() => _Locale_LocaleChanged(sender, e));
			return;
		}
		_UpdateTexts();
	}


	/// <summary>Handles the state change of a grid: the tab and the pencil are updated.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_StateChanged(object? sender, EventArgs e)
	{
		if((sender is not _ResultGrid grid) || grid.IsDisposed || IsDisposed) return;

		_UpdateTablePage(grid);
		Invalidate();
		_OnEditStateChanged();
	}


	/// <summary>Handles the request of a grid to edit its table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EditRequested(object? sender, EventArgs e)
	{
		if(sender is _ResultGrid grid) { _BeginEditAsync(grid, true).Forget("SqlResultView: editing"); }
	}


	/// <summary>Handles typing in a grid whose table is not edited: a hint says why the table cannot be edited or how editing
	///          starts.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_EditAttempted(object? sender, EventArgs e)
	{
		if(sender is _ResultGrid grid) { _ShowEditHint(grid); }
	}


	/// <summary>Handles the request of a grid to apply its changes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_ApplyRequested(object? sender, EventArgs e)
	{
		if((sender is _ResultGrid grid) && (grid == _GetSelectedGrid())) { ApplyRequested?.Invoke(this, EventArgs.Empty); }
	}


	/// <summary>Handles a click on a column header of a grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_ColumnHeaderClicked(object? sender, SqlColumnEventArgs e)
	{
		ColumnHeaderClicked?.Invoke(this, e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ResultGrid                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements the grid of a table tab.</summary>
	/// <remarks><para>While the table is edited, the grid shows the rows of its changes (<see cref="SqlTableChanges"/>): changed
	///          cells are tinted, new rows are tinted and marked with "+", deleted rows are gray and struck out. The row headers show
	///          the state of the rows and the errors of the last apply.</para>
	///          <para>Changes and the result can change on any thread while they are applied; the grid shows them on its own
	///          thread.</para></remarks>
	private sealed class _ResultGrid: DataGridView, IEditable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private constants                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Width of the row headers while the table is edited, in pixels at 96 dpi.</summary>
		private const int _ROW_HEADER_WIDTH = 40;

		/// <summary>Share of the text color in the background of every second row (see <see cref="SqlResultView.AlternatingRowColors"/>).</summary>
		private const float _ALTERNATE_AMOUNT = .06f;

		/// <summary>Color that tints changed cells.</summary>
		private static readonly Color _CHANGED_COLOR = Color.Gold;

		/// <summary>Color that tints new rows.</summary>
		private static readonly Color _NEW_COLOR = Color.LimeGreen;

		/// <summary>Edit commands of every grid: Copy and the selection commands.</summary>
		private static readonly DataGridViewEditAdapter _GridAdapter = new();



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Result view.</summary>
		private readonly SqlResultView _Owner;

		/// <summary>Function that formats values.</summary>
		private readonly Func<object?, string> _Format;

		/// <summary>Text of NULL values.</summary>
		private readonly string _NullText;

		/// <summary>Zoom factor.</summary>
		private float _ZoomFactor = 1f;

		/// <summary>Font for the zoom factor, NULL at 1.</summary>
		private Font? _ZoomFont = null;

		/// <summary>Changes while the table is edited, NULL if it is not edited.</summary>
		private SqlTableChanges? _Changes = null;

		/// <summary>Text the editing control has been started with, NULL if no cell is edited.</summary>
		private string? _EditText = null;

		/// <summary>Value parsed from the text of the editing control and the cell it has been parsed for, NULL if none.</summary>
		private (int Row, int Column, object? Value)? _Parsed = null;

		/// <summary>Error of the cell whose text could not be used, NULL if none.</summary>
		private (int Row, int Column, string Message)? _CellError = null;

		/// <summary>Font of deleted rows, NULL if it has not been created yet.</summary>
		private Font? _StrikeFont = null;

		/// <summary>Font the font of deleted rows has been created for, NULL if none.</summary>
		private Font? _StrikeFontBase = null;

		/// <summary>Determines if the changes cannot be changed, because they are being applied.</summary>
		private bool _SuspendedValue = false;

		/// <summary>Determines if an update of the rows is pending, 1 if it is.</summary>
		private int _UpdatePending = 0;

		/// <summary>Cancellation of the computation of the edit target.</summary>
		private readonly CancellationTokenSource _Cancel = new();

		/// <summary>Tool tip that tells why a cell cannot be edited; it belongs to the grid, so that it is hidden and released with
		///          it.</summary>
		private readonly ToolTip _Tip = new();

		/// <summary>Background color of the editing control before it has been marked as invalid, NULL if it is not marked.</summary>
		private Color? _EditBack = null;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="owner">Result view.</param>
		/// <param name="table">Table.</param>
		/// <param name="format">Function that formats values.</param>
		/// <param name="nullText">Text of NULL values.</param>
		/// <param name="title">Title of the tab.</param>
		public _ResultGrid(SqlResultView owner, SqlTable table, Func<object?, string> format, string nullText, string title): base()
		{
			_Owner = owner;
			_Table = table;
			_Format = format;
			_NullText = nullText;
			_Title = title;

			DoubleBuffered = true;
			Dock = DockStyle.Fill;
			VirtualMode = true;
			ReadOnly = true;
			AllowUserToAddRows = false;
			AllowUserToDeleteRows = false;
			AllowUserToResizeRows = false;
			AllowUserToOrderColumns = true;
			RowHeadersVisible = false;
			BorderStyle = BorderStyle.None;
			SelectionMode = DataGridViewSelectionMode.CellSelect;
			ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
			ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
			RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
			EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
			RowTemplate.Height = (Font.Height + 7);
			ShowCellToolTips = true;

			foreach(SqlColumn i in table.Columns)
			{
				DataGridViewTextBoxColumn c = new()
				{
					HeaderText = i.Name,
					SortMode = DataGridViewColumnSortMode.NotSortable,
					ToolTipText = i.DataTypeName
				};
				if(_IsNumeric(i.Type)) { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
				Columns.Add(c);
			}
			RowCount = table.Rows.Count;
			table.Changed += _Table_Changed;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal events                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Occurs when the user asks to edit the table, with F2 or a double-click while it is not edited.</summary>
		internal event EventHandler? _EditRequested;


		/// <summary>Occurs when the user types in a cell or presses Delete while the table is not edited.</summary>
		internal event EventHandler? _EditAttempted;


		/// <summary>Occurs when Ctrl and the mouse wheel or Ctrl+0 ask for another zoom factor; the argument is the new factor.</summary>
		internal event EventHandler<float>? _ZoomRequested;


		/// <summary>Occurs when the changes have changed, or editing has begun or ended.</summary>
		internal event EventHandler? _StateChanged;


		/// <summary>Occurs when Ctrl+S is pressed while the table is edited.</summary>
		internal event EventHandler? _ApplyRequested;


		/// <summary>Occurs when the header of a column is clicked with the left mouse button.</summary>
		internal event EventHandler<SqlColumnEventArgs>? _ColumnHeaderClicked;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the table.</summary>
		internal SqlTable _Table
		{
			get;
		}


		/// <summary>Gets or sets the title of the tab, without marks and space for the buttons.</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		internal string _Title
		{
			get; set;
		}


		/// <summary>Gets or sets the edit target, NULL if it has not been computed.</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		internal SqlEditTarget? _Target
		{
			get; set;
		}


		/// <summary>Gets or sets the computation of the edit target, NULL if it has not been started.</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		internal Task? _TargetTask
		{
			get; set;
		}


		/// <summary>Gets the token that is cancelled when the grid is released.</summary>
		internal CancellationToken _CancellationToken
		{
			get { return _Cancel.Token; }
		}


		/// <summary>Gets the changes while the table is edited, NULL if it is not edited.</summary>
		internal SqlTableChanges? _EditChanges
		{
			get { return _Changes; }
		}


		/// <summary>Gets if the table is edited.</summary>
		internal bool _IsEditing
		{
			get { return (_Changes is not null); }
		}


		/// <summary>Gets if the table has pending changes.</summary>
		internal bool _HasChanges
		{
			get { return (_Changes?.HasChanges ?? false); }
		}


		/// <summary>Gets or sets if the changes cannot be changed, because they are being applied; a cell that is edited is
		///          cancelled.</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		internal bool _Suspended
		{
			get { return _SuspendedValue; }
			set
			{
				if(value == _SuspendedValue) return;

				if(value) { _StopCellEdit(false); }
				_SuspendedValue = value;
				Invalidate();
			}
		}


		/// <summary>Gets the number of rows shown.</summary>
		private int _RowTotal
		{
			get { return (_Changes?.Rows.Count ?? _Table.Rows.Count); }
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal methods                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the value of a cell, from the changes while the table is edited.</summary>
		/// <param name="row">Index of the row.</param>
		/// <param name="column">Index of the column.</param>
		/// <param name="value">Value.</param>
		/// <returns>Returns TRUE if the cell exists, otherwise returns FALSE.</returns>
		internal bool _TryGetValue(int row, int column, out object? value)
		{
			value = null;
			if((row < 0) || (column < 0)) { return false; }

			if(_Changes is SqlTableChanges changes)
			{
				IReadOnlyList<SqlEditRow> rows = changes.Rows;
				if((row >= rows.Count) || (column >= rows[row].Count)) { return false; }
				value = rows[row][column];
				return true;
			}

			IReadOnlyList<object?[]> table = _Table.Rows;
			if((row >= table.Count) || (column >= table[row].Length)) { return false; }
			value = table[row][column];
			return true;
		}


		/// <summary>Gets the row of the changes at an index.</summary>
		/// <param name="row">Index.</param>
		/// <returns>Returns the row, NULL if the table is not edited or there is no such row.</returns>
		internal SqlEditRow? _GetEditRow(int row)
		{
			IReadOnlyList<SqlEditRow>? rows = _Changes?.Rows;
			return (((rows is null) || (row < 0) || (row >= rows.Count)) ? null : rows[row]);
		}


		/// <summary>Gets if a cell can be changed.</summary>
		/// <param name="row">Index of the row.</param>
		/// <param name="column">Index of the column.</param>
		/// <param name="inline">Determines if the cell is edited in the grid; binary values cannot be edited there.</param>
		/// <param name="reason">Reason why the cell cannot be changed, NULL if there is no reason to show.</param>
		/// <returns>Returns TRUE if the cell can be changed, otherwise returns FALSE.</returns>
		internal bool _CanEdit(int row, int column, bool inline, out string? reason)
		{
			reason = null;
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue || (_Owner.Language is null) || (column < 0) ||
			   (column >= changes.Target.Columns.Count) || (_GetEditRow(row) is not SqlEditRow r))
			{
				return false;
			}

			SqlEditColumn c = changes.Target.Columns[column];
			if(!c.IsEditable)
			{
				reason = SqlEditTarget.GetText(c.Restriction);
				return false;
			}
			if(r.State == SqlEditRowState.DELETED)
			{
				reason = "dbclient:results.edit.deleted".LookUp("The row is marked as deleted.");
				return false;
			}
			if((r.State == SqlEditRowState.INSERTED) && (!ReferenceEquals(c.Table, changes.Target.InsertTable)))
			{
				reason = "dbclient:results.edit.othertable".LookUp("The column does not belong to the table new rows are inserted into.");
				return false;
			}
			if(inline && ((c.Column.Type == typeof(byte[])) || (r[column] is byte[])))
			{
				reason = "dbclient:results.edit.binary".LookUp("Binary values cannot be edited in the cell.");
				return false;
			}
			return true;
		}


		/// <summary>Begins to edit the table; the edit target must allow it.</summary>
		/// <returns>Returns TRUE if the table is edited, otherwise returns FALSE.</returns>
		internal bool _BeginEdit()
		{
			if(_Changes is not null) { return true; }
			if((_Target is not SqlEditTarget target) || (!target.IsEditable)) { return false; }

			Point current = CurrentCellAddress;
			_Changes = new SqlTableChanges(target);
			_Changes.Changed += _Changes_Changed;
			ReadOnly = false;
			SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
			RowHeadersWidth = LogicalToDeviceUnits(_ROW_HEADER_WIDTH);
			RowHeadersVisible = true;
			_UpdateRows();
			_SetCurrentCell(current.Y, current.X);
			_StateChanged?.Invoke(this, EventArgs.Empty);
			return true;
		}


		/// <summary>Ends editing the table; a cell that is edited is cancelled.</summary>
		/// <param name="discard">Determines if pending changes are discarded, otherwise editing ends only without pending
		///                       changes.</param>
		/// <returns>Returns TRUE if the table is not edited anymore, FALSE if it has pending changes.</returns>
		internal bool _EndEdit(bool discard)
		{
			if(_Changes is not SqlTableChanges changes) { return true; }

			_StopCellEdit(false);
			if(changes.HasChanges)
			{
				if(!discard) { return false; }
				changes.Discard();
			}

			changes.Changed -= _Changes_Changed;
			_Changes = null;
			_Parsed = null;
			_CellError = null;
			_EditText = null;
			ReadOnly = true;
			RowHeadersVisible = false;
			SelectionMode = DataGridViewSelectionMode.CellSelect;
			_UpdateRows();
			_StateChanged?.Invoke(this, EventArgs.Empty);
			return true;
		}


		/// <summary>Ends editing the cell that is edited.</summary>
		/// <param name="commit">Determines if the text is taken over, otherwise it is discarded.</param>
		/// <returns>Returns TRUE if no cell is edited anymore, FALSE if the text is no valid value; the error is shown at the
		///          cell.</returns>
		internal bool _StopCellEdit(bool commit)
		{
			if(!IsCurrentCellInEditMode) { return true; }

			if(commit) { return EndEdit(); }

			CancelEdit();
			EndEdit();
			_CellError = null;
			_Parsed = null;
			return true;
		}


		/// <summary>Sets the selected cells to NULL; cells that cannot be changed are skipped.</summary>
		/// <returns>Returns TRUE if a cell has changed, otherwise returns FALSE.</returns>
		internal bool _SetNull()
		{
			if(_Changes is not SqlTableChanges changes) { return false; }

			_StopCellEdit(false);
			bool rval = false;
			foreach((int Row, int Column) i in _GetSelectedCells())
			{
				if((!_CanEdit(i.Row, i.Column, false, out _)) || (_GetEditRow(i.Row) is not SqlEditRow row)) continue;
				rval |= changes.SetValue(row, i.Column, null);
			}
			return rval;
		}


		/// <summary>Adds a new row at the end and makes its first cell that can be edited the current cell.</summary>
		/// <returns>Returns TRUE if a row has been added, FALSE if rows cannot be inserted or the cell that is edited has no valid
		///          value.</returns>
		internal bool _AddRow()
		{
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue || (!changes.Target.CanInsert) || (!_StopCellEdit(true))) { return false; }

			changes.AddRow();
			int row = (RowCount - 1);
			DataGridViewColumn? column = Columns.Cast<DataGridViewColumn>().Where(m => m.Visible).OrderBy(m => m.DisplayIndex)
												.FirstOrDefault(m => _CanEdit(row, m.Index, true, out _));
			column ??= Columns.Cast<DataGridViewColumn>().Where(m => m.Visible).OrderBy(m => m.DisplayIndex).FirstOrDefault();
			if((row >= 0) && (column is not null)) { CurrentCell = Rows[row].Cells[column.Index]; }
			return true;
		}


		/// <summary>Marks the rows of the selected cells as deleted; new rows are removed, rows marked already stay marked.</summary>
		/// <returns>Returns TRUE if a row has changed, otherwise returns FALSE.</returns>
		internal bool _DeleteRows()
		{
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue) { return false; }

			SqlEditRow[] rows = _GetSelectedRows().Select(_GetEditRow).OfType<SqlEditRow>().Where(m => m.State != SqlEditRowState.DELETED).ToArray();
			if(rows.Length == 0) { return false; }

			_StopCellEdit(false);
			bool rval = false;
			foreach(SqlEditRow i in rows)
			{
				if((i.State == SqlEditRowState.INSERTED) || changes.Target.CanDelete) { rval |= changes.DeleteRow(i); }
			}
			return rval;
		}


		/// <summary>Sets the zoom factor: the font, the row height and the column widths are scaled.</summary>
		/// <param name="zoom">Zoom factor.</param>
		internal void _SetZoom(float zoom)
		{
			if(zoom == _ZoomFactor) return;

			float ratio = (zoom / _ZoomFactor);
			_ZoomFactor = zoom;

			Font? previous = _ZoomFont;
			Font font = _Owner.Font;
			_ZoomFont = ((zoom == 1f) ? null : new Font(font.FontFamily, (font.SizeInPoints * zoom), font.Style, GraphicsUnit.Point));
			if(_ZoomFont is null) { ResetFont(); }
			else { Font = _ZoomFont; }
			previous?.Dispose();

			RowTemplate.Height = (Font.Height + 7);
			foreach(DataGridViewColumn i in Columns) { i.Width = Math.Max(i.MinimumWidth, (int) Math.Round(i.Width * ratio)); }
			if(RowCount > 0) { UpdateRowHeightInfo(0, true); }
			Invalidate();
		}


		/// <summary>Gets the background of a row, before the tints of pending changes: every second row is tinted with the text
		///          color if <see cref="SqlResultView.AlternatingRowColors"/> is set.</summary>
		/// <param name="row">Row index.</param>
		/// <returns>Returns the color.</returns>
		internal Color _GetBackColor(int row)
		{
			Color rval = (DefaultCellStyle.BackColor.IsEmpty ? SystemColors.Window : DefaultCellStyle.BackColor);
			if((!_Owner.AlternatingRowColors) || ((row % 2) == 0)) { return rval; }

			Color fore = (DefaultCellStyle.ForeColor.IsEmpty ? SystemColors.WindowText : DefaultCellStyle.ForeColor);
			return _Blend(rval, fore, _ALTERNATE_AMOUNT);
		}


		/// <summary>Shows a hint below the current cell for a few seconds.</summary>
		/// <param name="text">Text.</param>
		/// <remarks>The hint is shown after the current message has been processed, below the editing control while a cell is
		///          edited.</remarks>
		internal void _ShowTip(string text)
		{
			if(IsDisposed || Disposing || (!IsHandleCreated) || (!Visible)) return;

			BeginInvoke(() =>
			{
				if(IsDisposed || Disposing || (!Visible)) return;

				Control owner = this;
				Point point = new(LogicalToDeviceUnits(8), LogicalToDeviceUnits(8));
				if(IsCurrentCellInEditMode && (EditingControl is Control edit) && edit.IsHandleCreated && edit.Visible)
				{
					owner = edit;
					point = new Point(0, edit.Height);
				}
				else if((CurrentCell is DataGridViewCell cell) && (cell.RowIndex >= 0))
				{
					Rectangle r = GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, false);
					if(!r.IsEmpty) { point = new Point(r.Left, r.Bottom); }
				}
				_Tip.Show(text, owner, point, 5000);
			});
		}


		/// <summary>Marks the editing control as invalid or valid: an invalid text has a red background.</summary>
		/// <param name="invalid">Determines if the text is invalid.</param>
		private void _MarkEditInvalid(bool invalid)
		{
			if((!IsCurrentCellInEditMode) || (EditingControl is not Control edit)) return;

			if(invalid)
			{
				_EditBack ??= edit.BackColor;
				edit.BackColor = _Blend(_EditBack.Value, Color.Red, .3f);
			}
			else if(_EditBack is Color back)
			{
				edit.BackColor = back;
				_EditBack = null;
			}
		}


		/// <summary>Edits the current cell, if it can be edited.</summary>
		/// <returns>Returns TRUE if the cell is edited, otherwise returns FALSE.</returns>
		internal bool _EditCurrentCell()
		{
			if((_Changes is null) || (CurrentCell is not DataGridViewCell cell) || (cell.RowIndex < 0) || (cell.ColumnIndex < 0)) { return false; }
			if(IsCurrentCellInEditMode) { return true; }
			if(!_CanEdit(cell.RowIndex, cell.ColumnIndex, true, out _)) { return false; }

			if(CanFocus) { Focus(); }
			return BeginEdit(true);
		}


		/// <summary>Reverts the selected cells; whole rows are reverted if their header is selected, if they are new or if they are
		///          marked as deleted. New rows are removed.</summary>
		/// <returns>Returns TRUE if a row has changed, otherwise returns FALSE.</returns>
		internal bool _Revert()
		{
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue) { return false; }

			_StopCellEdit(false);
			HashSet<int> whole = SelectedRows.Cast<DataGridViewRow>().Select(m => m.Index).ToHashSet();
			List<(SqlEditRow Row, int Column)> cells = [];
			HashSet<SqlEditRow> rows = [];
			foreach((int Row, int Column) i in _GetSelectedCells())
			{
				if(_GetEditRow(i.Row) is not SqlEditRow row) continue;
				if(whole.Contains(i.Row) || (row.State != SqlEditRowState.MODIFIED)) { rows.Add(row); }
				else { cells.Add((row, i.Column)); }
			}

			bool rval = false;
			foreach((SqlEditRow Row, int Column) i in cells)
			{
				if(!rows.Contains(i.Row)) { rval |= changes.RevertValue(i.Row, i.Column); }
			}
			foreach(SqlEditRow i in rows) { rval |= changes.RevertRow(i); }
			return rval;
		}


		/// <summary>Clears the selected cells that can be changed: a text that can be empty becomes empty, other values (numbers,
		///          blobs) become NULL.</summary>
		/// <returns>Returns TRUE if a cell has changed, otherwise returns FALSE.</returns>
		internal bool _ClearCells()
		{
			if((_Changes is not SqlTableChanges changes) || (_Owner.Language is not ISqlLanguage language) || (!_StopCellEdit(true))) { return false; }

			bool rval = false;
			foreach((int Row, int Column) i in _GetClearableCells().ToList())
			{
				if(_GetEditRow(i.Row) is not SqlEditRow row) continue;

				object? value = null;
				SqlColumn c = changes.Target.Columns[i.Column].Column;
				if((c.Type != typeof(byte[])) && (row[i.Column] is not byte[]))
				{
					try
					{
						value = language.ParseValue(string.Empty, c, CultureInfo.CurrentCulture);
						if(value is not string) { value = null; }
					}
					catch(FormatException) {}
				}
				try
				{
					rval |= changes.SetValue(row, i.Column, value);
				}
				catch(InvalidOperationException ex) { _SetCellError(i.Row, i.Column, ex.Message); }
			}
			return rval;
		}


		/// <summary>Pastes text into the cells: tab-separated values, line by line, from the top left selected cell (or the current
		///          cell) in the order the columns are shown; a single value goes into every selected cell. Cells that cannot be changed
		///          are skipped, the text of NULL (<see cref="SqlResultView.NullText"/>) is NULL, a value that is no value of the column
		///          is skipped and shows its error at the cell.</summary>
		/// <param name="text">Text.</param>
		/// <returns>Returns the number of cells that have changed.</returns>
		internal int _Paste(string text)
		{
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue || (_Owner.Language is not ISqlLanguage language) || (!_StopCellEdit(true)) ||
			   (!_GetPasteStart(out int startRow, out int startColumn)))
			{
				return 0;
			}

			string normalized = text.ReplaceLineEndings("\n");
			if(normalized.EndsWith('\n')) { normalized = normalized[..^1]; }
			string[][] lines = normalized.Split('\n').Select(m => m.Split('\t')).ToArray();

			int[] columns = Columns.Cast<DataGridViewColumn>().Where(m => m.Visible).OrderBy(m => m.DisplayIndex).Select(m => m.Index).ToArray();
			List<(int Row, int Column, string Text)> cells = [];
			if((lines.Length == 1) && (lines[0].Length == 1))
			{
				IReadOnlyList<(int Row, int Column)> selected = _GetSelectedCells();
				if(selected.Count == 0) { selected = [(startRow, startColumn)]; }
				cells.AddRange(selected.Select(m => (m.Row, m.Column, lines[0][0])));
			}
			else
			{
				int first = Array.IndexOf(columns, startColumn);
				for(int i = 0; (i < lines.Length) && (startRow + i < RowCount); i++)
				{
					for(int j = 0; (j < lines[i].Length) && (first + j < columns.Length); j++) { cells.Add((startRow + i, columns[first + j], lines[i][j])); }
				}
			}

			int rval = 0;
			string? error = null;
			foreach((int Row, int Column, string Text) i in cells)
			{
				if((!_CanEdit(i.Row, i.Column, false, out _)) || (_GetEditRow(i.Row) is not SqlEditRow row)) continue;
				try
				{
					object? value = (((_NullText.Length > 0) && (i.Text == _NullText)) ? null : language.ParseValue(i.Text, changes.Target.Columns[i.Column].Column, CultureInfo.CurrentCulture));
					if(changes.SetValue(row, i.Column, value)) { rval++; }
				}
				catch(Exception ex) when (ex is FormatException or InvalidOperationException)
				{
					error ??= ex.Message;
					_SetCellError(i.Row, i.Column, ex.Message);
				}
			}
			if(error is not null) { _ShowTip(error); }
			return rval;
		}


		/// <summary>Gets the current cell.</summary>
		/// <param name="row">Returns the index of its row.</param>
		/// <param name="column">Returns the index of its column.</param>
		/// <returns>Returns TRUE if there is a current cell, otherwise returns FALSE.</returns>
		internal bool _GetCurrentCell(out int row, out int column)
		{
			row = column = -1;
			if((CurrentCell is not DataGridViewCell cell) || (cell.RowIndex < 0) || (cell.ColumnIndex < 0) || (cell.RowIndex >= RowCount)) { return false; }

			row = cell.RowIndex;
			column = cell.ColumnIndex;
			return true;
		}


		/// <summary>Gets if the value of the current cell can be changed, binary values as well.</summary>
		internal bool _CanChangeCurrent
		{
			get { return (_GetCurrentCell(out int row, out int column) && _CanEdit(row, column, false, out _)); }
		}


		/// <summary>Shows the value of the current cell in a dialog; it is changed there if the cell can be changed.</summary>
		/// <returns>Returns TRUE if the value has changed, otherwise returns FALSE.</returns>
		internal bool _EditValue()
		{
			if((!_GetCurrentCell(out int row, out int column)) || (!_StopCellEdit(true))) { return false; }

			_TryGetValue(row, column, out object? value);
			Func<string, object?>? parse = null;
			Type? type = null;
			if((_Changes is SqlTableChanges changes) && (_Owner.Language is ISqlLanguage language) && _CanEdit(row, column, false, out _))
			{
				SqlColumn c = changes.Target.Columns[column].Column;
				parse = (text => language.ParseValue(text, c, CultureInfo.CurrentCulture));
				type = c.Type;
			}

			using _ValueDialog dlg = new(Columns[column].HeaderText, value, _GetEditText, parse, Font, type);
			DialogResult result = ((_Owner._ValueDialogForTest is Func<_ValueDialog, DialogResult> show) ? show(dlg) : dlg.ShowDialog(FindForm()));
			if((result != DialogResult.OK) || (!dlg._Changed) || (_Changes is null) || (_GetEditRow(row) is not SqlEditRow r)) { return false; }

			try
			{
				return _Changes.SetValue(r, column, dlg._Value);
			}
			catch(InvalidOperationException ex)
			{
				_SetCellError(row, column, ex.Message);
				return false;
			}
		}


		/// <summary>Sets the value of the current cell to the content of a file.</summary>
		/// <param name="path">File.</param>
		/// <returns>Returns TRUE if the value has changed, otherwise returns FALSE.</returns>
		internal bool _LoadValue(string path)
		{
			if((!_GetCurrentCell(out int row, out int column)) || (!_CanEdit(row, column, false, out _)) || (_Changes is not SqlTableChanges changes) ||
			   (_GetEditRow(row) is not SqlEditRow r) || (_Owner.Language is not ISqlLanguage language) || (!_StopCellEdit(true)))
			{
				return false;
			}

			SqlColumn c = changes.Target.Columns[column].Column;
			object? value = (((c.Type == typeof(byte[])) || (r[column] is byte[])) ? File.ReadAllBytes(path)
																					: language.ParseValue(File.ReadAllText(path, Encoding.UTF8), c, CultureInfo.CurrentCulture));
			return changes.SetValue(r, column, value);
		}


		/// <summary>Saves the value of the current cell to a file.</summary>
		/// <param name="path">File.</param>
		/// <returns>Returns TRUE if the value has been saved, FALSE if there is no current cell or its value is NULL.</returns>
		internal bool _SaveValue(string path)
		{
			if((!_GetCurrentCell(out int row, out int column)) || (!_TryGetValue(row, column, out object? value)) || (value is null or DBNull)) { return false; }

			if(value is byte[] bytes) { File.WriteAllBytes(path, bytes); }
			else { File.WriteAllText(path, _GetEditText(value), new UTF8Encoding(false)); }
			return true;
		}


		/// <summary>Replaces text in cells.</summary>
		/// <param name="replace">Function that returns the new text of a cell for its text, NULL if the cell is not changed.</param>
		/// <param name="scope">Cells.</param>
		/// <param name="error">Returns the first error, NULL if there is none.</param>
		/// <returns>Returns the number of cells that have changed.</returns>
		internal int _Replace(Func<string, string?> replace, _ReplaceScope scope, out string? error)
		{
			error = null;
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue || (_Owner.Language is not ISqlLanguage language) || (!_StopCellEdit(true))) { return 0; }

			IEnumerable<(int Row, int Column)> cells = scope switch
			{
				_ReplaceScope.CURRENT => (((CurrentCell is DataGridViewCell cell) && (cell.RowIndex >= 0) && (cell.ColumnIndex >= 0)) ? [(cell.RowIndex, cell.ColumnIndex)] : []),
				_ReplaceScope.SELECTION => _GetSelectedCells(),
				_ => Enumerable.Range(0, RowCount).SelectMany(r => Columns.Cast<DataGridViewColumn>().Where(m => m.Visible).OrderBy(m => m.DisplayIndex).Select(m => (r, m.Index)))
			};

			int rval = 0;
			foreach((int Row, int Column) i in cells.ToList())
			{
				if((!_CanEdit(i.Row, i.Column, true, out _)) || (_GetEditRow(i.Row) is not SqlEditRow row) || (!_TryGetValue(i.Row, i.Column, out object? value)) ||
				   (value is null) || (value is DBNull))
				{
					continue;
				}

				string text = _GetEditText(value);
				if((replace(text) is not string replaced) || (replaced == text)) { continue; }
				try
				{
					object? parsed = language.ParseValue(replaced, changes.Target.Columns[i.Column].Column, CultureInfo.CurrentCulture);
					if(changes.SetValue(row, i.Column, parsed)) { rval++; }
				}
				catch(Exception ex) when (ex is FormatException or InvalidOperationException)
				{
					error ??= ex.Message;
					_SetCellError(i.Row, i.Column, ex.Message);
				}
			}
			return rval;
		}


		/// <summary>Creates the search target of the grid: a unit for every cell, row by row, in the order the columns are shown,
		///          with the text the cell shows. A match makes the cell the current cell.</summary>
		/// <param name="show">Action that makes the grid visible.</param>
		/// <returns>Returns the target.</returns>
		internal _SearchTarget _CreateSearchTarget(Action show)
		{
			int[] columns = Columns.Cast<DataGridViewColumn>().Where(m => m.Visible).OrderBy(m => m.DisplayIndex).Select(m => m.Index).ToArray();
			int n = columns.Length;

			return new _SearchTarget(_SearchTargets.TABLES, this, (_RowTotal * n), unit =>
			{
				return (_TryGetValue(unit / n, columns[unit % n], out object? value) ? _Format(value) : string.Empty);
			},
			() =>
			{
				if((CurrentCell is not DataGridViewCell cell) || (cell.RowIndex < 0)) { return null; }
				int k = Array.IndexOf(columns, cell.ColumnIndex);
				return ((k < 0) ? null : (((cell.RowIndex * n) + k), 0, int.MaxValue));
			},
			(unit, start, length) =>
			{
				show();
				if((unit / n) >= RowCount) return;
				CurrentCell = Rows[unit / n].Cells[columns[unit % n]];
			});
		}


		/// <summary>Shows the sort glyph in the header of a column.</summary>
		/// <param name="column">Name of the column, NULL to show no glyph.</param>
		/// <param name="descending">Determines if the glyph shows a descending order.</param>
		internal void _SetSortGlyph(string? column, bool descending)
		{
			for(int i = 0; i < Columns.Count; i++)
			{
				bool sorted = ((column is not null) && (i < _Table.Columns.Count) && string.Equals(_Table.Columns[i].Name, column, StringComparison.OrdinalIgnoreCase));
				Columns[i].SortMode = (sorted ? DataGridViewColumnSortMode.Programmatic : DataGridViewColumnSortMode.NotSortable);
				Columns[i].HeaderCell.SortGlyphDirection = (sorted ? (descending ? SortOrder.Descending : SortOrder.Ascending) : SortOrder.None);
			}
		}


		/// <summary>Sizes the columns to their header and the first rows.</summary>
		internal void _SizeColumns()
		{
			int max = LogicalToDeviceUnits(_MAX_COLUMN_WIDTH);
			int pad = LogicalToDeviceUnits(16);
			int rows = Math.Min(_Table.Rows.Count, _MEASURED_ROWS);
			Font header = (ColumnHeadersDefaultCellStyle.Font ?? Font);

			for(int i = 0; i < Columns.Count; i++)
			{
				int w = TextRenderer.MeasureText(Columns[i].HeaderText, header).Width;
				for(int j = 0; j < rows; j++)
				{
					object?[] row = _Table.Rows[j];
					if(i < row.Length) { w = Math.Max(w, TextRenderer.MeasureText(_Format(row[i]), Font).Width); }
				}
				Columns[i].Width = Math.Min(w + pad, max);
			}
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private static methods                                                                                       //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Blends two colors.</summary>
		/// <param name="color">Base color.</param>
		/// <param name="tint">Tint.</param>
		/// <param name="amount">Share of the tint, from 0 to 1.</param>
		/// <returns>Returns the color.</returns>
		private static Color _Blend(Color color, Color tint, float amount)
		{
			return Color.FromArgb((int) Math.Round(color.R + ((tint.R - color.R) * amount)), (int) Math.Round(color.G + ((tint.G - color.G) * amount)),
								  (int) Math.Round(color.B + ((tint.B - color.B) * amount)));
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private methods                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the selected cells, the current cell if no cell is selected.</summary>
		/// <returns>Returns the row and column indexes, ordered by row and column.</returns>
		private IReadOnlyList<(int Row, int Column)> _GetSelectedCells()
		{
			List<(int Row, int Column)> rval = SelectedCells.Cast<DataGridViewCell>().Where(m => (m.RowIndex >= 0) && (m.ColumnIndex >= 0))
															.Select(m => (m.RowIndex, m.ColumnIndex)).ToList();
			foreach(DataGridViewRow i in SelectedRows)
			{
				for(int j = 0; j < Columns.Count; j++) { rval.Add((i.Index, j)); }
			}
			if((rval.Count == 0) && (CurrentCell is DataGridViewCell cell) && (cell.RowIndex >= 0)) { rval.Add((cell.RowIndex, cell.ColumnIndex)); }
			return rval.Distinct().OrderBy(m => m.Row).ThenBy(m => m.Column).ToList();
		}


		/// <summary>Gets if whole rows are selected (by their row headers) while the table is edited.</summary>
		private bool _HasRowSelection
		{
			get { return ((_Changes is not null) && (SelectedRows.Count > 0)); }
		}


		/// <summary>Gets the selected rows that <see cref="_DeleteRows"/> can mark as deleted or remove.</summary>
		/// <returns>Returns the rows.</returns>
		private IEnumerable<SqlEditRow> _GetDeletableRows()
		{
			if((_Changes is not SqlTableChanges changes) || _SuspendedValue) { return []; }
			return _GetSelectedRows().Select(_GetEditRow).OfType<SqlEditRow>()
									 .Where(m => (m.State != SqlEditRowState.DELETED) && ((m.State == SqlEditRowState.INSERTED) || changes.Target.CanDelete));
		}


		/// <summary>Gets the selected cells that can be cleared: cells that can be changed and are not NULL yet.</summary>
		/// <returns>Returns the cells.</returns>
		private IEnumerable<(int Row, int Column)> _GetClearableCells()
		{
			if((_Changes is null) || _SuspendedValue) { return []; }
			return _GetSelectedCells().Where(m => _CanEdit(m.Row, m.Column, false, out _) && _TryGetValue(m.Row, m.Column, out object? value) &&
												  (value is not (null or DBNull)) && (!((value is string text) && (text.Length == 0))));
		}


		/// <summary>Gets the cell pasting starts at: the top left selected cell, or the current cell.</summary>
		/// <param name="row">Returns the index of the row.</param>
		/// <param name="column">Returns the index of the column.</param>
		/// <returns>Returns TRUE if there is such a cell, otherwise returns FALSE.</returns>
		private bool _GetPasteStart(out int row, out int column)
		{
			IReadOnlyList<(int Row, int Column)> selected = _GetSelectedCells();
			if(selected.Count == 0) { return _GetCurrentCell(out row, out column); }

			row = selected.Min(m => m.Row);
			int r = row;
			(int Row, int Column) first = selected.Where(m => m.Row == r).OrderBy(m => Columns[m.Column].DisplayIndex).First();
			int left = selected.Min(m => Columns[m.Column].DisplayIndex);
			column = Columns.Cast<DataGridViewColumn>().FirstOrDefault(m => m.DisplayIndex == left)?.Index ?? first.Column;
			return true;
		}


		/// <summary>Gets the adapter of the editing control while a cell is edited.</summary>
		/// <returns>Returns the editing control and its adapter, NULL if no cell is edited.</returns>
		private (Control Control, IEditAdapter Adapter)? _GetEditingAdapter()
		{
			if(IsCurrentCellInEditMode && (EditingControl is Control editing) && (EditAdapters.Find(editing) is IEditAdapter adapter)) { return (editing, adapter); }
			return null;
		}


		/// <summary>Gets if the clipboard has text.</summary>
		/// <returns>Returns TRUE if it has text, otherwise returns FALSE.</returns>
		private static bool _ClipboardHasText()
		{
			try
			{
				return Clipboard.ContainsText();
			}
			catch(System.Runtime.InteropServices.ExternalException) { return false; }
		}


		/// <summary>Gets the rows of the selected cells.</summary>
		/// <returns>Returns the row indexes in ascending order.</returns>
		private IReadOnlyList<int> _GetSelectedRows()
		{
			return _GetSelectedCells().Select(m => m.Row).Distinct().ToList();
		}


		/// <summary>Gets the text a cell is edited with.</summary>
		/// <param name="value">Value.</param>
		/// <returns>Returns the text, empty for NULL.</returns>
		private string _GetEditText(object? value)
		{
			return (((value is null) || (value is DBNull)) ? string.Empty : _Format(value));
		}


		/// <summary>Makes a cell the current cell; a cell that is edited is taken over first.</summary>
		/// <param name="row">Index of the row.</param>
		/// <param name="column">Index of the column.</param>
		/// <returns>Returns TRUE if the cell is the current cell, FALSE if there is no such cell or the cell that is edited has no
		///          valid value.</returns>
		private bool _SetCurrentCell(int row, int column)
		{
			if((row < 0) || (row >= RowCount) || (column < 0) || (column >= ColumnCount) || (!Columns[column].Visible)) { return false; }

			try
			{
				CurrentCell = Rows[row].Cells[column];
				return true;
			}
			catch(InvalidOperationException) { return false; }
		}


		/// <summary>Gets the font of deleted rows.</summary>
		/// <param name="font">Font of the cell.</param>
		/// <returns>Returns the font; it is released with the grid.</returns>
		private Font _GetStrikeFont(Font font)
		{
			if((_StrikeFont is null) || (_StrikeFontBase != font))
			{
				_StrikeFont?.Dispose();
				_StrikeFont = new Font(font, font.Style | FontStyle.Strikeout);
				_StrikeFontBase = font;
			}
			return _StrikeFont;
		}


		/// <summary>Sets the error of a cell, or clears it.</summary>
		/// <param name="row">Index of the row.</param>
		/// <param name="column">Index of the column.</param>
		/// <param name="message">Message, NULL to clear the error.</param>
		private void _SetCellError(int row, int column, string? message)
		{
			if(_CellError is (int r, int c, _)) { _CellError = null; if((r < RowCount) && (c < ColumnCount)) { InvalidateCell(c, r); } }
			if(message is null) return;

			_CellError = (row, column, message);
			if((row < RowCount) && (column < ColumnCount)) { InvalidateCell(column, row); }
		}


		/// <summary>Shows the rows: the number of rows is updated and the grid is repainted.</summary>
		private void _UpdateRows()
		{
			Interlocked.Exchange(ref _UpdatePending, 0);
			if(IsDisposed) return;

			int n = _RowTotal;
			if(RowCount != n)
			{
				_StopCellEdit(false);
				RowCount = n;
			}
			Invalidate();
			EditStateChanged?.Invoke(this, EventArgs.Empty);
		}


		/// <summary>Shows the rows on the thread of the grid; updates from other threads are combined.</summary>
		private void _InvokeUpdateRows()
		{
			if(IsDisposed) return;
			if(!InvokeRequired)
			{
				_UpdateRows();
				_StateChanged?.Invoke(this, EventArgs.Empty);
				return;
			}
			if(Interlocked.Exchange(ref _UpdatePending, 1) != 0) return;

			try
			{
				BeginInvoke(() =>
				{
					_UpdateRows();
					_StateChanged?.Invoke(this, EventArgs.Empty);
				});
			}
			catch(InvalidOperationException) { Interlocked.Exchange(ref _UpdatePending, 0); }
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] DataGridView                                                                                      //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
		{
			base.OnCellValueNeeded(e);
			e.Value = (_TryGetValue(e.RowIndex, e.ColumnIndex, out object? value) ? _Format(value) : string.Empty);
		}


		/// <inheritdoc/>
		/// <remarks>While the table is edited, changed cells and new rows are tinted, deleted rows are gray and struck out.</remarks>
		protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
		{
			base.OnCellFormatting(e);
			if((e.CellStyle is not null) && (e.RowIndex >= 0) && _Owner.AlternatingRowColors) { e.CellStyle.BackColor = _GetBackColor(e.RowIndex); }
			if((e.CellStyle is null) || (!_TryGetValue(e.RowIndex, e.ColumnIndex, out object? value))) return;

			if(((value is null) || (value is DBNull)) && ((e.Value as string) == _NullText)) { e.CellStyle.ForeColor = SystemColors.GrayText; }
			if(_GetEditRow(e.RowIndex) is not SqlEditRow row) return;

			Color back = e.CellStyle.BackColor;
			if(back.IsEmpty) { back = DefaultCellStyle.BackColor; }
			if(back.IsEmpty) { back = SystemColors.Window; }

			switch(row.State)
			{
				case SqlEditRowState.DELETED:
					e.CellStyle.ForeColor = SystemColors.GrayText;
					e.CellStyle.Font = _GetStrikeFont(e.CellStyle.Font ?? Font);
					break;
				case SqlEditRowState.INSERTED:
					e.CellStyle.BackColor = _Blend(back, _NEW_COLOR, .25f);
					break;
				case SqlEditRowState.MODIFIED:
					if(row.IsChanged(e.ColumnIndex)) { e.CellStyle.BackColor = _Blend(back, _CHANGED_COLOR, .35f); }
					break;
			}
		}


		/// <inheritdoc/>
		/// <remarks>While the table is edited, the row headers show "+" for new rows, "*" for changed rows and "×" for deleted
		///          rows.</remarks>
		protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
		{
			base.OnCellPainting(e);
			if(e.Handled || (e.ColumnIndex != -1) || (e.Graphics is null) || (_GetEditRow(e.RowIndex) is not SqlEditRow row)) return;

			string glyph = row.State switch
			{
				SqlEditRowState.INSERTED => "+",
				SqlEditRowState.MODIFIED => "*",
				SqlEditRowState.DELETED => "×",
				_ => string.Empty
			};
			if(glyph.Length == 0) return;

			e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
			Color color = (e.CellStyle?.ForeColor ?? ForeColor);
			if(color.IsEmpty) { color = ForeColor; }
			TextRenderer.DrawText(e.Graphics, glyph, (e.CellStyle?.Font ?? Font), e.CellBounds, color,
								  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			e.Handled = true;
		}


		/// <inheritdoc/>
		protected override void OnCellErrorTextNeeded(DataGridViewCellErrorTextNeededEventArgs e)
		{
			base.OnCellErrorTextNeeded(e);
			if((_CellError is (int r, int c, string message)) && (r == e.RowIndex) && (c == e.ColumnIndex)) { e.ErrorText = message; }
		}


		/// <inheritdoc/>
		/// <remarks>The row header shows the error of the last apply.</remarks>
		protected override void OnRowErrorTextNeeded(DataGridViewRowErrorTextNeededEventArgs e)
		{
			base.OnRowErrorTextNeeded(e);
			if(_GetEditRow(e.RowIndex)?.Error is string error) { e.ErrorText = error; }
		}


		/// <inheritdoc/>
		/// <remarks>Cells that cannot be changed are not edited; the reason is shown.</remarks>
		protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
		{
			base.OnCellBeginEdit(e);
			if(e.Cancel) return;

			if(!_CanEdit(e.RowIndex, e.ColumnIndex, true, out string? reason))
			{
				e.Cancel = true;
				if(reason is not null) { _ShowTip(reason); }
			}
		}


		/// <inheritdoc/>
		/// <remarks>The cell is edited with its value: empty for NULL, all of the text.</remarks>
		protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
		{
			base.OnEditingControlShowing(e);
			if((_Changes is null) || (CurrentCell is not DataGridViewCell cell)) return;

			_TryGetValue(cell.RowIndex, cell.ColumnIndex, out object? value);
			_EditText = _GetEditText(value);
			e.Control.Text = _EditText;
			if(e.Control is TextBox box) { box.SelectAll(); }
		}


		/// <inheritdoc/>
		/// <remarks>The text of an edited cell is converted to a value of its column; a text that is no such value keeps the cell
		///          in edit mode and shows the error at the cell. An unchanged text does not change the value.</remarks>
		protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
		{
			base.OnCellValidating(e);
			if(e.Cancel || (_Changes is not SqlTableChanges changes) || (!IsCurrentCellInEditMode) || (e.ColumnIndex < 0) ||
			   (e.ColumnIndex >= changes.Target.Columns.Count))
			{
				return;
			}

			string text = ((e.FormattedValue as string) ?? string.Empty);
			_Parsed = null;
			if(text == _EditText)
			{
				_SetCellError(e.RowIndex, e.ColumnIndex, null);
				return;
			}

			try
			{
				if(_Owner.Language is not ISqlLanguage language) { throw new FormatException("dbclient:results.edit.unavailable".LookUp("Editing is not available.")); }
				object? value = language.ParseValue(text, changes.Target.Columns[e.ColumnIndex].Column, CultureInfo.CurrentCulture);
				_Parsed = (e.RowIndex, e.ColumnIndex, value);
				_SetCellError(e.RowIndex, e.ColumnIndex, null);
				_MarkEditInvalid(false);
			}
			catch(FormatException ex)
			{
				e.Cancel = true;
				_SetCellError(e.RowIndex, e.ColumnIndex, ex.Message);
				_MarkEditInvalid(true);
				_ShowTip(ex.Message);
			}
		}


		/// <inheritdoc/>
		/// <remarks>The value parsed from the text is set in the changes.</remarks>
		protected override void OnCellValuePushed(DataGridViewCellValueEventArgs e)
		{
			base.OnCellValuePushed(e);
			if((_Parsed is not (int r, int c, var value)) || (r != e.RowIndex) || (c != e.ColumnIndex)) return;

			_Parsed = null;
			if((_Changes is not SqlTableChanges changes) || (_GetEditRow(r) is not SqlEditRow row)) return;

			try
			{
				changes.SetValue(row, c, value);
			}
			catch(InvalidOperationException ex) { _SetCellError(r, c, ex.Message); }
		}


		/// <inheritdoc/>
		protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
		{
			base.OnCellEndEdit(e);
			if((_EditBack is Color back) && (EditingControl is Control edit)) { edit.BackColor = back; }
			_EditBack = null;
			_EditText = null;
			_Parsed = null;
			if((_CellError is (int r, int c, _)) && (r == e.RowIndex) && (c == e.ColumnIndex)) { _SetCellError(r, c, null); }
		}


		/// <inheritdoc/>
		/// <remarks>While the table is not edited, a double-click asks to edit it; while it is edited, a double-click edits the
		///          cell.</remarks>
		protected override void OnCellDoubleClick(DataGridViewCellEventArgs e)
		{
			base.OnCellDoubleClick(e);
			if((e.RowIndex < 0) || (e.ColumnIndex < 0)) return;

			if(_Changes is null)
			{
				_EditRequested?.Invoke(this, EventArgs.Empty);
			}
			else if(!IsCurrentCellInEditMode) { BeginEdit(true); }
		}


		/// <inheritdoc/>
		/// <remarks>While the table is not edited, F2 asks to edit it. Shift+F2 shows the value of the current cell in a dialog (see
		///          <see cref="SqlResultView.EditValueSelected"/>).</remarks>
		protected override bool ProcessDataGridViewKey(KeyEventArgs e)
		{
			if((!IsCurrentCellInEditMode) && (e.KeyData == (Keys.Shift | Keys.F2)))
			{
				_EditValue();
				return true;
			}
			if((!IsCurrentCellInEditMode) && (_Changes is null) && (e.KeyData == Keys.F2))
			{
				_EditRequested?.Invoke(this, EventArgs.Empty);
				return true;
			}
			if((!IsCurrentCellInEditMode) && (_Changes is null) && _Zoom._IsReset(e.KeyData))
			{
				_ZoomRequested?.Invoke(this, 1f);
				return true;
			}
			if((!IsCurrentCellInEditMode) && (_Changes is null) && (e.KeyData is Keys.Delete or Keys.Back))
			{
				_EditAttempted?.Invoke(this, EventArgs.Empty);
				return true;
			}
			return base.ProcessDataGridViewKey(e);
		}


		/// <inheritdoc/>
		/// <remarks>With Ctrl, the mouse wheel raises <see cref="_ZoomRequested"/> instead of scrolling.</remarks>
		protected override void OnMouseWheel(MouseEventArgs e)
		{
			if(_Zoom._HandleWheel(e, _ZoomFactor) is float zoom)
			{
				_ZoomRequested?.Invoke(this, zoom);
				return;
			}
			base.OnMouseWheel(e);
		}


		/// <inheritdoc/>
		/// <remarks>All rows have the height of the row template, which follows the zoom factor.</remarks>
		protected override void OnRowHeightInfoNeeded(DataGridViewRowHeightInfoNeededEventArgs e)
		{
			base.OnRowHeightInfoNeeded(e);
			e.Height = Math.Max(e.MinimumHeight, RowTemplate.Height);
		}


		/// <inheritdoc/>
		/// <remarks>Typing a character while the table is not edited raises <see cref="_EditAttempted"/>.</remarks>
		protected override void OnKeyPress(KeyPressEventArgs e)
		{
			base.OnKeyPress(e);
			if(e.Handled || (_Changes is not null) || IsCurrentCellInEditMode || char.IsControl(e.KeyChar)) return;

			e.Handled = true;
			_EditAttempted?.Invoke(this, EventArgs.Empty);
		}


		/// <inheritdoc/>
		/// <remarks>While the table is edited, these keys come before the shortcuts of the window: Ctrl+0 sets the selected cells to
		///          NULL, Ctrl+S asks to apply the changes (also while a cell is edited); Insert adds a row and Delete marks the rows
		///          of the selected cells as deleted (not while a cell is edited).</remarks>
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if(_Changes is not null)
			{
				switch(keyData)
				{
					case Keys.Control | Keys.D0:
					case Keys.Control | Keys.NumPad0:
						_SetNull();
						return true;
					case Keys.Control | Keys.S:
						if(_StopCellEdit(true)) { _ApplyRequested?.Invoke(this, EventArgs.Empty); }
						return true;
					case Keys.Insert:
						if(IsCurrentCellInEditMode) break;
						_AddRow();
						return true;
					case Keys.Delete:
						if(IsCurrentCellInEditMode) break;
						_DeleteRows();
						return true;
				}
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}


		/// <inheritdoc/>
		/// <remarks>A left click raises <see cref="_ColumnHeaderClicked"/>.</remarks>
		protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
		{
			base.OnColumnHeaderMouseClick(e);
			if((e.Button == MouseButtons.Left) && (e.ColumnIndex >= 0) && (e.ColumnIndex < _Table.Columns.Count))
			{
				_ColumnHeaderClicked?.Invoke(this, new SqlColumnEventArgs(_Table, _Table.Columns[e.ColumnIndex]));
			}
		}


		/// <inheritdoc/>
		/// <remarks>A right click on a cell that is not selected makes it the current cell, on a row header while the table is
		///          edited it selects the row; the context menu then applies to them.</remarks>
		protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
		{
			base.OnCellMouseDown(e);
			if((e.Button != MouseButtons.Right) || (e.RowIndex < 0) || (e.RowIndex >= RowCount)) return;

			if(e.ColumnIndex >= 0)
			{
				if(!Rows[e.RowIndex].Cells[e.ColumnIndex].Selected) { _SetCurrentCell(e.RowIndex, e.ColumnIndex); }
			}
			else if((_Changes is not null) && (!Rows[e.RowIndex].Selected))
			{
				int column = ((CurrentCellAddress.X >= 0) ? CurrentCellAddress.X : (Columns.GetFirstColumn(DataGridViewElementStates.Visible)?.Index ?? -1));
				if(!_SetCurrentCell(e.RowIndex, column)) return;
				ClearSelection();
				Rows[e.RowIndex].Selected = true;
			}
		}


		/// <inheritdoc/>
		protected override void Dispose(bool disposing)
		{
			if(disposing)
			{
				try
				{
					if(IsHandleCreated) { _Tip.Hide(this); }
				}
				catch(Exception) {}
				_Tip.Dispose();
				_Cancel.Cancel();
				_Cancel.Dispose();
				_Table.Changed -= _Table_Changed;
				if(_Changes is not null) { _Changes.Changed -= _Changes_Changed; }
				_StrikeFont?.Dispose();
				_StrikeFont = null;
				_ZoomFont?.Dispose();
				_ZoomFont = null;
			}
			base.Dispose(disposing);
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IEditable                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public event EventHandler? EditStateChanged;


		/// <inheritdoc/>
		/// <remarks>While a cell is edited, the commands work on its text. While the table is edited, Delete marks the selected rows as
		///          deleted if row headers are selected, otherwise it clears the selected cells that can be changed; Cut copies and
		///          clears; Paste converts the text to values of the columns. Copy and the selection commands work as in every grid.
		///          Undo and Redo are not available.</remarks>
		public bool CanExecute(EditCommand command)
		{
			if(_GetEditingAdapter() is (Control control, IEditAdapter adapter)) { return adapter.CanExecute(control, command); }

			switch(command)
			{
				case EditCommand.DELETE:
					return (_HasRowSelection ? _GetDeletableRows().Any() : _GetClearableCells().Any());
				case EditCommand.CUT:
					return ((!_HasRowSelection) && _GetClearableCells().Any());
				case EditCommand.PASTE:
					return ((_Changes is not null) && (!_SuspendedValue) && (_Owner.Language is not null) && _GetPasteStart(out _, out _) && _ClipboardHasText());
				case EditCommand.UNDO:
				case EditCommand.REDO:
					return false;
			}
			return _GridAdapter.CanExecute(this, command);
		}


		/// <inheritdoc/>
		public void Execute(EditCommand command)
		{
			if(_GetEditingAdapter() is (Control control, IEditAdapter adapter))
			{
				adapter.Execute(control, command);
				return;
			}
			if(!CanExecute(command)) return;

			switch(command)
			{
				case EditCommand.DELETE:
					if(_HasRowSelection) { _DeleteRows(); } else { _ClearCells(); }
					return;
				case EditCommand.CUT:
					_GridAdapter.Execute(this, EditCommand.COPY);
					_ClearCells();
					return;
				case EditCommand.PASTE:
					_Paste(Clipboard.GetText());
					return;
			}
			_GridAdapter.Execute(this, command);
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// event handlers                                                                                               //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Handles the Changed event of the changes.</summary>
		/// <param name="sender">Sender.</param>
		/// <param name="e">Event arguments.</param>
		/// <remarks>The event is raised on any thread while the changes are applied.</remarks>
		private void _Changes_Changed(object? sender, EventArgs e)
		{
			_InvokeUpdateRows();
		}


		/// <summary>Handles the Changed event of the table.</summary>
		/// <param name="sender">Sender.</param>
		/// <param name="e">Event arguments.</param>
		/// <remarks>The event is raised on any thread while changes are applied.</remarks>
		private void _Table_Changed(object? sender, EventArgs e)
		{
			_InvokeUpdateRows();
		}
	}
}
