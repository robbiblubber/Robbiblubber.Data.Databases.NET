namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;
using System.Text;

using Microsoft.Extensions.AI;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;
using Robbiblubber.Util.LanguageModels;



/// <summary>This control is the chat of Joey in a SQL window.</summary>
/// <remarks><para>The panel has a tool bar (Explain, Improve, Complete, Plan, New Chat, Notes, Sent Context and the model), the
///          messages, a bar that asks before the structure of the database is sent, and the input. Enter sends the question,
///          Shift+Enter starts a new line; while an answer is received, the button stops it.</para>
///          <para>The chat and the notes are kept per connection (<see cref="_ConnectionStore"/>); another connection of the
///          window shows its own chat. Each question is sent with the instructions (<see cref="_Prompts._GetInstructions"/>) and
///          a context: the current statement, the structure of the tables it uses (only as <see cref="_AiOptions.SchemaAccess"/>
///          allows) and fitting sections of the help.</para>
///          <para>Code blocks of answers can be copied, inserted, put in place of the current statement, opened in a new tab
///          or executed in the current script tab after a confirmation (<see cref="_CodeAction"/>). Joey never executes
///          anything itself.</para>
///          <para>When a run of the window fails, a notice offers to ask Joey about the error; after the user has explained
///          statements, it offers to analyze the plan. "Plan" determines the execution plan of the statement at the cursor on a
///          connection of its own (without executing the statement) and asks Joey about it.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ChatPanel: UserControl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Key of the chat when the window is not connected.</summary>
	private const string _OFFLINE_KEY = "offline";

	/// <summary>Maximum length of the earlier messages sent with a question.</summary>
	private const int _MAX_HISTORY_LENGTH = 60000;

	/// <summary>Maximum number of earlier messages sent with a question.</summary>
	private const int _MAX_HISTORY_MESSAGES = 40;

	/// <summary>Maximum number of chats in the menu "Chats"; the others are in the window that manages them.</summary>
	private const int _MAX_MENU_CHATS = 15;

	/// <summary>Number of messages shown at first and added by "Show earlier messages".</summary>
	private const int _PAGE_MESSAGES = 20;

	/// <summary>Maximum length of an error message in a notice.</summary>
	private const int _MAX_NOTICE_LENGTH = 300;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared state.</summary>
	private readonly _AiState _State;

	/// <summary>Window.</summary>
	private readonly IPlugInWindow _Window;

	/// <summary>Tool bar.</summary>
	private readonly _ClickThroughToolStrip _Tools = new() { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top, CanOverflow = true };

	/// <summary>Button "Explain".</summary>
	private readonly ToolStripButton _ButtonExplain = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "Improve".</summary>
	private readonly ToolStripButton _ButtonImprove = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "Complete".</summary>
	private readonly ToolStripButton _ButtonComplete = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "Plan".</summary>
	private readonly ToolStripButton _ButtonPlan = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "New Chat".</summary>
	private readonly ToolStripButton _ButtonNew = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Menu "Chats": the chats of the connection, "Remember", "Manage".</summary>
	private readonly ToolStripDropDownButton _ButtonChats = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "Notes".</summary>
	private readonly ToolStripButton _ButtonNotes = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Button "Sent Context".</summary>
	private readonly ToolStripButton _ButtonContext = new() { DisplayStyle = ToolStripItemDisplayStyle.Text };

	/// <summary>Model.</summary>
	private readonly ToolStripLabel _LabelModel = new() { Alignment = ToolStripItemAlignment.Right };

	/// <summary>Messages; they are hidden until the panel is shown for the first time.</summary>
	private readonly _Transcript _Transcript = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
													   Padding = new Padding(8), Visible = false };

	/// <summary>Notice "Loading…" shown until the messages are shown.</summary>
	private readonly Label _LabelLoading = new() { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };

	/// <summary>Bar that asks before the structure is sent.</summary>
	private readonly TableLayoutPanel _AskBar = new() { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 1, RowCount = 2, Padding = new Padding(8, 6, 8, 6),
														Visible = false };

	/// <summary>Question of the bar.</summary>
	private readonly Label _LabelAsk = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Button "Send Once".</summary>
	private readonly Button _ButtonAskOnce = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Button "Always for This Connection".</summary>
	private readonly Button _ButtonAskAlways = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Button "Don't Send".</summary>
	private readonly Button _ButtonAskNo = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Input.</summary>
	private readonly TextBox _TextInput = new() { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Dock = DockStyle.Fill,
												  Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Button "Send" or "Stop".</summary>
	private readonly Button _ButtonSend = new() { Size = new Size(84, 27), UseVisualStyleBackColor = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, Margin = new Padding(0) };

	/// <summary>Timer that shows an answer while it is received.</summary>
	private readonly System.Windows.Forms.Timer _RenderTimer = new() { Interval = 120 };

	/// <summary>Timer that checks for a statement at the cursor after the editor has changed.</summary>
	private readonly System.Windows.Forms.Timer _StatementTimer = new() { Interval = 200 };

	/// <summary>Chat client, NULL until a question is sent or after the settings have been changed.</summary>
	private IChatClient? _Client = null;

	/// <summary>Model of the client.</summary>
	private ModelConfiguration? _Model = null;

	/// <summary>Determines if the model has been prepared (<see cref="ModelConfiguration.PrepareAsync"/>).</summary>
	private bool _Prepared = false;

	/// <summary>Key of the chat shown.</summary>
	private string _Key = _OFFLINE_KEY;

	/// <summary>Data of the connection.</summary>
	private _ConnectionData _Data = new();

	/// <summary>Number of the chat shown; it changes when another chat is shown.</summary>
	private int _Generation = 0;

	/// <summary>Running answer, NULL if none.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Answer of the question of the bar, NULL if the bar is not shown.</summary>
	private TaskCompletionSource<bool>? _Asking = null;

	/// <summary>View of the answer being received, NULL if none.</summary>
	private _MessageView? _Receiving = null;

	/// <summary>Determines if the answer being received has changed since it has been shown.</summary>
	private bool _Dirty = false;

	/// <summary>Statement of the last action: its position in the editor and its text.</summary>
	private (int Start, int Length, string Text)? _Target = null;

	/// <summary>What has been sent with the last question: instructions and message.</summary>
	private string? _LastSent = null;

	/// <summary>Position of the first message shown in the chat.</summary>
	private int _ShownFrom = 0;

	/// <summary>Link "Show earlier messages", NULL if all messages are shown.</summary>
	private LinkLabel? _LinkEarlier = null;

	/// <summary>Determines if the new zoom factor is about to be applied.</summary>
	private bool _ZoomPending = false;

	/// <summary>Determines if an execution plan is being determined.</summary>
	private bool _Explaining = false;

	/// <summary>Determines if the current script tab has a statement at the cursor or a selection; TRUE until it is known.</summary>
	private bool _HasStatement = true;

	/// <summary>Notice about the last run, NULL if none is shown.</summary>
	private _MessageView? _RunNotice = null;

	/// <summary>Determines if the messages are shown; until then, only the chat is loaded and "Loading…" is shown.</summary>
	private bool _Built = false;

	/// <summary>Determines if the model of the client has refused the tools; then they are not offered again.</summary>
	private bool _NoTools = false;

	/// <summary>Determines if the user has allowed the queries of Joey for the chat shown; it is not saved.</summary>
	private bool _QueriesAllowed = false;

	/// <summary>Determines if the user has allowed rows of results to be sent for the chat shown; it is not saved.</summary>
	private bool _ResultsAllowed = false;

	/// <summary>What the button "Always…" of the bar allows, NULL if the bar does not ask or has no such button.</summary>
	private Action? _AllowAlways = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="window">Window.</param>
	internal _ChatPanel(_AiState state, IPlugInWindow window): base()
	{
		_State = state;
		_Window = window;

		_ButtonExplain.Text = "dbai:chat.explain".LookUp("Explain");
		_ButtonExplain.ToolTipText = "dbai:chat.explaintip".LookUp("Explain the statement at the cursor");
		_ButtonImprove.Text = "dbai:chat.improve".LookUp("Improve");
		_ButtonImprove.ToolTipText = "dbai:chat.improvetip".LookUp("Suggest an improved version of the statement at the cursor");
		_ButtonComplete.Text = "dbai:chat.complete".LookUp("Complete");
		_ButtonComplete.ToolTipText = "dbai:chat.completetip".LookUp("Complete the statement at the cursor");
		_ButtonPlan.Text = "dbai:chat.plan".LookUp("Plan");
		_ButtonPlan.ToolTipText = "dbai:chat.plantip".LookUp("Analyze the execution plan of the statement at the cursor");
		_ButtonNew.Text = "dbai:chat.new".LookUp("New Chat");
		_ButtonNew.ToolTipText = "dbai:chat.newtip".LookUp("Start a new chat; this chat is kept under Chats");
		_ButtonChats.Text = "dbai:chat.chats".LookUp("Chats");
		_ButtonChats.ToolTipText = "dbai:chat.chatstip".LookUp("Switch to another chat, let Joey remember this chat, manage chats and memory");
		_ButtonNotes.Text = "dbai:chat.notes".LookUp("Notes…");
		_ButtonNotes.ToolTipText = "dbai:chat.notestip".LookUp("Notes about this connection that Joey uses in every chat");
		_ButtonContext.Text = "dbai:chat.context".LookUp("Sent…");
		_ButtonContext.ToolTipText = "dbai:chat.contexttip".LookUp("Show what has been sent with the last question");
		_Tools.Items.AddRange([_ButtonExplain, _ButtonImprove, _ButtonComplete, _ButtonPlan, new ToolStripSeparator(), _ButtonNew, _ButtonChats, _ButtonNotes, _ButtonContext, _LabelModel]);

		_ButtonAskOnce.Text = "dbai:ask.once".LookUp("&Send Once");
		_ButtonAskAlways.Text = "dbai:ask.always".LookUp("&Always for This Connection");
		_ButtonAskNo.Text = "dbai:ask.no".LookUp("&Don't Send");
		FlowLayoutPanel askButtons = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0) };
		askButtons.Controls.AddRange([_ButtonAskOnce, _ButtonAskAlways, _ButtonAskNo]);
		_AskBar.Controls.Add(_LabelAsk, 0, 0);
		_AskBar.Controls.Add(askButtons, 0, 1);

		_ButtonSend.Text = "dbai:chat.send".LookUp("Send");
		_TextInput.PlaceholderText = "dbai:chat.placeholder".LookUp("Ask Joey… (Enter sends, Shift+Enter starts a new line)");
		TableLayoutPanel input = new() { Dock = DockStyle.Bottom, ColumnCount = 2, RowCount = 1, Height = 72, Padding = new Padding(8, 6, 8, 8) };
		input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		input.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		input.Controls.Add(_TextInput, 0, 0);
		input.Controls.Add(_ButtonSend, 1, 0);

		_LabelLoading.Text = "dbai:chat.loading".LookUp("Loading…");
		Controls.Add(_Transcript);
		Controls.Add(_LabelLoading);
		Controls.Add(_AskBar);
		Controls.Add(input);
		Controls.Add(_Tools);

		_ButtonExplain.Click += (s, e) => _RunAction(_ChatAction.EXPLAIN, _Window.CreateContext());
		_ButtonImprove.Click += (s, e) => _RunAction(_ChatAction.IMPROVE, _Window.CreateContext());
		_ButtonComplete.Click += (s, e) => _RunAction(_ChatAction.COMPLETE, _Window.CreateContext());
		_ButtonPlan.Click += (s, e) => _ = _AnalyzePlanAsync(_Window.CreateContext());
		_ButtonNew.Click += _ButtonNew_Click;
		_ButtonChats.DropDownOpening += _ButtonChats_DropDownOpening;
		_FillChatsMenu();
		_ButtonNotes.Click += _ButtonNotes_Click;
		_ButtonContext.Click += _ButtonContext_Click;
		_ButtonAskOnce.Click += (s, e) => _Answer(true, false);
		_ButtonAskAlways.Click += (s, e) => _Answer(true, true);
		_ButtonAskNo.Click += (s, e) => _Answer(false, false);
		_ButtonSend.Click += _ButtonSend_Click;
		_TextInput.KeyDown += _TextInput_KeyDown;
		_Transcript.ClientSizeChanged += (s, e) => _FitViews();
		_RenderTimer.Tick += _RenderTimer_Tick;
		_StatementTimer.Tick += _StatementTimer_Tick;

		_Window.ConnectionChanged += _Window_ConnectionChanged;
		_Window.RunCompleted += _Window_RunCompleted;
		_Window.Closed += _Window_Closed;
		_Window.ScriptTabChanged += _Window_EditorChanged;
		_Window.EditorChanged += _Window_EditorChanged;
		_State._SettingsChanged += _State_SettingsChanged;
		_State._ZoomChanged += _State_ZoomChanged;
		_Transcript._Zoom += (s, n) => _State._SetZoom(_State._Zoom + (n * 0.1F));

		_ShowModel();
		_LoadChat();
		_UpdateControls();
		_StatementTimer.Start();
		ThemeManager.Apply(this);
		_ApplyZoom();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the zoom factor of the messages.</summary>
	internal float _Zoom
	{
		get { return _State._Zoom; }
	}


	/// <summary>Gets if an answer is being received.</summary>
	internal bool _IsRunning
	{
		get { return (_Running is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks Joey a question, for example of the client command <c>/ai</c> (<see cref="_AiCommand"/>).</summary>
	/// <param name="question">Question.</param>
	/// <returns>Returns TRUE if the question has been asked, FALSE if Joey is still answering.</returns>
	internal bool _Ask(string question)
	{
		if(_IsRunning || _Explaining) { return false; }

		_Target = null;
		_SendAsync(question, false).Forget();
		return true;
	}


	/// <summary>Asks Joey about a table or view of the explorer: describe it, write example queries or documentation.</summary>
	/// <param name="action">Action.</param>
	/// <param name="item">Table or view.</param>
	internal void _RunCatalogAction(_CatalogAction action, ICatalogItem item)
	{
		if(_IsRunning || _Explaining) return;

		_Target = null;
		_SendAsync(_Prompts._GetCatalogText(action, item.QualifiedName, SqlCatalogCache.IsView(item)), false, true, item,
					   ((action == _CatalogAction.DOCUMENT) ? item.QualifiedName : null)).Forget();
	}


	/// <summary>Asks Joey to explain a result table; its rows are sent only as <see cref="_AiOptions.SendResults"/> and the
	///          user allow it, otherwise the statement and the columns.</summary>
	/// <param name="table">Result table.</param>
	/// <returns>Returns a task that completes when the question has been sent; the answer arrives later.</returns>
	internal async Task _ExplainResultAsync(SqlTable table)
	{
		if(_IsRunning || _Explaining || (_Asking is not null)) return;

		string? rows = null;
		if(_State._Options.SendResults && (table.Rows.Count > 0))
		{
			(string text, int count) = _ChatTools._FormatTable(table);
			bool allowed = _ResultsAllowed;
			if(!allowed)
			{
				try
				{
					allowed = await _AskAsync("dbai:ask.result".LookUp("May Joey send $COUNT rows of this result to the model?", ("COUNT", count.ToString())),
											  "dbai:ask.sendrows".LookUp("&Send"), ("dbai:ask.rowschat".LookUp("Allow for This &Chat"), () => _ResultsAllowed = true),
											  "dbai:ask.norows".LookUp("Send &without Rows"), CancellationToken.None);
				}
				catch(OperationCanceledException) { return; }
			}
			if(allowed) { rows = text; }
		}

		_Target = null;
		_SendAsync(_Prompts._GetResultText(table, rows), false).Forget();
	}


	/// <summary>Asks Joey about the statement at the cursor of the editor: explain, improve or complete it.</summary>
	/// <param name="action">Action.</param>
	/// <param name="context">Context.</param>
	internal void _RunAction(_ChatAction action, IPlugInContext context)
	{
		if(_IsRunning || _Explaining) return;

		IPlugInEditor? editor = context.Editor;
		if(editor is null)
		{
			_AddNotice("dbai:error.noeditor".LookUp("There is no script tab."));
			return;
		}

		string sql = _GetStatement(editor, out int offset);
		if(string.IsNullOrWhiteSpace(sql))
		{
			_AddNotice("dbai:error.nostatement".LookUp("There is no statement at the cursor."));
			return;
		}

		_Target = (offset, sql.Length, sql);
		_SendAsync(_Prompts._GetActionText(action, sql), false).Forget();
	}


	/// <summary>Asks Joey about an entry of the run log: explain or improve its statement, explain its error or analyze its
	///          plan.</summary>
	/// <param name="action">Action.</param>
	/// <param name="entry">Entry.</param>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the question has been sent or a notice says why not.</returns>
	/// <remarks>"Replace Statement" works on the statement of the entry if the editor contains it once. A statement without a plan
	///          is explained first, as by <see cref="_AnalyzePlanAsync(IPlugInContext)"/>.</remarks>
	internal Task _RunLogActionAsync(_LogAction action, PlugInLogEntry entry, IPlugInContext context)
	{
		if(_IsRunning || _Explaining) { return Task.CompletedTask; }

		string sql = entry.Statement.Text;
		(int Start, int Length, string Text)? target = ((context.Editor is null) ? null : _RunRecord._FindStatement(context.Editor.Text, sql));
		switch(action)
		{
			case _LogAction.ERROR:
				_ExplainError(new _RunRecord(_RunRecord._GetErrors(entry.Results), []), context);
				return Task.CompletedTask;
			case _LogAction.PLAN:
				List<_RunRecord._Plan> plans = _RunRecord._GetPlans(entry.Results);
				if(plans.Count == 0) { return _AnalyzePlanAsync(context, sql, target); }

				_AskPlan(new _RunRecord([], plans), context);
				return Task.CompletedTask;
			default:
				_Target = target;
				_SendAsync(_Prompts._GetActionText(((action == _LogAction.IMPROVE) ? _ChatAction.IMPROVE : _ChatAction.EXPLAIN), sql), false).Forget();
				return Task.CompletedTask;
		}
	}


	/// <summary>Asks Joey about the errors of a run.</summary>
	/// <param name="run">Run, NULL if there is none; then a notice says so.</param>
	/// <param name="context">Context.</param>
	/// <remarks>"Replace Statement" puts the corrected statement in place of the failed one, if the editor contains it once.</remarks>
	internal void _ExplainError(_RunRecord? run, IPlugInContext context)
	{
		if(_IsRunning || _Explaining) return;
		if((run is null) || (!run._HasErrors))
		{
			_AddNotice("dbai:error.noerror".LookUp("There is no error to explain."));
			return;
		}

		_RemoveRunNotice();
		string? statement = run._Errors.Select(m => m._Statement).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
		_Target = (((statement is null) || (context.Editor is null)) ? null : _RunRecord._FindStatement(context.Editor.Text, statement));
		_SendAsync(_Prompts._GetErrorText(run._Errors), false).Forget();
	}


	/// <summary>Determines the execution plan of the statement at the cursor and asks Joey to analyze it.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the question has been sent or a notice says why not.</returns>
	/// <remarks>The statement is explained on a connection of its own, as rqoon explains statements: it is not executed. If
	///          explaining fails, the notice offers to ask Joey about the error.</remarks>
	internal Task _AnalyzePlanAsync(IPlugInContext context)
	{
		if(_IsRunning || _Explaining) { return Task.CompletedTask; }

		IPlugInEditor? editor = context.Editor;
		if(editor is null)
		{
			_AddNotice("dbai:error.noeditor".LookUp("There is no script tab."));
			return Task.CompletedTask;
		}

		string sql = _GetStatement(editor, out int offset);
		if(string.IsNullOrWhiteSpace(sql))
		{
			_AddNotice("dbai:error.nostatement".LookUp("There is no statement at the cursor."));
			return Task.CompletedTask;
		}
		return _AnalyzePlanAsync(context, sql, (offset, sql.Length, sql));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if an editor has a statement to work on: a selection or a statement at the cursor.</summary>
	/// <param name="editor">Editor, NULL if there is no script tab.</param>
	/// <returns>Returns TRUE if there is a statement, otherwise returns FALSE.</returns>
	internal static bool _HasStatementAt(IPlugInEditor? editor)
	{
		return ((editor is not null) && (!string.IsNullOrWhiteSpace(_GetStatement(editor, out _))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement to work on: the selection, otherwise the statement at the cursor (the one Ctrl+Enter
	///          executes).</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="start">Returns the position of the statement in the text of the editor.</param>
	/// <returns>Returns the statement as it is in the editor, empty if there is none.</returns>
	private static string _GetStatement(IPlugInEditor editor, out int start)
	{
		if(editor.SelectionLength > 0)
		{
			start = editor.SelectionStart;
			return editor.SelectedText;
		}

		string text = editor.Text;
		if((editor.CurrentStatement is SqlStatement statement) && (statement.Start >= 0) && ((statement.Start + statement.Length) <= text.Length))
		{
			start = statement.Start;
			return text.Substring(statement.Start, statement.Length);
		}

		start = editor.SelectionStart;
		return string.Empty;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines the execution plan of a statement and asks Joey to analyze it.</summary>
	/// <param name="context">Context.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="target">Position of the statement in the editor for "Replace Statement", NULL if not known.</param>
	/// <returns>Returns a task that completes when the question has been sent or a notice says why not.</returns>
	private async Task _AnalyzePlanAsync(IPlugInContext context, string sql, (int Start, int Length, string Text)? target)
	{
		if(_IsRunning || _Explaining) return;
		if(!context.IsConnected)
		{
			_AddNotice("dbai:error.notconnected".LookUp("The window is not connected."));
			return;
		}

		_RemoveRunNotice();
		int generation = _Generation;
		_Explaining = true;
		_UpdateControls();
		_MessageView notice = _AddView(new _MessageView("dbai:plan.running".LookUp("Determining the execution plan…")));
		_ScrollToEnd();

		List<SqlResult> results = [];
		string? failure = null;
		try
		{
			await foreach(SqlResult i in context.ExecuteAsync(sql, PlugInConnection.SEPARATE, new SqlExecutionOptions { Explain = true }))
			{
				if(i is SqlPlan or SqlError) { results.Add(i); }
			}
		}
		catch(Exception ex) { failure = ex.Message; }
		finally
		{
			_Explaining = false;
			if(!notice.IsDisposed)
			{
				_Transcript.Controls.Remove(notice);
				notice.Dispose();
			}
		}
		if(IsDisposed) return;

		_UpdateControls();
		if(generation != _Generation) return;

		List<_RunRecord._Error> errors = _RunRecord._GetErrors(results);
		List<_RunRecord._Plan> plans = _RunRecord._GetPlans(results);
		if(failure is not null)
		{
			_AddNotice("dbai:plan.failed".LookUp("The execution plan could not be determined: $MESSAGE", ("MESSAGE", failure)));
		}
		else if(errors.Count > 0)
		{
			_ShowRunNotice(new _RunRecord(errors, []));
		}
		else if(plans.Count == 0)
		{
			_AddNotice("dbai:plan.none".LookUp("There is no execution plan for this statement."));
		}
		else
		{
			_Target = target;
			_SendAsync(_Prompts._GetPlanText(plans), false, true).Forget();
		}
	}


	/// <summary>Checks if the current script tab has a statement at the cursor and enables the buttons for it.</summary>
	/// <remarks>If the window cannot tell, the buttons stay enabled; the actions show a notice if there is no statement.</remarks>
	private void _CheckStatement()
	{
		bool has;
		try
		{
			has = (_Window.IsClosed || _HasStatementAt(_Window.CreateContext().Editor));
		}
		catch(Exception) { has = true; }

		if(has == _HasStatement) return;
		_HasStatement = has;
		_UpdateControls();
	}


	/// <summary>Calls an action on the thread of the control.</summary>
	/// <param name="action">Action.</param>
	private void _Invoke(Action action)
	{
		if(IsDisposed) return;
		if(InvokeRequired)
		{
			try
			{
				BeginInvoke(action);
			}
			catch(InvalidOperationException) {}
		}
		else { action(); }
	}


	/// <summary>Gives the messages the font of the zoom factor.</summary>
	/// <remarks>The views arrange their blocks once after the font has changed, not after every block.</remarks>
	private void _ApplyZoom()
	{
		float zoom = _State._Zoom;
		Font font = ((zoom == 1F) ? Font : new Font(Font.FontFamily, (Font.Size * zoom), Font.Style));
		if(_Transcript.Font.Equals(font)) return;

		_MessageView[] views = _Transcript.Controls.OfType<_MessageView>().ToArray();
		_Transcript.SuspendLayout();
		try
		{
			foreach(_MessageView i in views) { i._BeginUpdate(); }
			if(zoom == 1F)
			{
				_Transcript.ResetFont();
			}
			else { _Transcript.Font = font; }
			foreach(_MessageView i in views) { i._EndUpdate(); }
		}
		finally { _Transcript.ResumeLayout(true); }
		_FitViews();
	}


	/// <summary>Shows the model in the tool bar without asking for a password.</summary>
	private void _ShowModel()
	{
		string text;
		if(!_State._Options.Enabled)
		{
			text = "dbai:model.disabled".LookUp("AI support is disabled");
		}
		else if(_Model is not null)
		{
			text = _AiState._Describe(_Model);
		}
		else
		{
			try
			{
				ModelConfigurationFile file = _State._GetModelFile(_State._Options.UseSharedSettings);
				string? password = _State._GetPassword(file);
				if(file.IsPasswordProtected && (password is null))
				{
					text = "dbai:model.protected".LookUp("Model settings protected by a password");
				}
				else
				{
					ModelConfiguration model = (file.IsPasswordProtected ? file.Read(password!) : file.Read());
					text = (model.GetStatus(true).IsConfigured ? _AiState._Describe(model) : "dbai:model.none".LookUp("No model configured"));
				}
			}
			catch(Exception) { text = "dbai:model.unreadable".LookUp("Model settings cannot be read"); }
		}
		_LabelModel.Text = text;
		_LabelModel.ToolTipText = "dbai:model.tip".LookUp("Questions are sent to this model.");
	}


	/// <summary>Enables the controls as the state allows.</summary>
	private void _UpdateControls()
	{
		bool running = (_IsRunning || _Explaining);
		_ButtonExplain.Enabled = _ButtonImprove.Enabled = _ButtonComplete.Enabled = ((!running) && _HasStatement);
		_ButtonPlan.Enabled = ((!running) && _HasStatement && _Window.IsConnected);
		_ButtonNew.Enabled = (_Data._Messages.Count > 0);
		_ButtonChats.Enabled = (!running);
		_ButtonNotes.Enabled = (_Key != _OFFLINE_KEY);
		_ButtonContext.Enabled = (_LastSent is not null);
		_ButtonSend.Text = (_IsRunning ? "dbai:chat.stop".LookUp("Stop") : "dbai:chat.send".LookUp("Send"));
	}


	/// <summary>Loads the chat of the current connection and shows it, if the messages are shown already.</summary>
	private void _LoadChat()
	{
		_Key = _GetKey();
		_Data = _State._Store._Load(_Key);
		_ShowCurrentChat();
	}


	/// <summary>Shows the current chat of the data, if the messages are shown already; what has been allowed for the chat shown
	///          before is reset.</summary>
	private void _ShowCurrentChat()
	{
		_Generation++;
		_Target = null;
		_LastSent = null;
		_QueriesAllowed = false;
		_ResultsAllowed = false;

		if(_Built) { _ShowChat(); }
		_UpdateControls();
	}


	/// <summary>Shows another chat of the connection; an answer being received is stopped.</summary>
	/// <param name="chat">Chat.</param>
	private void _SelectChat(_Chat chat)
	{
		if(chat == _Data._Current) return;

		_Running?.Cancel();
		_Asking?.TrySetCanceled();
		_Data._Select(chat);
		_SaveChat();
		_ShowCurrentChat();
	}


	/// <summary>Fills the menu "Chats": the most recent chats (the current one checked), "Remember This Chat" and "Manage".</summary>
	private void _FillChatsMenu()
	{
		foreach(ToolStripItem i in _ButtonChats.DropDownItems.Cast<ToolStripItem>().ToList()) { i.Dispose(); }
		_ButtonChats.DropDownItems.Clear();

		foreach(_Chat i in _Data._Chats.Where(m => (m._Messages.Count > 0) || (m == _Data._Current)).OrderByDescending(m => m._Changed).Take(_MAX_MENU_CHATS))
		{
			_Chat chat = i;
			ToolStripMenuItem item = new(chat._DisplayTitle.Replace("&", "&&")) { Checked = (chat == _Data._Current) };
			item.Click += (s, e) => _SelectChat(chat);
			_ButtonChats.DropDownItems.Add(item);
		}
		_ButtonChats.DropDownItems.Add(new ToolStripSeparator());

		ToolStripMenuItem remember = new("dbai:chat.remember".LookUp("&Remember This Chat…")) { Enabled = ((_Data._Messages.Count > 0) && (!_IsRunning)) };
		remember.Click += (s, e) => _ = _RememberAsync(_Data._Messages.ToList());
		_ButtonChats.DropDownItems.Add(remember);

		ToolStripMenuItem manage = new("dbai:chat.manage".LookUp("&Manage Chats and Memory…"));
		manage.Click += (s, e) => _ManageChats(false);
		_ButtonChats.DropDownItems.Add(manage);

		ToolStripMenuItem sources = new("dbai:chat.sources".LookUp("&Sources…"));
		sources.Click += (s, e) => _ManageChats(true);
		_ButtonChats.DropDownItems.Add(sources);
		ThemeManager.Apply(_ButtonChats.DropDown, ThemeManager.GetTheme(this));
	}


	/// <summary>Shows the window that manages the chats, the memory and the sources; the chat chosen there is shown.</summary>
	/// <param name="sources">Determines if the tab of the sources is shown first.</param>
	private void _ManageChats(bool sources)
	{
		_Chat current = _Data._Current;
		using _ChatManagerWindow window = new(_Data, (_Window.ConnectionName ?? "dbai:chats.offline".LookUp("No Connection")))
		{
			_Picker = (chat, token) => _PickMemoryAsync(chat, chat._Messages.ToList(), null, token),
			_ReviewPoints = _State._Options.ReviewMemory
		};
		if(sources) { window._SelectSources(); }
		window.ShowDialog(FindForm());

		if(window._Changed) { _SaveChat(); }
		if((window._OpenChat is _Chat chat) && _Data._Chats.Contains(chat)) { _SelectChat(chat); }
		else if(_Data._Current != current)
		{
			_Running?.Cancel();
			_Asking?.TrySetCanceled();
			_ShowCurrentChat();
		}
		else { _UpdateControls(); }
	}


	/// <summary>Lets Joey pick what to remember from messages of a chat: the points remembered from the chat so far are sent
	///          along and replaced by the answer, the points of other chats are sent so that they are not repeated.</summary>
	/// <param name="chat">Chat.</param>
	/// <param name="messages">Messages.</param>
	/// <param name="status">Shows the progress of preparing a local model, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the points, NULL if there is no model; then a notice says why.</returns>
	private async Task<List<string>?> _PickMemoryAsync(_Chat chat, IReadOnlyList<_ChatEntry> messages, Action<string>? status, CancellationToken cancellationToken)
	{
		if(!_EnsureClient()) { return null; }

		IChatClient client = _Client!;
		ModelConfiguration model = _Model!;
		if(model.UseOllama && (!_Prepared))
		{
			await model.PrepareAsync(m => _Invoke(() => status?.Invoke(m)), _AiState._LookUp, cancellationToken);
			_Prepared = true;
		}
		List<string> current = _Data._GetMemory(chat).Select(m => m._Text).ToList();
		List<string> other = _Data._Memory.Where(m => m._ChatId != chat._Id).Select(m => m._Text).ToList();
		ChatResponse response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, _Prompts._GetMemoryRequest(messages, current, other))],
															   new ChatOptions { Instructions = _Prompts._MEMORY_INSTRUCTIONS }, cancellationToken);
		return _Prompts._ParseMemory(response.Text);
	}


	/// <summary>Lets Joey pick what to remember from messages of the current chat; the user reviews the points, which replace
	///          those remembered from the chat so far.</summary>
	/// <param name="messages">Messages.</param>
	/// <returns>Returns a task that completes when the points have been added, or nothing is added.</returns>
	private async Task _RememberAsync(IReadOnlyList<_ChatEntry> messages)
	{
		if(_IsRunning || (messages.Count == 0)) return;
		_Build();

		int generation = _Generation;
		_Chat chat = _Data._Current;
		using CancellationTokenSource running = new();
		_Running = running;
		_UpdateControls();

		_MessageView notice = _AddView(new _MessageView("dbai:memory.picking".LookUp("Joey is picking what to remember…")));
		_ScrollToEnd();
		List<string>? points;
		try
		{
			points = await _PickMemoryAsync(chat, messages, m => notice._Status = m, running.Token);
		}
		catch(OperationCanceledException) { return; }
		catch(Exception ex)
		{
			if(generation == _Generation) { _AddNotice("dbai:memory.failed".LookUp("Joey could not pick what to remember: $MESSAGE", ("MESSAGE", ex.Message))); }
			return;
		}
		finally
		{
			if(_Running == running) { _Running = null; }
			_Transcript.Controls.Remove(notice);
			notice.Dispose();
			_UpdateControls();
		}
		if((points is null) || (generation != _Generation) || IsDisposed) return;

		if(points.Count == 0)
		{
			_AddNotice("dbai:memory.nothing".LookUp("Joey has found nothing worth remembering here."));
			return;
		}
		int before = _Data._GetMemory(chat).Count;
		List<string>? accepted = (_State._Options.ReviewMemory ? _ChatManagerWindow._Review(FindForm(), points, (before > 0)) : points);
		if(accepted is null) return;

		int count = _Data._SetMemory(chat, accepted);
		if((before == 0) && (count == 0)) return;

		_SaveChat();
		_AddNotice(_ChatManagerWindow._GetRememberedText(before, count));
	}


	/// <summary>Shows the messages for the first time: "Loading…" is replaced by the chat, which shows up when it is built. The
	///          views are created only now, so that they get their width at once.</summary>
	private void _Build()
	{
		if(_Built || IsDisposed) return;
		_Built = true;

		bool suspended = _Redraw._Suspend(this);
		try
		{
			_LabelLoading.Visible = false;
			_Transcript.Visible = true;
			PerformLayout();
			_ShowChat();
		}
		finally
		{
			if(suspended) { _Redraw._Resume(this); }
		}
	}


	/// <summary>Shows the messages of the chat loaded; they show up when they are built.</summary>
	private void _ShowChat()
	{
		bool suspended = _Redraw._Suspend(_Transcript);
		try
		{
			_Transcript.SuspendLayout();
			try
			{
				_ClearViews();
				if(_Data._Messages.Count == 0) { _AddWelcome(); }

				_ShownFrom = Math.Max(0, (_Data._Messages.Count - _PAGE_MESSAGES));
				if(_ShownFrom > 0)
				{
					_LinkEarlier = new LinkLabel { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Height = (Font.Height + 12), Margin = new Padding(0),
												   Width = _GetViewWidth() };
					_LinkEarlier.LinkClicked += (s, e) => _ShowEarlier();
					_UpdateEarlier();
					_Transcript.Controls.Add(_LinkEarlier);
				}
				for(int i = _ShownFrom; i < _Data._Messages.Count; i++) { _AddView(new _MessageView(_Data._Messages[i], _Window.Language)); }
			}
			finally { _Transcript.ResumeLayout(true); }
			_ScrollToEnd();
		}
		finally
		{
			if(suspended) { _Redraw._Resume(_Transcript); }
		}
	}


	/// <summary>Gets the key of the chat of the connection of the window.</summary>
	/// <returns>Returns the key, <see cref="_OFFLINE_KEY"/> if the window has no connection.</returns>
	/// <remarks>The key does not depend on the state of the connection, so that the chat stays when the connection is opened,
	///          closed or lost.</remarks>
	private string _GetKey()
	{
		return (_Window.ConnectionKey ?? _OFFLINE_KEY);
	}


	/// <summary>Shows the text of the link "Show earlier messages".</summary>
	private void _UpdateEarlier()
	{
		if(_LinkEarlier is null) return;
		_LinkEarlier.Text = "dbai:chat.earlier".LookUp("Show earlier messages ($COUNT more)", ("COUNT", _ShownFrom.ToString()));
	}


	/// <summary>Shows earlier messages above the ones shown; the messages shown stay where they are.</summary>
	private void _ShowEarlier()
	{
		if((_LinkEarlier is null) || (_ShownFrom == 0)) return;

		int start = Math.Max(0, (_ShownFrom - _PAGE_MESSAGES));
		int height = _Transcript.DisplayRectangle.Height;
		int scroll = -_Transcript.AutoScrollPosition.Y;

		_Transcript.SuspendLayout();
		try
		{
			int index = 1;
			for(int i = start; i < _ShownFrom; i++)
			{
				_MessageView view = _AddView(new _MessageView(_Data._Messages[i], _Window.Language));
				_Transcript.Controls.SetChildIndex(view, index++);
			}
			_ShownFrom = start;

			if(_ShownFrom == 0)
			{
				_Transcript.Controls.Remove(_LinkEarlier);
				_LinkEarlier.Dispose();
				_LinkEarlier = null;
			}
			else { _UpdateEarlier(); }
		}
		finally { _Transcript.ResumeLayout(true); }

		_Transcript.PerformLayout();
		_Transcript.AutoScrollPosition = new Point(0, (scroll + (_Transcript.DisplayRectangle.Height - height)));
		foreach(_MessageView i in _Transcript.Controls.OfType<_MessageView>()) { i.Invalidate(); }
	}


	/// <summary>Saves the chat of the current connection.</summary>
	private void _SaveChat()
	{
		_State._Store._Save(_Key, _Data);
	}


	/// <summary>Removes all messages and notices.</summary>
	private void _ClearViews()
	{
		_LinkEarlier = null;
		_RunNotice = null;
		Control[] views = _Transcript.Controls.Cast<Control>().ToArray();
		_Transcript.Controls.Clear();
		foreach(Control i in views) { i.Dispose(); }
	}


	/// <summary>Adds the welcome notice of an empty chat.</summary>
	private void _AddWelcome()
	{
		string text = "dbai:chat.welcome".LookUp("Ask Joey about SQL, your database or rqoon. Explain, Improve and Complete work on the statement at the cursor of the editor.");
		if(!_Window.IsConnected) { text += "\n\n" + "dbai:chat.offline".LookUp("The window is not connected, so Joey does not know your database."); }
		_AddView(new _MessageView(text));
	}


	/// <summary>Adds a notice.</summary>
	/// <param name="text">Text.</param>
	private void _AddNotice(string text)
	{
		_AddView(new _MessageView(text));
		_ScrollToEnd();
	}


	/// <summary>Shows a notice about a run with a link that asks Joey about its errors or its plans; it replaces the notice
	///          about the run before.</summary>
	/// <param name="run">Run.</param>
	private void _ShowRunNotice(_RunRecord run)
	{
		_RemoveRunNotice();

		string text;
		string link;
		if(run._HasErrors)
		{
			string message = run._Errors[0]._Message.Trim();
			if(message.Length > _MAX_NOTICE_LENGTH) { message = message[.._MAX_NOTICE_LENGTH] + "…"; }
			if(run._Errors.Count > 1)
			{
				text = "dbai:run.errors".LookUp("Several statements have failed. The first error: $MESSAGE", ("MESSAGE", message));
				link = "dbai:run.askerrors".LookUp("Ask Joey about these errors");
			}
			else
			{
				text = "dbai:run.error".LookUp("The statement has failed: $MESSAGE", ("MESSAGE", message));
				link = "dbai:run.askerror".LookUp("Ask Joey about this error");
			}
		}
		else
		{
			text = ((run._Plans.Count > 1) ? "dbai:run.plans".LookUp("The execution plans have been determined.") : "dbai:run.plan".LookUp("The execution plan has been determined."));
			link = "dbai:run.askplan".LookUp("Ask Joey to analyze the plan");
		}

		_MessageView view = new(text) { _Link = link };
		view._LinkClicked += (s, e) => BeginInvoke(() =>
		{
			if(run._HasErrors)
			{
				_ExplainError(run, _Window.CreateContext());
			}
			else { _AskPlan(run, _Window.CreateContext()); }
		});
		_RunNotice = _AddView(view);
		_ScrollToEnd();
	}


	/// <summary>Removes the notice about the last run.</summary>
	private void _RemoveRunNotice()
	{
		if(_RunNotice is null) return;

		_Transcript.Controls.Remove(_RunNotice);
		_RunNotice.Dispose();
		_RunNotice = null;
	}


	/// <summary>Asks Joey to analyze the plans of a run that the user has explained.</summary>
	/// <param name="run">Run.</param>
	/// <param name="context">Context.</param>
	private void _AskPlan(_RunRecord run, IPlugInContext context)
	{
		if(_IsRunning || _Explaining || (!run._HasPlans)) return;

		_RemoveRunNotice();
		_Target = (((run._Plans.Count == 1) && (context.Editor is not null)) ? _RunRecord._FindStatement(context.Editor.Text, run._Plans[0]._Statement) : null);
		_SendAsync(_Prompts._GetPlanText(run._Plans), false, true).Forget();
	}


	/// <summary>Adds a view to the messages.</summary>
	/// <param name="view">View.</param>
	/// <returns>Returns the view.</returns>
	private _MessageView _AddView(_MessageView view)
	{
		_Build();
		view.Width = _GetViewWidth();
		view._ActionClicked += _View_ActionClicked;
		view._HeightChanged += _View_HeightChanged;
		_Transcript.Controls.Add(view);
		return view;
	}


	/// <summary>Gets the width of the views.</summary>
	/// <returns>Returns the width.</returns>
	private int _GetViewWidth()
	{
		return Math.Max(100, (_Transcript.ClientSize.Width - _Transcript.Padding.Horizontal - 2));
	}


	/// <summary>Gives all views the width of the messages.</summary>
	private void _FitViews()
	{
		int width = _GetViewWidth();
		_Transcript.SuspendLayout();
		foreach(Control i in _Transcript.Controls)
		{
			if(i.Width != width) { i.Width = width; }
		}
		_Transcript.ResumeLayout(true);
	}


	/// <summary>Scrolls to the last message.</summary>
	private void _ScrollToEnd()
	{
		if(_Transcript.Controls.Count == 0) return;

		_Transcript.PerformLayout();
		_Transcript.AutoScrollPosition = new Point(0, _Transcript.DisplayRectangle.Height);
	}


	/// <summary>Gets if the messages are scrolled to the end.</summary>
	/// <returns>Returns TRUE if the end is shown, otherwise returns FALSE.</returns>
	private bool _IsAtEnd()
	{
		VScrollProperties v = _Transcript.VerticalScroll;
		return ((!v.Visible) || ((v.Value + v.LargeChange) >= (v.Maximum - 24)));
	}


	/// <summary>Creates the chat client if there is none.</summary>
	/// <returns>Returns TRUE if there is a client, FALSE if it cannot be created; then a notice says why.</returns>
	private bool _EnsureClient()
	{
		if(_Client is not null) { return true; }

		try
		{
			_Client = _State._CreateChatClient((FindForm() ?? (_Window.Owner as Form))!, out ModelConfiguration model);
			_Model = model;
			_Prepared = false;
			_ShowModel();
			return true;
		}
		catch(Exception ex)
		{
			_AddNotice(ex.Message);
			return false;
		}
	}


	/// <summary>Disposes the chat client; the next question creates a new one.</summary>
	private void _ResetClient()
	{
		_Client?.Dispose();
		_Client = null;
		_Model = null;
		_Prepared = false;
		_NoTools = false;
	}


	/// <summary>Asks if the structure of the database may be sent, as the options and the choices of the user allow.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the structure may be sent, otherwise returns FALSE.</returns>
	private async Task<bool> _AllowSchemaAsync(CancellationToken cancellationToken)
	{
		switch(_State._Options.SchemaAccess)
		{
			case _SchemaAccess.NEVER: return false;
			case _SchemaAccess.ALWAYS: return true;
		}
		if(_Data._SchemaAllowed) { return true; }

		return await _AskAsync("dbai:ask.schema".LookUp("May Joey send the structure of the tables (names, columns, keys) to the model? No data is sent with it."),
							   "dbai:ask.once".LookUp("&Send Once"), ("dbai:ask.always".LookUp("&Always for This Connection"), () =>
							   {
								   _Data._SchemaAllowed = true;
								   _SaveChat();
							   }), "dbai:ask.no".LookUp("&Don't Send"), cancellationToken);
	}


	/// <summary>Creates the tools for a question, as the options allow.</summary>
	/// <param name="schema">Structure of the database; it may be sent.</param>
	/// <param name="context">Context of the question.</param>
	/// <returns>Returns the tools, NULL if they are not used.</returns>
	private _ChatTools? _CreateTools(_SchemaContext? schema, IPlugInContext context)
	{
		if((!_State._Options.UseTools) || _NoTools) { return null; }

		_SourceFiles? sources = ((_Data._Sources.Count > 0) ? new _SourceFiles(_Data._Sources) : null);
		if((schema is null) && (sources is null)) { return null; }

		bool queries = ((schema is not null) && _State._Options.AllowQueries && context.HasScriptTab);
		return new _ChatTools(schema, (queries ? _QueryAsync : null))
		{
			_Status = m => _Invoke(() => { if(_Receiving is not null) { _Receiving._Status = m; } }),
			_Sources = sources,
			_AllowSources = _AllowSourcesAsync
		};
	}


	/// <summary>Asks if Joey may read the sources, unless they may always be read; it can be called on any thread.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the sources may be read, otherwise returns FALSE.</returns>
	/// <remarks>The tools ask once per question (<see cref="_ChatTools._AllowSources"/>).</remarks>
	private Task<bool> _AllowSourcesAsync(CancellationToken cancellationToken)
	{
		return _OnUiAsync(async () =>
		{
			if(_Data._SourcesAllowed) { return true; }

			return await _AskAsync("dbai:ask.sources".LookUp("May Joey read the sources of this connection? The names and the content of the files he reads are sent to the model."),
								   "dbai:ask.readonce".LookUp("&Read for This Question"), ("dbai:ask.always".LookUp("&Always for This Connection"), () =>
								   {
									   _Data._SourcesAllowed = true;
									   _SaveChat();
								   }), "dbai:ask.noread".LookUp("&Don't Read"), cancellationToken);
		});
	}


	/// <summary>Gets if an error means that the model does not support tools.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if the error is about tools, otherwise returns FALSE.</returns>
	private static bool _IsToolError(Exception exception)
	{
		return _Documenter._IsToolError(exception);
	}


	/// <summary>Gets what is sent with a question, for "Sent…".</summary>
	/// <param name="instructions">Instructions.</param>
	/// <param name="question">Question.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetSent(string instructions, _ChatEntry question)
	{
		return "dbai:sent.instructions".LookUp("Instructions:") + "\n\n" + instructions + "\n\n" + "dbai:sent.message".LookUp("Message:") + "\n\n" + question._SentText;
	}


	/// <summary>Asks a question in the bar above the input.</summary>
	/// <param name="question">Question.</param>
	/// <param name="yes">Text of the button that allows once.</param>
	/// <param name="always">Text and action of the button that allows from now on, NULL for none.</param>
	/// <param name="no">Text of the button that refuses.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the user has allowed it, otherwise returns FALSE.</returns>
	private async Task<bool> _AskAsync(string question, string yes, (string Text, Action Allow)? always, string no, CancellationToken cancellationToken)
	{
		_Asking = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		_AllowAlways = always?.Allow;
		_LabelAsk.Text = question;
		_LabelAsk.MaximumSize = new Size(Math.Max(200, (Width - 24)), 0);
		_ButtonAskOnce.Text = yes;
		_ButtonAskNo.Text = no;
		_ButtonAskAlways.Text = (always?.Text ?? string.Empty);
		_ButtonAskAlways.Visible = (always is not null);
		_AskBar.Visible = true;
		_ButtonAskOnce.Focus();
		try
		{
			using CancellationTokenRegistration registration = cancellationToken.Register(() => _Asking?.TrySetCanceled());
			return await _Asking.Task;
		}
		finally
		{
			_Asking = null;
			_AllowAlways = null;
			_AskBar.Visible = false;
		}
	}


	/// <summary>Shows a query that the model would like to run, asks the user and runs it on a separate connection
	///          (<see cref="_ChatTools._QueryHandler"/>); it can be called on any thread.</summary>
	/// <param name="sql">Query; it has been checked.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result for the model, NULL if the user has refused the query.</returns>
	/// <remarks>The query is shown in a notice before the answer, which also tells what has become of it. The notice is not
	///          saved with the chat. After "Allow for This Chat", the queries of the chat shown run without asking.</remarks>
	private Task<string?> _QueryAsync(string sql, CancellationToken cancellationToken)
	{
		return _OnUiAsync(async () =>
		{
			_MessageView notice = new("dbai:query.notice".LookUp("Joey would like to run this query:") + "\n\n```sql\n" + sql + "\n```", _Window.Language);
			_AddView(notice);
			if(_Receiving is not null)
			{
				_Transcript.Controls.SetChildIndex(notice, _Transcript.Controls.GetChildIndex(_Receiving));
				_Transcript.PerformLayout();
				_Transcript.Invalidate(true);
			}
			_ScrollToEnd();

			string rows = _ChatTools._MAX_ROWS.ToString();
			if((!_QueriesAllowed) &&
			   (!await _AskAsync("dbai:ask.query".LookUp("May Joey run this query on a separate connection? Up to $COUNT rows of its result are sent to the model.", ("COUNT", rows)),
								 "dbai:ask.run".LookUp("&Run"), ("dbai:ask.runchat".LookUp("Allow for This &Chat"), () => _QueriesAllowed = true),
								 "dbai:ask.norun".LookUp("&Don't Run"), cancellationToken)))
			{
				notice._Status = "dbai:query.refused".LookUp("Not run.");
				return null;
			}

			notice._Status = "dbai:query.running".LookUp("Running…");
			try
			{
				await using ISqlRowReader reader = await _Window.CreateContext().OpenReaderAsync(sql, PlugInConnection.SEPARATE, cancellationToken);
				(string text, int count) = await _ChatTools._FormatAsync(reader, cancellationToken);
				notice._Status = ((count == 1) ? "dbai:query.doneone".LookUp("Run: 1 row has been sent to the model.")
											   : "dbai:query.done".LookUp("Run: $COUNT rows have been sent to the model.", ("COUNT", count.ToString())));
				return text;
			}
			catch(OperationCanceledException)
			{
				notice._Status = "dbai:chat.stopped".LookUp("Stopped.");
				throw;
			}
			catch(Exception ex)
			{
				notice._Status = "dbai:query.failed".LookUp("The query has failed: $MESSAGE", ("MESSAGE", ex.Message));
				return "Error: " + ex.Message;
			}
		});
	}


	/// <summary>Calls a function on the thread of the control.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="function">Function.</param>
	/// <returns>Returns the result of the function.</returns>
	private Task<T> _OnUiAsync<T>(Func<Task<T>> function)
	{
		if(!InvokeRequired) { return function(); }

		TaskCompletionSource<T> rval = new(TaskCreationOptions.RunContinuationsAsynchronously);
		try
		{
			BeginInvoke(async () =>
			{
				try
				{
					rval.TrySetResult(await function());
				}
				catch(OperationCanceledException) { rval.TrySetCanceled(); }
				catch(Exception ex) { rval.TrySetException(ex); }
			});
		}
		catch(InvalidOperationException ex) { rval.TrySetException(ex); }
		return rval.Task;
	}


	/// <summary>Answers the question of the bar.</summary>
	/// <param name="allow">Determines if it is allowed.</param>
	/// <param name="always">Determines if it is allowed from now on (<see cref="_AllowAlways"/>).</param>
	private void _Answer(bool allow, bool always)
	{
		if(always) { _AllowAlways?.Invoke(); }
		_Asking?.TrySetResult(allow);
		_TextInput.Focus();
	}


	/// <summary>Gets the earlier messages sent with a question.</summary>
	/// <param name="question">Question.</param>
	/// <returns>Returns the messages, ending with the question.</returns>
	private List<ChatMessage> _GetMessages(_ChatEntry question)
	{
		List<ChatMessage> rval = [];
		int length = question._SentText.Length;
		foreach(_ChatEntry i in Enumerable.Reverse(_History._GetOpen(_Data._Messages, question)))
		{
			length += i._SentText.Length;
			if((length > _MAX_HISTORY_LENGTH) || (rval.Count >= _MAX_HISTORY_MESSAGES)) { break; }
			rval.Insert(0, new ChatMessage((i._IsUser ? ChatRole.User : ChatRole.Assistant), i._SentText));
		}
		while((rval.Count > 0) && (rval[0].Role != ChatRole.User)) { rval.RemoveAt(0); }
		rval.Add(new ChatMessage(ChatRole.User, question._SentText));
		return rval;
	}


	/// <summary>Summarizes the oldest messages that are still sent when the messages get too long for
	///          <see cref="_MAX_HISTORY_LENGTH"/> or <see cref="_MAX_HISTORY_MESSAGES"/>.</summary>
	/// <param name="client">Chat client.</param>
	/// <param name="question">Question being asked.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the messages have been summarized or summarizing has failed.</returns>
	/// <remarks>So much is summarized that the rest takes about half of the limits; then it takes a while until the next summary.
	///          The summary takes the place of the messages, which are still shown. If summarizing fails, the oldest messages
	///          are left out as before.</remarks>
	private async Task _SummarizeAsync(IChatClient client, _ChatEntry question, CancellationToken cancellationToken)
	{
		List<_ChatEntry> open = _History._GetOpen(_Data._Messages, question);
		int reserve = (question._Text.Length + _Prompts._MAX_STATEMENT_LENGTH);
		if(_History._GetStart(open, Math.Max(0, (_MAX_HISTORY_LENGTH - reserve)), (_MAX_HISTORY_MESSAGES - 1)) == 0) return;

		int start = _History._GetStart(open, (_MAX_HISTORY_LENGTH / 2), (_MAX_HISTORY_MESSAGES / 2));
		if(start == 0) return;
		List<_ChatEntry> old = open.Take(start).ToList();

		_MessageView notice = _AddView(new _MessageView("dbai:chat.summarizing".LookUp("Joey is summarizing the earlier conversation…")));
		_ScrollToEnd();
		try
		{
			ChatResponse response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, _Prompts._GetSummaryText(_Data._Summary, old))],
																   new ChatOptions { Instructions = _Prompts._SUMMARY_INSTRUCTIONS }, cancellationToken);
			string summary = response.Text.Trim();
			if(summary.Length == 0) return;

			_Data._Summary = summary;
			foreach(_ChatEntry i in old) { i._Summarized = true; }
			_SaveChat();
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) {}
		finally
		{
			_Transcript.Controls.Remove(notice);
			notice.Dispose();
		}
	}


	/// <summary>Sends a question and shows the answer while it is received.</summary>
	/// <param name="text">Question.</param>
	/// <param name="withStatement">Determines if the current statement of the editor is sent as context; actions have it in the
	///                             question.</param>
	/// <param name="withIndexes">Determines if the indexes of the tables are sent with the structure, for execution plans.</param>
	/// <param name="item">Table or view whose structure is sent in any case (as far as the structure may be sent), NULL for
	///                    none.</param>
	/// <param name="document">Qualified name of the table or view if the answer is its documentation, otherwise NULL.</param>
	/// <returns>Returns a task that completes when the answer has been received, stopped or has failed.</returns>
	private async Task _SendAsync(string text, bool withStatement, bool withIndexes = false, ICatalogItem? item = null, string? document = null)
	{
		text = text.Trim();
		if(_IsRunning || (text.Length == 0)) return;
		_Build();
		if(!_EnsureClient()) return;

		IChatClient client = _Client!;
		ModelConfiguration model = _Model!;
		int generation = _Generation;
		IPlugInContext context = _Window.CreateContext();
		using CancellationTokenSource running = new();
		_Running = running;
		CancellationToken token = running.Token;

		if((_Data._Messages.Count == 0) && (_Transcript.Controls.Count > 0)) { _ClearViews(); }
		_ChatEntry question = new(_ChatEntry._USER, text);
		_Data._Messages.Add(question);
		_Data._Touch();
		_AddView(new _MessageView(question, context.Language));
		_ChatEntry answer = new(_ChatEntry._ASSISTANT, string.Empty) { _Document = (document ?? string.Empty) };
		_MessageView? view = null;
		_UpdateControls();
		_ScrollToEnd();

		string? failure = null;
		string? status = null;
		_ChatTools? tools = null;
		try
		{
			if(model.UseOllama && (!_Prepared))
			{
				_MessageView notice = _AddView(new _MessageView("dbai:chat.preparing".LookUp("Connecting to the model…")));
				_ScrollToEnd();
				try
				{
					await model.PrepareAsync(m => _Invoke(() => notice._Status = m), _AiState._LookUp, token);
					_Prepared = true;
				}
				finally
				{
					_Transcript.Controls.Remove(notice);
					notice.Dispose();
				}
			}

			await _SummarizeAsync(client, question, token);

			string? schema = null;
			bool structure = false;
			_SchemaContext? schemaContext = null;
			if(context.IsConnected && (context.Catalog is not null) && (context.Language is not null) && (await _AllowSchemaAsync(token)))
			{
				schemaContext = new(context.Catalog, context.Language);
				string statement = ((context.Editor is null) ? string.Empty : _GetStatement(context.Editor, out _));
				IReadOnlyList<ICatalogItem> items = await schemaContext._FindAsync([text, statement], token);
				if((item is not null) && (!items.Contains(item))) { items = [item, .. items]; }
				schema = await schemaContext._DescribeAsync(items, withIndexes, token);
				structure = true;
			}
			tools = _CreateTools(schemaContext, context);

			string[] languages = [ Locale.Current?.Key ?? string.Empty, (Locale.Current?.Key ?? string.Empty).Split('-')[0], "en" ];
			string? help = await Task.Run(() => _State._Help._Find(text, languages), token);
			string? current = ((withStatement && (context.Editor is not null)) ? _GetStatement(context.Editor, out _) : null);
			question._Context = _Prompts._GetContext(current, schema, help, _History._GetOpen(_Data._Messages, question));

			string sources = (((tools is not null) && tools._HasSources) ? tools._Sources!._Describe() : string.Empty);
			string instructions = _Prompts._AddSummary(_Prompts._AddMemory(_Prompts._AddSources(_Prompts._GetInstructions(context.ProviderName, context.ServerVersion,
																															context.Language?.Key, _Data._Notes, structure,
																															(tools?._HasSchema ?? false), (tools?._CanQuery ?? false)),
																								sources), _Data._GetMemoryText()), _Data._Summary);
			List<ChatMessage> messages = _GetMessages(question);
			_LastSent = _GetSent(instructions, question);
			_UpdateControls();

			_Data._Messages.Add(answer);
			view = _AddView(new _MessageView(answer, context.Language) { _Complete = false });
			view._Status = "dbai:chat.thinking".LookUp("Joey is thinking…");
			_Receiving = view;
			_RenderTimer.Start();
			_ScrollToEnd();

			StringBuilder received = new();
			while(true)
			{
				try
				{
					await foreach(ChatResponseUpdate i in client.GetStreamingResponseAsync(messages, new ChatOptions { Instructions = instructions, Tools = tools?._Create() }, token))
					{
						string part = i.Text;
						if(part.Length == 0) { continue; }

						received.Append(part);
						answer._Text = received.ToString();
						_Dirty = true;
					}
					break;
				}
				catch(Exception ex) when ((tools is not null) && (received.Length == 0) && (tools._Log.Length == 0) && (!token.IsCancellationRequested) && _IsToolError(ex))
				{
					_NoTools = true;
					tools.Dispose();
					tools = null;
					instructions = _Prompts._AddSummary(_Prompts._AddMemory(_Prompts._GetInstructions(context.ProviderName, context.ServerVersion, context.Language?.Key,
																												_Data._Notes, structure), _Data._GetMemoryText()), _Data._Summary);
					_LastSent = _GetSent(instructions, question);
				}
			}
			if(received.Length == 0) { failure = "dbai:error.empty".LookUp("The model has not answered."); }
		}
		catch(OperationCanceledException) when (token.IsCancellationRequested)
		{
			status = "dbai:chat.stopped".LookUp("Stopped.");
		}
		catch(Exception ex) { failure = "dbai:error.failed".LookUp("Joey could not answer: $MESSAGE", ("MESSAGE", ex.Message)); }
		finally
		{
			_RenderTimer.Stop();
			_Receiving = null;
			_Running = null;
			if(tools is not null)
			{
				if((tools._Log.Length > 0) && (generation == _Generation) && (_LastSent is not null))
				{
					_LastSent += "\n\n" + "dbai:sent.tools".LookUp("Tool calls:") + "\n\n" + tools._Log.TrimEnd();
				}
				tools.Dispose();
			}
		}

		if(IsDisposed) return;
		if(generation != _Generation)
		{
			_UpdateControls();
			return;
		}

		bool end = _IsAtEnd();
		if(answer._Text.Length == 0)
		{
			_Data._Messages.Remove(answer);
			if(view is not null)
			{
				_Transcript.Controls.Remove(view);
				view.Dispose();
			}
			if(status is not null) { _AddNotice(status); }
		}
		else if(view is not null)
		{
			view._Complete = true;
			view._Render();
			view._Status = (failure ?? status);
			failure = null;
		}
		if(failure is not null) { _AddNotice(failure); }

		_SaveChat();
		_UpdateControls();
		if(end) { _ScrollToEnd(); }
	}


	/// <summary>Saves a message as a Markdown file, after asking for the file.</summary>
	/// <param name="text">Text of the message.</param>
	/// <param name="document">Qualified name of the table or view that the message documents, empty if none.</param>
	private void _SaveMessage(string text, string document)
	{
		using SaveFileDialog dialog = new()
		{
			Title = "dbai:message.savetitle".LookUp("Save as Markdown"),
			Filter = "dbai:message.savefilter".LookUp("Markdown files (*.md)|*.md|All files (*.*)|*.*"),
			DefaultExt = "md",
			AddExtension = true,
			OverwritePrompt = true,
			FileName = _Prompts._GetFileName((document.Length > 0) ? document : "joey")
		};
		if(dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

		File.WriteAllText(dialog.FileName, _Prompts._ToFileText(text));
	}


	/// <summary>Gets the messages Joey picks from when a message is to be remembered: the message, and the question before an
	///          answer.</summary>
	/// <param name="sender">View.</param>
	/// <returns>Returns the messages, empty if the message is not found.</returns>
	private List<_ChatEntry> _GetRememberMessages(object? sender)
	{
		if((sender as _MessageView)?._Entry is not _ChatEntry entry) { return []; }

		int index = _Data._Messages.IndexOf(entry);
		if(index < 0) { return []; }
		if((!entry._IsUser) && (index > 0) && _Data._Messages[index - 1]._IsUser) { return [_Data._Messages[index - 1], entry]; }
		return [entry];
	}


	/// <summary>Gets the position of the message of a view in the chat.</summary>
	/// <param name="sender">View.</param>
	/// <returns>Returns the index, 0 if the message is not found.</returns>
	private int _IndexOf(object? sender)
	{
		if((sender as _MessageView)?._Entry is not _ChatEntry entry) { return 0; }
		for(int i = 0; i < _Data._Messages.Count; i++)
		{
			if(ReferenceEquals(_Data._Messages[i], entry)) { return i; }
		}
		return 0;
	}


	/// <summary>Puts code in place of the current statement: the statement of the last action if it has not been changed,
	///          otherwise the statement at the cursor; without a statement the code is inserted.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="code">Code.</param>
	private void _ReplaceStatement(IPlugInEditor editor, string code)
	{
		string text = editor.Text;
		int start;
		int length;
		if((_Target is (int s, int l, string t)) && ((s + l) <= text.Length) && (string.CompareOrdinal(text, s, t, 0, l) == 0))
		{
			start = s;
			length = l;
		}
		else
		{
			string current = _GetStatement(editor, out int offset);
			if(string.IsNullOrWhiteSpace(current))
			{
				editor.Insert(code);
				return;
			}
			start = offset;
			length = current.Length;
		}

		editor.Replace(start, length, code);
		editor.Select(start, code.Length);
		_Target = (start, code.Length, code);
	}


	/// <summary>Executes code in the current script tab after a confirmation.</summary>
	/// <param name="context">Context.</param>
	/// <param name="code">Code.</param>
	/// <returns>Returns a task that completes when the code has been executed or not.</returns>
	private async Task _RunCodeAsync(IPlugInContext context, string code)
	{
		if(!context.HasScriptTab)
		{
			_AddNotice("dbai:error.noeditor".LookUp("There is no script tab."));
			return;
		}

		IReadOnlyList<SqlStatement> statements = (context.Language?.Split(code) ?? []);
		bool changes = ((statements.Count == 0) || statements.Any(m => m.Kind != SqlStatementKind.QUERY));
		string question = (changes ? "dbai:run.changes".LookUp("This SQL can change data or the structure of the database. Execute it in the current script tab?")
								   : "dbai:run.query".LookUp("Execute this query in the current script tab?"));
		if(ThemedMessageBox.Show(FindForm(), question, "dbai:run.caption".LookUp("Execute SQL from Joey"), MessageBoxButtons.YesNo,
								 (changes ? MessageBoxIcon.Warning : MessageBoxIcon.Question)) != DialogResult.Yes) return;

		try
		{
			await context.RunInScriptTabAsync(code);
		}
		catch(Exception ex) { context.ShowError(ex.Message); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] UserControl                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Ctrl+0 resets the zoom of the messages, Ctrl+Plus and Ctrl+Minus zoom in and out.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		switch(keyData)
		{
			case Keys.Control | Keys.D0:
			case Keys.Control | Keys.NumPad0:
				_State._SetZoom(1F);
				return true;
			case Keys.Control | Keys.Oemplus:
			case Keys.Control | Keys.Add:
				_State._SetZoom(_State._Zoom + 0.1F);
				return true;
			case Keys.Control | Keys.OemMinus:
			case Keys.Control | Keys.Subtract:
				_State._SetZoom(_State._Zoom - 0.1F);
				return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <inheritdoc/>
	/// <remarks>The messages are shown when the panel has been placed, so that the tab or window shows "Loading…" first.</remarks>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		if(!_Built) { BeginInvoke(() => _Build()); }
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Window.ConnectionChanged -= _Window_ConnectionChanged;
			_Window.RunCompleted -= _Window_RunCompleted;
			_Window.Closed -= _Window_Closed;
			_Window.ScriptTabChanged -= _Window_EditorChanged;
			_Window.EditorChanged -= _Window_EditorChanged;
			_State._SettingsChanged -= _State_SettingsChanged;
			_State._ZoomChanged -= _State_ZoomChanged;
			_Asking?.TrySetCanceled();
			_Running?.Cancel();
			_RenderTimer.Dispose();
			_StatementTimer.Dispose();
			_ResetClient();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the chat of the new connection; if only the state of the connection has changed, the chat stays as it is.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_ConnectionChanged(object? sender, EventArgs e)
	{
		_Invoke(() =>
		{
			if(_GetKey() == _Key)
			{
				if((_Data._Messages.Count == 0) && (!_IsRunning) && (!_Explaining)) { _LoadChat(); }
				_UpdateControls();
				return;
			}

			_Running?.Cancel();
			_Asking?.TrySetCanceled();
			_LoadChat();
			_UpdateControls();
		});
	}


	/// <summary>Shows a notice after a run that has failed or has explained statements, while the panel is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_RunCompleted(object? sender, PlugInRunEventArgs e)
	{
		_Invoke(() =>
		{
			_RemoveRunNotice();
			if((!_State._Options.Enabled) || _IsRunning || _Explaining || (!_Window.IsPanelVisible(_AiState._PANEL_KEY))) return;

			_RunRecord run = _RunRecord._Create(e);
			if(run._HasErrors || run._HasPlans) { _ShowRunNotice(run); }
		});
	}


	/// <summary>Stops an answer when the window is closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_Closed(object? sender, EventArgs e)
	{
		_Invoke(() =>
		{
			_Running?.Cancel();
			_Asking?.TrySetCanceled();
		});
	}


	/// <summary>Creates a new client for the next question after the settings have been changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _State_SettingsChanged(object? sender, EventArgs e)
	{
		_Invoke(() =>
		{
			if(!_IsRunning) { _ResetClient(); }
			_ShowModel();
		});
	}


	/// <summary>Takes the new zoom factor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Several turns of the mouse wheel in a row are applied at once.</remarks>
	private void _State_ZoomChanged(object? sender, EventArgs e)
	{
		if(_ZoomPending || IsDisposed || (!IsHandleCreated))
		{
			if(!IsHandleCreated) { _ApplyZoom(); }
			return;
		}

		_ZoomPending = true;
		BeginInvoke(() =>
		{
			_ZoomPending = false;
			if(!IsDisposed) { _ApplyZoom(); }
		});
	}


	/// <summary>Checks for a statement at the cursor a moment after the editor or the script tab has changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Window_EditorChanged(object? sender, EventArgs e)
	{
		_Invoke(() =>
		{
			_StatementTimer.Stop();
			_StatementTimer.Start();
		});
	}


	/// <summary>Checks for a statement at the cursor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _StatementTimer_Tick(object? sender, EventArgs e)
	{
		_StatementTimer.Stop();
		_CheckStatement();
	}


	/// <summary>Shows the answer being received.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _RenderTimer_Tick(object? sender, EventArgs e)
	{
		if((!_Dirty) || (_Receiving is null)) return;

		_Dirty = false;
		bool end = _IsAtEnd();
		_Receiving._Status = null;
		_Receiving._Render();
		if(end) { _ScrollToEnd(); }
	}


	/// <summary>Sends the question, or stops the answer being received.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonSend_Click(object? sender, EventArgs e)
	{
		if(_IsRunning)
		{
			_Running?.Cancel();
			return;
		}

		string text = _TextInput.Text;
		if(string.IsNullOrWhiteSpace(text)) return;

		_TextInput.Clear();
		_Target = null;
		_SendAsync(text, true).Forget();
	}


	/// <summary>Sends the question on Enter; Shift+Enter starts a new line.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextInput_KeyDown(object? sender, KeyEventArgs e)
	{
		if((e.KeyCode != Keys.Enter) || e.Shift || e.Control || e.Alt) return;

		e.Handled = true;
		e.SuppressKeyPress = true;
		if(!_IsRunning) { _ButtonSend_Click(sender, EventArgs.Empty); }
	}


	/// <summary>Starts a new chat.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonNew_Click(object? sender, EventArgs e)
	{
		_Running?.Cancel();
		_Asking?.TrySetCanceled();
		_Data._NewChat();
		_SaveChat();
		_ShowCurrentChat();
		_TextInput.Focus();
	}


	/// <summary>Handles the DropDownOpening event of the menu "Chats": it is filled with the current chats.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonChats_DropDownOpening(object? sender, EventArgs e)
	{
		_FillChatsMenu();
	}


	/// <summary>Edits the notes of the connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonNotes_Click(object? sender, EventArgs e)
	{
		using _TextWindow window = new("dbai:notes.title".LookUp("Notes for $NAME", ("NAME", (_Window.ConnectionName ?? string.Empty))),
									   "dbai:notes.info".LookUp("Joey follows these notes in every chat with this connection, for example naming conventions or what tables are for. They are sent to the model with every question."),
									   _Data._Notes, true);
		if(window.ShowDialog(FindForm()) != DialogResult.OK) return;

		_Data._Notes = window._Value.Trim();
		_SaveChat();
	}


	/// <summary>Shows what has been sent with the last question.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonContext_Click(object? sender, EventArgs e)
	{
		using _TextWindow window = new("dbai:sent.title".LookUp("Sent to the Model"),
									   "dbai:sent.info".LookUp("This has been sent with the last question, together with the earlier messages of the chat."),
									   (_LastSent ?? string.Empty), false);
		window.ShowDialog(FindForm());
	}


	/// <summary>Does what a link of a code block stands for.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _View_ActionClicked(object? sender, _CodeActionEventArgs e)
	{
		try
		{
			IPlugInContext context = _Window.CreateContext();
			IPlugInEditor? editor = context.Editor;
			switch(e._Action)
			{
				case _CodeAction.COPY:
				case _CodeAction.COPY_TEXT:
				case _CodeAction.COPY_MARKDOWN:
					context.SetClipboardText(e._Code);
					break;
				case _CodeAction.SAVE:
					_SaveMessage(e._Code, ((sender as _MessageView)?._Entry?._Document ?? string.Empty));
					break;
				case _CodeAction.COPY_CONVERSATION:
				case _CodeAction.COPY_CONVERSATION_FROM:
					string conversation = _Prompts._GetConversationText(_Data._Messages, ((e._Action == _CodeAction.COPY_CONVERSATION) ? 0 : _IndexOf(sender)));
					if(conversation.Length > 0) { context.SetClipboardText(conversation.Replace("\n", "\r\n")); }
					break;
				case _CodeAction.SAVE_CONVERSATION:
					string all = _Prompts._GetConversationText(_Data._Messages, 0);
					if(all.Length > 0) { _SaveMessage(all, _Data._Current._DisplayTitle); }
					break;
				case _CodeAction.REMEMBER:
					await _RememberAsync(_GetRememberMessages(sender));
					break;
				case _CodeAction.NEW_TAB:
					context.OpenScriptTab(e._Code);
					break;
				case _CodeAction.RUN:
					await _RunCodeAsync(context, e._Code);
					break;
				default:
					if((editor is null) || editor.IsReadOnly)
					{
						_AddNotice("dbai:error.noeditor".LookUp("There is no script tab."));
						return;
					}
					if(e._Action == _CodeAction.INSERT)
					{
						editor.Insert(e._Code);
					}
					else { _ReplaceStatement(editor, e._Code); }
					break;
			}
		}
		catch(Exception ex) { _AddNotice(ex.Message); }
	}


	/// <summary>Keeps the end of the messages in view when the height of the last view changes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _View_HeightChanged(object? sender, EventArgs e)
	{
		_Transcript.PerformLayout();
	}
}
