namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Slot = Robbiblubber.Data.Databases.Controls.SqlEditorColorSlot;
using Timer = System.Windows.Forms.Timer;



/// <summary>This class colors the SQL text of a rich edit control.</summary>
/// <remarks><para>The highlighter keeps an <see cref="SqlDocument"/> of the text. After a change, it colors the changed tokens in
///          the visible part of the text at once and the rest of the text in small steps while the application is idle; scrolling
///          colors the newly visible part first. Formatting goes through the text object model, so it is neither recorded for
///          undo nor raises <see cref="Control.TextChanged"/> (<see cref="_IsFormatting"/> is set meanwhile).</para>
///          <para>With <c>incremental</c> set, the owner calls <see cref="_Update"/> on every text change and
///          <see cref="_InvalidateAll"/> when the whole text has been replaced; otherwise the highlighter follows
///          <see cref="Control.TextChanged"/> itself and colors the whole text again on every change, which fits read-only
///          controls whose text is always replaced.</para>
///          <para>The text object model refuses to format a read-only control, so a read-only control is made writable while it is
///          formatted.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SqlHighlighter: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Interval of the idle steps, in milliseconds.</summary>
	private const int _IDLE_INTERVAL = 15;

	/// <summary>Number of characters colored in one idle step.</summary>
	private const int _IDLE_CHUNK = 6000;

	/// <summary>Time after the last change before the client commands are determined again, in milliseconds.</summary>
	private const int _STATEMENT_DELAY = 150;

	/// <summary>Message: sets or removes the read-only style of an edit control.</summary>
	private const int _EM_SETREADONLY = 0x00CF;

	/// <summary>Number of formatting attempts that may fail in a row before the text object model is given up.</summary>
	private const int _MAX_FAILURES = 20;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Control.</summary>
	private readonly RichTextBox _Box;

	/// <summary>Color table.</summary>
	private readonly SqlEditorColors _Colors;

	/// <summary>Determines if the owner reports changes.</summary>
	private readonly bool _Incremental;

	/// <summary>Ranges that are colored.</summary>
	private readonly _RangeSet _Colored = new();

	/// <summary>Timer for idle steps.</summary>
	private readonly Timer _Timer = new();

	/// <summary>Text object model, NULL if not created or not available.</summary>
	private _TextDocument? _Document = null;

	/// <summary>Determines if the text object model is not available.</summary>
	private bool _NoDocument = false;

	/// <summary>Determines if the handle of the control is being created; the text is not colored meanwhile.</summary>
	private bool _Creating = false;

	/// <summary>SQL document, NULL if there is no language.</summary>
	private SqlDocument? _Sql = null;

	/// <summary>Determines if the text is colored.</summary>
	private bool _Active = true;

	/// <summary>Determines if keywords are bold.</summary>
	private bool _Bold = false;

	/// <summary>Determines if the colors of the whole text have to be reset to the text color.</summary>
	private bool _Reset = false;

	/// <summary>Ranges of client commands, without their SQL part (<see cref="SqlStatement.SqlOffset"/>).</summary>
	private List<(int Start, int End)> _ClientCommands = [];

	/// <summary>Determines if the client commands have to be determined again.</summary>
	private bool _ClientCommandsStale = false;

	/// <summary>Time of the last change, in milliseconds.</summary>
	private long _LastChange = 0;

	/// <summary>Determines if the highlighter has been disposed.</summary>
	private bool _Disposed = false;

	/// <summary>Number of formatting attempts that have failed in a row.</summary>
	private int _Failures = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="box">Control.</param>
	/// <param name="colors">Color table.</param>
	/// <param name="incremental">Determines if the owner reports changes with <see cref="_Update"/>.</param>
	internal _SqlHighlighter(RichTextBox box, SqlEditorColors colors, bool incremental)
	{
		_Box = box;
		_Colors = colors;
		_Incremental = incremental;

		_Timer.Interval = _IDLE_INTERVAL;
		_Timer.Tick += _Timer_Tick;

		_Colors.Changed += _Colors_Changed;
		_Box.HandleCreated += _Box_HandleCreated;
		_Box.HandleDestroyed += _Box_HandleDestroyed;
		_Box.VScroll += _Box_Scroll;
		_Box.HScroll += _Box_Scroll;
		_Box.Resize += _Box_Scroll;
		_Box.ForeColorChanged += _Box_FormatChanged;
		_Box.FontChanged += _Box_FormatChanged;
		_Box.Disposed += _Box_Disposed;
		if(!incremental) { _Box.TextChanged += _Box_TextChanged; }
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
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the text can be colored now.</summary>
	private bool _CanColor
	{
		get { return (_Active && (_Sql is not null) && (!_NoDocument) && (!_Creating) && (!_Disposed) && _Box.IsHandleCreated); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text object model.</summary>
	/// <returns>Returns the text object model, NULL if it is not available.</returns>
	private _TextDocument? _GetDocument()
	{
		if((_Document is null) && (!_NoDocument) && (!_Creating) && _Box.IsHandleCreated)
		{
			_Document = _TextDocument._Create(_Box);
			_NoDocument = (_Document is null);
		}
		return _Document;
	}


	/// <summary>Formats the text.</summary>
	/// <param name="action">Action that formats the text.</param>
	private void _Format(Action<_TextDocument> action)
	{
		_TextDocument? doc = _GetDocument();
		if(doc is null) return;

		bool readOnly = _Box.ReadOnly;
		_IsFormatting = true;
		try
		{
			if(readOnly) { SendMessage(_Box.Handle, _EM_SETREADONLY, IntPtr.Zero, IntPtr.Zero); }
			if(doc._Format(() => action(doc)))
			{
				_Failures = 0;
			}
			else
			{
				_LastError = doc._LastError;
				if(++_Failures >= _MAX_FAILURES) { _NoDocument = true; } else { _Schedule(); }
			}
		}
		catch(Exception ex)
		{
			_LastError = $"{ex.GetType().Name}: {ex.Message}";
			if(++_Failures >= _MAX_FAILURES) { _NoDocument = true; } else { _Schedule(); }
		}
		finally
		{
			if(readOnly) { SendMessage(_Box.Handle, _EM_SETREADONLY, 1, IntPtr.Zero); }
			_IsFormatting = false;
		}
	}


	/// <summary>Starts the idle steps.</summary>
	private void _Schedule()
	{
		if(_Disposed || (!_Box.IsHandleCreated)) return;

		if(!_Timer.Enabled) { _Timer.Start(); }
	}


	/// <summary>Removes the colors of the tokens of a range and of their neighbors, so they are colored again.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	private void _Invalidate(int start, int end)
	{
		if(_Sql is null) return;

		IReadOnlyList<SqlToken> tokens = _Sql.Tokens;
		int a = _Sql.GetTokenIndexAt(Math.Max(0, start - 1));
		int b = _Sql.GetTokenIndexAt(end);
		if((a < 0) || (b < 0))
		{
			_Colored._Clear();
			return;
		}

		while((a > 0) && (tokens[a].Kind == SqlTokenKind.WHITESPACE)) { a--; }
		while((b < tokens.Count - 1) && (tokens[b].Kind == SqlTokenKind.WHITESPACE)) { b++; }

		_Colored._Remove(Math.Min(start, tokens[a].Start), Math.Max(end, tokens[b].End));
	}


	/// <summary>Gets the part of the text that is visible, with one page before and after it.</summary>
	/// <returns>Returns the range.</returns>
	private (int Start, int End) _GetVisibleRange()
	{
		int length = _Sql!.Text.Length;
		int top = _Box.GetCharIndexFromPosition(new Point(0, 0));
		int bottom = _Box.GetCharIndexFromPosition(new Point(0, Math.Max(0, _Box.ClientSize.Height - 1)));
		int first = _Box.GetLineFromCharIndex(top);
		int last = _Box.GetLineFromCharIndex(bottom);
		int page = (last - first + 1);

		int start = _Box.GetFirstCharIndexFromLine(Math.Max(0, first - page));
		int end = _Box.GetFirstCharIndexFromLine(last + page + 1);

		return (Math.Clamp(start, 0, length), (((end < 0) || (end > length)) ? length : end));
	}


	/// <summary>Gets if a position is part of a client command.</summary>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if the position is part of a client command, otherwise returns FALSE.</returns>
	private bool _IsClientCommand(int position)
	{
		int lo = 0, hi = _ClientCommands.Count;

		while(lo < hi)
		{
			int mid = (lo + hi) >> 1;
			if(_ClientCommands[mid].End <= position) { lo = mid + 1; } else { hi = mid; }
		}
		return ((lo < _ClientCommands.Count) && (_ClientCommands[lo].Start <= position));
	}


	/// <summary>Gets if the token before a token is a dot.</summary>
	/// <param name="index">Token index.</param>
	/// <returns>Returns TRUE if the token is preceded by a dot, otherwise returns FALSE.</returns>
	private bool _IsAfterDot(int index)
	{
		if(index == 0) { return false; }

		SqlToken t = _Sql!.Tokens[index - 1];
		return ((t.Kind == SqlTokenKind.OPERATOR) && (t.Length == 1) && (_Sql.Text[t.Start] == '.'));
	}


	/// <summary>Gets if a token is followed by an opening parenthesis.</summary>
	/// <param name="index">Token index.</param>
	/// <returns>Returns TRUE if the token is followed by an opening parenthesis, otherwise returns FALSE.</returns>
	private bool _IsCall(int index)
	{
		IReadOnlyList<SqlToken> tokens = _Sql!.Tokens;

		int i = index + 1;
		if((i < tokens.Count) && (tokens[i].Kind == SqlTokenKind.WHITESPACE)) { i++; }

		if((i >= tokens.Count) || (tokens[i].Kind != SqlTokenKind.OPERATOR) || (tokens[i].Length != 1)) { return false; }

		return (_Sql.Text[tokens[i].Start] == '(');
	}


	/// <summary>Gets the color slot of a token.</summary>
	/// <param name="index">Token index.</param>
	/// <returns>Returns the slot, NULL for white space.</returns>
	/// <remarks>Names after a dot are parts of qualified names and keep the text color; if the language calls its functions as
	///          methods (<see cref="ISqlLanguage.HasMethodCalls"/>), calls of functions after a dot are colored as functions.</remarks>
	private Slot? _GetSlot(int index)
	{
		SqlToken t = _Sql!.Tokens[index];

		if(t.Kind == SqlTokenKind.WHITESPACE) { return null; }
		if((_ClientCommands.Count > 0) && _IsClientCommand(t.Start)) { return Slot.CLIENT_COMMAND; }

		switch(t.Kind)
		{
			case SqlTokenKind.COMMENT: return Slot.COMMENT;
			case SqlTokenKind.STRING: return Slot.STRING;
			case SqlTokenKind.NUMBER:
			case SqlTokenKind.BLOB: return Slot.NUMBER;
			case SqlTokenKind.PARAMETER: return Slot.PARAMETER;
			case SqlTokenKind.QUOTED_IDENTIFIER: return Slot.QUOTED_IDENTIFIER;
			case SqlTokenKind.OPERATOR:
			case SqlTokenKind.DELIMITER: return Slot.OPERATOR;
			case SqlTokenKind.UNKNOWN: return Slot.ERROR;
		}

		ISqlLanguage language = _Sql.Language;
		string name = t.GetText(_Sql.Text);

		if(_IsAfterDot(index)) { return ((language.HasMethodCalls && _IsCall(index) && language.Functions.Contains(name)) ? Slot.FUNCTION : Slot.TEXT); }

		if(_IsCall(index) && language.Functions.Contains(name)) { return Slot.FUNCTION; }
		if(t.Kind == SqlTokenKind.KEYWORD) { return Slot.KEYWORD; }
		if(language.DataTypes.Contains(name)) { return Slot.DATA_TYPE; }

		return Slot.TEXT;
	}


	/// <summary>Colors the tokens of a range.</summary>
	/// <param name="doc">Text object model.</param>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	private void _ColorRange(_TextDocument doc, int start, int end)
	{
		IReadOnlyList<SqlToken> tokens = _Sql!.Tokens;
		int i = _Sql.GetTokenIndexAt(start);
		if(i < 0) return;

		int from = tokens[i].Start, runStart = from, pos = from;
		Slot? run = null;

		for(; (i < tokens.Count) && (tokens[i].Start < end); i++)
		{
			Slot slot = (_GetSlot(i) ?? run ?? Slot.TEXT);

			if(slot != run)
			{
				if(run is not null) { _ColorRun(doc, runStart, tokens[i].Start, run.Value); }
				runStart = tokens[i].Start;
				run = slot;
			}
			pos = tokens[i].End;
		}

		if(run is not null) { _ColorRun(doc, runStart, pos, run.Value); }
		_Colored._Add(from, Math.Max(pos, end));
	}


	/// <summary>Colors a run of tokens with the same color.</summary>
	/// <param name="doc">Text object model.</param>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	/// <param name="slot">Color slot.</param>
	private void _ColorRun(_TextDocument doc, int start, int end, Slot slot)
	{
		doc._SetForeColor(start, end, _Colors._Get(slot), (_Bold && (slot == Slot.KEYWORD)));
	}


	/// <summary>Colors the uncolored parts of a range.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	/// <param name="limit">Maximum number of characters to color.</param>
	private void _ColorGaps(int start, int end, int limit)
	{
		if(_Colored._GetFirstGap(start, end) is null) return;

		_Format(doc =>
		{
			int done = 0;
			while((done < limit) && (_Colored._GetFirstGap(start, end) is (int Start, int End) gap))
			{
				int stop = (int) Math.Min(gap.End, (long) gap.Start + (limit - done));
				_ColorRange(doc, gap.Start, stop);
				done += (stop - gap.Start);
			}
		});
	}


	/// <summary>Determines the client commands again and colors changed lines.</summary>
	private void _UpdateClientCommands()
	{
		_ClientCommandsStale = false;
		if(_Sql is null) return;

		List<(int Start, int End)> commands = _Sql.Statements.Where(m => m.Kind == SqlStatementKind.CLIENT_COMMAND)
															  .Select(m => (m.Start, m.Start + ((m.SqlOffset < 0) ? m.Length : m.SqlOffset))).ToList();
		if(commands.SequenceEqual(_ClientCommands)) return;

		foreach((int s, int e) in _ClientCommands) { _Invalidate(s, e); }
		foreach((int s, int e) in commands) { _Invalidate(s, e); }
		_ClientCommands = commands;
	}


	/// <summary>Resets the colors of the whole text to the text color.</summary>
	private void _ResetColors()
	{
		_Reset = false;

		int length = _Box.TextLength;
		Color color = _Box.ForeColor;
		if(length > 0) { _Format(doc => doc._SetForeColor(0, length, color, false)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the highlighter is formatting the text.</summary>
	internal bool _IsFormatting
	{
		get; private set;
	}


	/// <summary>Gets the error of the last formatting that has failed, NULL if none has failed.</summary>
	/// <remarks>Formatting is retried in the idle steps; the text object model is given up after <see cref="_MAX_FAILURES"/> failures
	///          in a row.</remarks>
	internal string? _LastError
	{
		get; private set;
	}


	/// <summary>Gets a description of the state of the highlighter; for tests.</summary>
	internal string _State
	{
		get
		{
			return $"active={_Active}, document={_Sql is not null}, tom={_Document is not null}, no tom={_NoDocument}, handle={_Box.IsHandleCreated}, " +
				   $"failures={_Failures}, text={_Sql?.Text.Length}/{_Box.TextLength}, colored=[{string.Join(" ", _Colored._Items)}]";
		}
	}


	/// <summary>Gets the SQL document, NULL if there is no language.</summary>
	internal SqlDocument? _SqlDocument
	{
		get { return _Sql; }
	}


	/// <summary>Gets or sets the SQL language, NULL for none.</summary>
	internal ISqlLanguage? _Language
	{
		get { return _Sql?.Language; }
		set
		{
			if(value == _Sql?.Language) return;

			_Sql = ((value is null) ? null : new SqlDocument(value, _Box.Text));
			_ClientCommands = [];
			_ClientCommandsStale = true;
			if(value is null)
			{
				_Colored._Clear();
				_Reset = true;
				_Schedule();
			}
			else { _InvalidateAll(); }
		}
	}


	/// <summary>Gets or sets if the text is colored.</summary>
	internal bool _Enabled
	{
		get { return _Active; }
		set
		{
			if(value == _Active) return;

			_Active = value;
			_Colored._Clear();
			if(value)
			{
				_InvalidateAll();
			}
			else
			{
				_Reset = true;
				_Schedule();
			}
		}
	}


	/// <summary>Gets or sets if keywords are bold.</summary>
	internal bool _BoldKeywords
	{
		get { return _Bold; }
		set
		{
			if(value == _Bold) return;

			_Bold = value;
			_InvalidateAll();
		}
	}


	/// <summary>Gets if the whole text is colored.</summary>
	internal bool _IsComplete
	{
		get { return ((!_CanColor) || (_Colored._GetFirstGap(0, _Sql!.Text.Length) is null)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Updates the document after a change of the text and colors the visible changed tokens.</summary>
	/// <returns>Returns the change, NULL if the text has not changed or there is no language.</returns>
	internal SqlDocumentChange? _Update()
	{
		if(_IsFormatting || (_Sql is null) || _Disposed) { return null; }

		SqlDocumentChange? rval = _Sql.Update(_Box.Text);
		if(rval is null) { return null; }

		_LastChange = Environment.TickCount64;
		_ClientCommandsStale = true;
		for(int i = 0; i < _ClientCommands.Count; i++)
		{
			_ClientCommands[i] = (rval.Map(_ClientCommands[i].Start), rval.Map(_ClientCommands[i].End));
		}

		if(_Incremental)
		{
			_Colored._Apply(rval);
			_Invalidate(rval.Start, rval.End);
		}
		else { _Colored._Clear(); }

		_ColorVisible();
		_Schedule();
		return rval;
	}


	/// <summary>Colors the whole text again, for example after the text has been replaced.</summary>
	internal void _InvalidateAll()
	{
		_Colored._Clear();
		_ColorVisible();
		_Schedule();
	}


	/// <summary>Colors the uncolored parts of the visible text.</summary>
	internal void _ColorVisible()
	{
		if(!_CanColor) return;

		(int start, int end) = _GetVisibleRange();
		_ColorGaps(start, end, int.MaxValue);
	}


	/// <summary>Colors the whole text now.</summary>
	/// <remarks>The text is usually colored step by step; tests call this method directly.</remarks>
	internal void _ColorAll()
	{
		if(_Creating && _Box.IsHandleCreated) { _Created(); }
		_Update();
		if(_Reset) { _ResetColors(); }
		if(_ClientCommandsStale) { _UpdateClientCommands(); }
		if(_CanColor) { _ColorGaps(0, _Sql!.Text.Length, int.MaxValue); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Tick event of the timer.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Timer_Tick(object? sender, EventArgs e)
	{
		if(_Disposed || (!_Box.IsHandleCreated))
		{
			_Timer.Stop();
			return;
		}

		if(_Reset) { _ResetColors(); }

		bool waiting = false;
		if(_ClientCommandsStale)
		{
			if(Environment.TickCount64 - _LastChange >= _STATEMENT_DELAY) { _UpdateClientCommands(); } else { waiting = true; }
		}

		if(_CanColor)
		{
			_ColorVisible();
			_ColorGaps(0, _Sql!.Text.Length, _IDLE_CHUNK);
		}

		if((!waiting) && _IsComplete) { _Timer.Stop(); }
	}


	/// <summary>Handles the Changed event of the color table.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Colors_Changed(object? sender, EventArgs e)
	{
		_InvalidateAll();
	}


	/// <summary>Handles the HandleCreated event of the control: the text is colored again when the control has been created
	///          completely.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>While the handle is being created, the text object model may not be available yet, and a rich text box sets its
	///          text again after <see cref="Control.HandleCreated"/>, which removes the colors. The text is therefore colored after
	///          the pending messages (or by <see cref="_ColorAll"/>).</remarks>
	private void _Box_HandleCreated(object? sender, EventArgs e)
	{
		_NoDocument = false;
		_Creating = true;
		_Colored._Clear();
		try
		{
			_Box.BeginInvoke(_Created);
		}
		catch(InvalidOperationException) { _Creating = false; }
	}


	/// <summary>Colors the text when the handle of the control has been created completely; the document takes the text of the
	///          control first, which may have been set without <see cref="Control.TextChanged"/>.</summary>
	private void _Created()
	{
		if(!_Creating) return;

		_Creating = false;
		_NoDocument = false;
		if(_Disposed || (!_Box.IsHandleCreated)) return;

		if(_Update() is null) { _InvalidateAll(); }
	}


	/// <summary>Handles the HandleDestroyed event of the control.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Box_HandleDestroyed(object? sender, EventArgs e)
	{
		_Timer.Stop();
		_Document?.Dispose();
		_Document = null;
		_Colored._Clear();
	}


	/// <summary>Handles the scroll and Resize events of the control.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Box_Scroll(object? sender, EventArgs e)
	{
		_ColorVisible();
	}


	/// <summary>Handles the ForeColorChanged and FontChanged events of the control; both reset the character formats.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Box_FormatChanged(object? sender, EventArgs e)
	{
		_InvalidateAll();
	}


	/// <summary>Handles the TextChanged event of the control.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The text has been replaced, which removes all colors, even if it is unchanged: a rich text box that gets its handle
	///          sets the text again after <see cref="Control.HandleCreated"/>.</remarks>
	private void _Box_TextChanged(object? sender, EventArgs e)
	{
		if((_Update() is null) && (!_IsFormatting) && (!_Disposed)) { _InvalidateAll(); }
	}


	/// <summary>Handles the Disposed event of the control.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Box_Disposed(object? sender, EventArgs e)
	{
		Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Releases the resources of the highlighter.</summary>
	public void Dispose()
	{
		if(_Disposed) return;

		_Disposed = true;
		_Timer.Stop();
		_Timer.Dispose();
		_Document?.Dispose();
		_Document = null;
		_Colors.Changed -= _Colors_Changed;
		_Box.HandleCreated -= _Box_HandleCreated;
		_Box.HandleDestroyed -= _Box_HandleDestroyed;
		_Box.VScroll -= _Box_Scroll;
		_Box.HScroll -= _Box_Scroll;
		_Box.Resize -= _Box_Scroll;
		_Box.ForeColorChanged -= _Box_FormatChanged;
		_Box.FontChanged -= _Box_FormatChanged;
		_Box.Disposed -= _Box_Disposed;
		_Box.TextChanged -= _Box_TextChanged;
	}
}
