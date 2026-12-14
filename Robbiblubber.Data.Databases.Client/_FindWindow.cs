namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Media;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window for finding text in SQL windows and table editors and replacing it in the editor of a
///          SQL window or in the data of a table editor.</summary>
/// <remarks><para>There is one window per process. It works on the SQL window that has been active last and is owned by it, so it
///          stays above the SQL windows. If that window is closed while the find window is shown, the find window appears again
///          with the next SQL window that is activated. Closing the window only hides it.</para>
///          <para>The parts that are searched, the options and the recent search texts are kept in the settings. Find Next (F3) and
///          Find Previous (Shift+F3) also work while the window is not shown; they use the latest search text and report in the
///          status bar of the SQL window.</para>
///          <para>In replace mode (Ctrl+H) a SQL window searches only the editor of the selected script tab; replacements can
///          be undone, "Replace All" is one step. A table editor searches and replaces in its data; replacements are pending
///          changes.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _FindWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Instance of the window, NULL if none has been created.</summary>
	private static _FindWindow? _Instance = null;

	/// <summary>Determines if the window is shown again when the next SQL window is activated.</summary>
	private static bool _ReopenPending = false;

	/// <summary>Cancellation of the running search, NULL if no search is running.</summary>
	private static CancellationTokenSource? _Running = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Label of the search text.</summary>
	private readonly Label _LabelFind = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>Search text with the recent search texts.</summary>
	private readonly ComboBox _ComboFind = new() { Dock = DockStyle.Fill, Width = 280, Margin = new Padding(0) };

	/// <summary>Label of the replacement.</summary>
	private readonly Label _LabelReplace = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) };

	/// <summary>Replacement with the recent replacements.</summary>
	private readonly ComboBox _ComboReplace = new() { Dock = DockStyle.Fill, Width = 280, Margin = new Padding(0, 6, 0, 0) };

	/// <summary>Label of the parts that are searched.</summary>
	private readonly Label _LabelTargets = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Check boxes of the parts that are searched.</summary>
	private readonly (CheckBox Box, _SearchTargets Target)[] _CheckTargets;

	/// <summary>Label of the options.</summary>
	private readonly Label _LabelOptions = new() { AutoSize = true, Margin = new Padding(0, 8, 0, 4) };

	/// <summary>Option: match case.</summary>
	private readonly CheckBox _CheckMatchCase = new() { AutoSize = true, Margin = new Padding(0, 0, 16, 0) };

	/// <summary>Option: whole words only.</summary>
	private readonly CheckBox _CheckWholeWord = new() { AutoSize = true, Margin = new Padding(0, 0, 16, 0) };

	/// <summary>Option: regular expressions.</summary>
	private readonly CheckBox _CheckRegularExpression = new() { AutoSize = true, Margin = new Padding(0, 0, 16, 0) };

	/// <summary>Option: Replace All replaces in the selection only.</summary>
	private readonly CheckBox _CheckInSelection = new() { AutoSize = true, Margin = new Padding(0) };

	/// <summary>Find Next button.</summary>
	private readonly Button _ButtonFindNext = new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Find Previous button.</summary>
	private readonly Button _ButtonFindPrevious = new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Replace button.</summary>
	private readonly Button _ButtonReplace = new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Replace All button.</summary>
	private readonly Button _ButtonReplaceAll = new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Close button.</summary>
	private readonly Button _ButtonClose = new() { Size = new Size(110, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Status message.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Width = 10, Margin = new Padding(0, 10, 0, 0) };

	/// <summary>SQL window or table editor the window works on.</summary>
	private _ISearchWindow? _Target = null;

	/// <summary>Determines if the window is in replace mode.</summary>
	private bool _ReplaceMode = false;

	/// <summary>Determines if the window is activated when it is shown.</summary>
	private bool _Activating = true;

	/// <summary>Determines if the window was shown when its owner started closing.</summary>
	private bool _ShownOnClose = false;

	/// <summary>Determines if the window is being initialized; option changes are not taken over then.</summary>
	private bool _Initializing = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	private _FindWindow(): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		Padding = new Padding(12);
		KeyPreview = false;

		_CheckTargets = [(_NewCheckBox(), _SearchTargets.EDITOR), (_NewCheckBox(), _SearchTargets.OUTPUT), (_NewCheckBox(), _SearchTargets.TABLES),
						 (_NewCheckBox(), _SearchTargets.LOG), (_NewCheckBox(), _SearchTargets.DEFINITIONS), (_NewCheckBox(), _SearchTargets.EXPLORER)];

		TableLayoutPanel find = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
		find.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		find.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		find.Controls.Add(_LabelFind, 0, 0);
		find.Controls.Add(_ComboFind, 1, 0);
		find.Controls.Add(_LabelReplace, 0, 1);
		find.Controls.Add(_ComboReplace, 1, 1);

		TableLayoutPanel targets = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 2, Margin = new Padding(12, 0, 0, 0) };
		for(int i = 0; i < 3; i++) { targets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F)); }
		for(int i = 0; i < _CheckTargets.Length; i++) { targets.Controls.Add(_CheckTargets[i].Box, (i % 3), (i / 3)); }

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(12, 0, 0, 0) };
		options.Controls.AddRange([_CheckMatchCase, _CheckWholeWord, _CheckRegularExpression, _CheckInSelection]);

		TableLayoutPanel left = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, RowCount = 5, Margin = new Padding(0, 0, 12, 0) };
		left.Controls.Add(find, 0, 0);
		left.Controls.Add(_LabelTargets, 0, 1);
		left.Controls.Add(targets, 0, 2);
		left.Controls.Add(_LabelOptions, 0, 3);
		left.Controls.Add(options, 0, 4);

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
		buttons.Controls.AddRange([_ButtonFindNext, _ButtonFindPrevious, _ButtonReplace, _ButtonReplaceAll, _ButtonClose]);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.Controls.Add(left, 0, 0);
		layout.Controls.Add(buttons, 1, 0);
		layout.Controls.Add(_LabelStatus, 0, 1);
		layout.SetColumnSpan(_LabelStatus, 2);
		_LabelStatus.Height = (Font.Height + 4);
		Controls.Add(layout);

		AcceptButton = _ButtonFindNext;
		CancelButton = _ButtonClose;

		foreach((CheckBox Box, _SearchTargets Target) i in _CheckTargets)
		{
			i.Box.Checked = _Settings._FindTargets.HasFlag(i.Target);
			i.Box.CheckedChanged += _Option_Changed;
		}
		_CheckMatchCase.Checked = _Settings._FindMatchCase;
		_CheckWholeWord.Checked = _Settings._FindWholeWord;
		_CheckRegularExpression.Checked = _Settings._FindRegularExpression;
		_CheckInSelection.Checked = _Settings._FindInSelection;
		_CheckMatchCase.CheckedChanged += _Option_Changed;
		_CheckWholeWord.CheckedChanged += _Option_Changed;
		_CheckRegularExpression.CheckedChanged += _Option_Changed;
		_CheckInSelection.CheckedChanged += _Option_Changed;

		_ComboFind.TextChanged += _ComboFind_TextChanged;
		_ButtonFindNext.Click += _ButtonFindNext_Click;
		_ButtonFindPrevious.Click += _ButtonFindPrevious_Click;
		_ButtonReplace.Click += _ButtonReplace_Click;
		_ButtonReplaceAll.Click += _ButtonReplaceAll_Click;
		_ButtonClose.Click += _ButtonClose_Click;

		_UpdateTexts();
		Locale.LocaleChanged += _Locale_LocaleChanged;

		_FillHistory();
		_ComboFind.Text = (_Settings._FindHistory.FirstOrDefault() ?? string.Empty);
		_ComboReplace.Text = (_Settings._ReplaceHistory.FirstOrDefault() ?? string.Empty);
		_SetMode(false);
		_Initializing = false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the window if it is shown, otherwise NULL.</summary>
	internal static _FindWindow? _Visible
	{
		get { return (((_Instance is not null) && (!_Instance.IsDisposed) && _Instance.Visible) ? _Instance : null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the SQL window or table editor the window works on, NULL if none.</summary>
	internal _ISearchWindow? _TargetWindow
	{
		get { return _Target; }
	}


	/// <summary>Gets or sets the search text.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _SearchText
	{
		get { return _ComboFind.Text; }
		set { _ComboFind.Text = value; }
	}


	/// <summary>Gets the message shown in the window.</summary>
	internal string _StatusText
	{
		get { return (_LabelStatus.Text ?? string.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shows the window for a SQL window.</summary>
	/// <param name="target">SQL window.</param>
	/// <param name="replace">Determines if the window is shown in replace mode.</param>
	/// <remarks>The text selected in the SQL window is suggested as search text.</remarks>
	internal static void _Show(_ISearchWindow target, bool replace = false)
	{
		bool created = ((_Instance is null) || _Instance.IsDisposed);
		if(created) { _Instance = new _FindWindow(); }

		_FindWindow w = _Instance!;
		_ReopenPending = false;

		string? suggestion = target._GetSearchSuggestion();
		w._SetTarget(target);
		w._SetMode(replace);
		if(suggestion is not null) { w._ComboFind.Text = suggestion; }

		if(w.Visible)
		{
			w.Activate();
		}
		else
		{
			if(created) { w._PlaceNear(target._Form); }
			w._Activating = true;
			w.Show(target._Form);
		}

		w._ComboFind.Focus();
		w._ComboFind.SelectAll();
	}


	/// <summary>Finds the next match of the search text.</summary>
	/// <param name="target">SQL window.</param>
	/// <param name="backward">Determines if the window is searched backwards.</param>
	/// <returns>Returns a task that completes when the search has finished.</returns>
	/// <remarks>If the window is not shown, the latest search text is used; if there is none yet, the window is shown. While a search
	///          is running, nothing is done.</remarks>
	internal static Task _FindNextAsync(_ISearchWindow target, bool backward)
	{
		_FindWindow? w = _Visible;
		string text = ((w is null) ? (_Settings._FindHistory.FirstOrDefault() ?? string.Empty) : w._ComboFind.Text);

		if(text.Length == 0)
		{
			_Show(target);
			return Task.CompletedTask;
		}
		return _SearchAsync(target, text, backward, (((w is not null) && w._ReplaceMode) ? target._ReplaceTargets : (_Settings._FindTargets & target._SearchableTargets)));
	}


	/// <summary>Lets the window work on a SQL window that has been activated.</summary>
	/// <param name="window">SQL window.</param>
	/// <remarks>If the window has been closed together with its owner, it is shown again, without taking the focus.</remarks>
	internal static void _Attach(_ISearchWindow window)
	{
		if(_Visible is _FindWindow w)
		{
			w._SetTarget(window);
			return;
		}
		if(!_ReopenPending) return;

		_ReopenPending = false;
		_Instance = w = new _FindWindow();
		w._SetTarget(window);
		w._Activating = false;
		w._PlaceNear(window._Form);
		w.Show(window._Form);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a check box for a part that is searched.</summary>
	/// <returns>Returns the check box.</returns>
	private static CheckBox _NewCheckBox()
	{
		return new CheckBox() { AutoSize = true, Margin = new Padding(0, 0, 16, 2) };
	}


	/// <summary>Creates a search with the options from the settings.</summary>
	/// <param name="text">Search text.</param>
	/// <param name="error">Returns the error message if the search text is not a valid regular expression.</param>
	/// <returns>Returns the search, NULL if the search text is not valid.</returns>
	private static _TextSearch? _CreateSearch(string text, out string error)
	{
		error = string.Empty;
		try
		{
			return new _TextSearch(text, _Settings._FindMatchCase, _Settings._FindWholeWord, _Settings._FindRegularExpression);
		}
		catch(ArgumentException ex)
		{
			error = "rqoon:find.badregex".LookUp("The regular expression is not valid: $ERROR", ("ERROR", ex.Message));
			return null;
		}
	}


	/// <summary>Searches a SQL window and reports the result in the find window or, if it is not shown, in the status bar of the
	///          SQL window.</summary>
	/// <param name="window">SQL window.</param>
	/// <param name="text">Search text.</param>
	/// <param name="backward">Determines if the window is searched backwards.</param>
	/// <param name="targets">Parts that are searched.</param>
	/// <returns>Returns a task that completes when the search has finished.</returns>
	/// <remarks>While the catalog is loaded for the explorer, the number of items is shown; Stop (the Close button) cancels the
	///          search.</remarks>
	private static async Task _SearchAsync(_ISearchWindow window, string text, bool backward, _SearchTargets targets)
	{
		if(_Running is not null) return;

		_Settings._AddToHistory(_Settings._FindHistory, text);
		_Visible?._FillHistory();

		if(targets == _SearchTargets.NONE)
		{
			_Report(window, "rqoon:find.notargets".LookUp("Choose where to search."), true);
			return;
		}
		if(_CreateSearch(text, out string error) is not _TextSearch search)
		{
			_Report(window, error, true);
			return;
		}

		using CancellationTokenSource cancel = new();
		_Running = cancel;
		_Instance?._UpdateButtons();
		try
		{
			_SearchMatch? m = await window._FindAsync(search, targets, backward,
				n => _Report(window, "rqoon:find.loading".LookUp("Searching the explorer… $COUNT objects", ("COUNT", n)), false), cancel.Token);
			if(window._Form.IsDisposed) return;

			if(m is null)
			{
				_Report(window, "rqoon:find.notfound".LookUp("“$TEXT” was not found.", ("TEXT", text)), true);
			}
			else if(m._Wrapped)
			{
				_Report(window, (backward ? "rqoon:find.wrapped.start".LookUp("Passed the beginning; continued at the end.")
										  : "rqoon:find.wrapped.end".LookUp("Passed the end; continued at the beginning.")), false);
			}
			else { _Report(window, string.Empty, false); }
		}
		catch(RegexMatchTimeoutException)
		{
			_Report(window, "rqoon:find.timeout".LookUp("The search took too long and has been cancelled."), true);
		}
		catch(OperationCanceledException)
		{
			if(!window._Form.IsDisposed) { _Report(window, "rqoon:find.cancelled".LookUp("The search has been cancelled."), false); }
		}
		finally
		{
			_Running = null;
			if(_Instance is _FindWindow { IsDisposed: false } w) { w._UpdateButtons(); }
		}
	}


	/// <summary>Shows a message in the find window or, if it is not shown, in the status bar of the SQL window.</summary>
	/// <param name="window">SQL window.</param>
	/// <param name="text">Message.</param>
	/// <param name="beep">Determines if a sound is played.</param>
	private static void _Report(_ISearchWindow window, string text, bool beep)
	{
		if(_Visible is _FindWindow w)
		{
			w._LabelStatus.Text = text;
		}
		else if(!window._Form.IsDisposed) { window._ShowMessage(text); }

		if(beep) { SystemSounds.Beep.Play(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the localized texts.</summary>
	private void _UpdateTexts()
	{
		Text = (_ReplaceMode ? "rqoon:find.title.replace".LookUp("Replace") : "rqoon:find.title".LookUp("Find"));
		_LabelReplace.Text = "rqoon:find.replacewith".LookUp("Replace w&ith:");
		_CheckInSelection.Text = "rqoon:find.inselection".LookUp("In &selection");
		_ButtonReplace.Text = "rqoon:find.replace".LookUp("&Replace");
		_ButtonReplaceAll.Text = "rqoon:find.replaceall".LookUp("Replace &All");
		_LabelFind.Text = "rqoon:find.what".LookUp("Fi&nd what:");
		_LabelTargets.Text = "rqoon:find.lookin".LookUp("Look in:");
		_LabelOptions.Text = "rqoon:find.options".LookUp("Options:");
		_CheckMatchCase.Text = "rqoon:find.matchcase".LookUp("Match &case");
		_CheckWholeWord.Text = "rqoon:find.wholeword".LookUp("Match &whole word");
		_CheckRegularExpression.Text = "rqoon:find.regex".LookUp("Regular e&xpressions");
		_ButtonFindNext.Text = "rqoon:find.next".LookUp("&Find Next");
		_ButtonFindPrevious.Text = "rqoon:find.previous".LookUp("Find Pre&vious");
		_ButtonClose.Text = ((_Running is null) ? "rqoon:find.close".LookUp("Close") : "rqoon:find.stop".LookUp("Stop"));

		foreach((CheckBox Box, _SearchTargets Target) i in _CheckTargets)
		{
			i.Box.Text = i.Target switch
			{
				_SearchTargets.EDITOR => "rqoon:find.target.editor".LookUp("&Editor"),
				_SearchTargets.OUTPUT => "rqoon:find.target.output".LookUp("&Output"),
				_SearchTargets.TABLES => "rqoon:find.target.tables".LookUp("&Tables"),
				_SearchTargets.LOG => "rqoon:find.target.log".LookUp("Run &Log"),
				_SearchTargets.DEFINITIONS => "rqoon:find.target.definitions".LookUp("&Definitions"),
				_ => "rqoon:find.target.explorer".LookUp("Ex&plorer")
			};
		}
	}


	/// <summary>Sets the SQL window or table editor the window works on.</summary>
	/// <param name="window">SQL window.</param>
	private void _SetTarget(_ISearchWindow window)
	{
		if(_Target != window) { _LabelStatus.Text = string.Empty; }
		_Target = window;
		if(Owner != window._Form) { Owner = window._Form; }
		_UpdateTargets();

		_UpdateButtons();
	}


	/// <summary>Enables the check boxes of the parts that the window works on can search; in replace mode they are all disabled.</summary>
	private void _UpdateTargets()
	{
		_SearchTargets searchable = (_Target?._SearchableTargets ?? _SearchTargets.ALL);
		foreach((CheckBox Box, _SearchTargets Target) i in _CheckTargets) { i.Box.Enabled = ((!_ReplaceMode) && searchable.HasFlag(i.Target)); }
	}


	/// <summary>Switches between find mode and replace mode.</summary>
	/// <param name="replace">Determines if the window is in replace mode.</param>
	/// <remarks>In replace mode only the editor is searched; the parts to search cannot be chosen.</remarks>
	private void _SetMode(bool replace)
	{
		_ReplaceMode = replace;
		_LabelReplace.Visible = replace;
		_ComboReplace.Visible = replace;
		_CheckInSelection.Visible = replace;
		_ButtonReplace.Visible = replace;
		_ButtonReplaceAll.Visible = replace;
		_UpdateTargets();

		_UpdateTexts();
		_UpdateButtons();
	}


	/// <summary>Enables the buttons if there is a search text and the window works on a SQL window; while a search is running, the
	///          Close button stops it.</summary>
	/// <remarks>The buttons stay enabled while a search is running, so that the button that has been clicked keeps the focus; clicks
	///          are ignored meanwhile.</remarks>
	private void _UpdateButtons()
	{
		bool enabled = ((_Target is _ISearchWindow { _Form.IsDisposed: false }) && (_ComboFind.Text.Length > 0));

		_ButtonFindNext.Enabled = enabled;
		_ButtonFindPrevious.Enabled = enabled;
		_ButtonReplace.Enabled = enabled;
		_ButtonReplaceAll.Enabled = enabled;
		_ButtonClose.Text = ((_Running is null) ? "rqoon:find.close".LookUp("Close") : "rqoon:find.stop".LookUp("Stop"));
	}


	/// <summary>Fills the combo boxes with the recent search texts and replacements, keeping their texts.</summary>
	private void _FillHistory()
	{
		foreach((ComboBox combo, List<string> history) in new[] { (_ComboFind, _Settings._FindHistory), (_ComboReplace, _Settings._ReplaceHistory) })
		{
			string text = combo.Text;

			combo.BeginUpdate();
			combo.Items.Clear();
			combo.Items.AddRange(history.ToArray<object>());
			combo.EndUpdate();

			if(combo.Text != text) { combo.Text = text; }
		}
	}


	/// <summary>Takes over the search text and the replacement into the history.</summary>
	/// <returns>Returns the replacement.</returns>
	private string _TakeReplacement()
	{
		string rval = _ComboReplace.Text;

		_Settings._AddToHistory(_Settings._FindHistory, _ComboFind.Text);
		if(rval.Length > 0) { _Settings._AddToHistory(_Settings._ReplaceHistory, rval); }
		_FillHistory();

		return rval;
	}


	/// <summary>Places the window at the upper right of a SQL window.</summary>
	/// <param name="window">SQL window.</param>
	private void _PlaceNear(Form window)
	{
		int margin = LogicalToDeviceUnits(24);
		Size size = GetPreferredSize(Size.Empty);
		Location = new Point(Math.Max(window.Left, (window.Right - size.Width - margin)), (window.Top + LogicalToDeviceUnits(80)));
	}


	/// <summary>Searches the SQL window with the search text of the window.</summary>
	/// <param name="backward">Determines if the window is searched backwards.</param>
	private void _SearchTarget(bool backward)
	{
		if((_Target is not _ISearchWindow { _Form.IsDisposed: false } target) || (_ComboFind.Text.Length == 0)) return;
		_SearchAsync(target, _ComboFind.Text, backward, (_ReplaceMode ? target._ReplaceTargets : (_Settings._FindTargets & target._SearchableTargets))).Forget();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if the window is shown without being activated.</summary>
	protected override bool ShowWithoutActivation
	{
		get { return (!_Activating); }
	}


	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}


	/// <summary>Processes command keys: F3 and Shift+F3 search, Ctrl+F and Ctrl+H switch the mode.</summary>
	/// <param name="msg">Message.</param>
	/// <param name="keyData">Keys.</param>
	/// <returns>Returns TRUE if the key has been processed, otherwise returns FALSE.</returns>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		switch(keyData)
		{
			case Keys.F3:
			case (Keys.Shift | Keys.F3):
				if(_Target is _ISearchWindow { _Form.IsDisposed: false } target) { _FindNextAsync(target, (keyData != Keys.F3)).Forget("find: next"); }
				return true;
			case (Keys.Control | Keys.F):
			case (Keys.Control | Keys.H):
				_SetMode(keyData == (Keys.Control | Keys.H));
				_ComboFind.Focus();
				_ComboFind.SelectAll();
				return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}


	/// <summary>Window closing: closing by the user only hides the window.</summary>
	/// <param name="e">Event arguments.</param>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		base.OnFormClosing(e);

		_Running?.Cancel();
		if(e.CloseReason == CloseReason.UserClosing)
		{
			e.Cancel = true;
			Hide();
			_Settings._Save();
			return;
		}
		_ShownOnClose = Visible;
	}


	/// <summary>Window closed: if it has been closed together with its owner, it is shown again with the next SQL window.</summary>
	/// <param name="e">Event arguments.</param>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		if((e.CloseReason == CloseReason.FormOwnerClosing) && _ShownOnClose) { _ReopenPending = true; }
		Locale.LocaleChanged -= _Locale_LocaleChanged;
		_Settings._Save();

		base.OnFormClosed(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Language changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		_UpdateTexts();
	}


	/// <summary>Search text changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboFind_TextChanged(object? sender, EventArgs e)
	{
		_UpdateButtons();
	}


	/// <summary>Part to search or option changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Option_Changed(object? sender, EventArgs e)
	{
		if(_Initializing) return;

		_SearchTargets targets = _SearchTargets.NONE;
		foreach((CheckBox Box, _SearchTargets Target) i in _CheckTargets)
		{
			if(i.Box.Checked) { targets |= i.Target; }
		}
		_Settings._FindTargets = targets;
		_Settings._FindMatchCase = _CheckMatchCase.Checked;
		_Settings._FindWholeWord = _CheckWholeWord.Checked;
		_Settings._FindRegularExpression = _CheckRegularExpression.Checked;
		_Settings._FindInSelection = _CheckInSelection.Checked;
	}


	/// <summary>Find Next clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonFindNext_Click(object? sender, EventArgs e)
	{
		_SearchTarget(false);
	}


	/// <summary>Find Previous clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonFindPrevious_Click(object? sender, EventArgs e)
	{
		_SearchTarget(true);
	}


	/// <summary>Replace clicked: replaces the selection of the editor if it is a match and finds the next match.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonReplace_Click(object? sender, EventArgs e)
	{
		if((_Target is not _ISearchWindow { _Form.IsDisposed: false } target) || (_Running is not null) || (_ComboFind.Text.Length == 0)) return;

		string text = _ComboFind.Text;
		string replacement = _TakeReplacement();
		if(_CreateSearch(text, out string error) is not _TextSearch search)
		{
			_Report(target, error, true);
			return;
		}

		try
		{
			target._ReplaceCurrent(search, replacement);
		}
		catch(RegexMatchTimeoutException)
		{
			_Report(target, "rqoon:find.timeout".LookUp("The search took too long and has been cancelled."), true);
			return;
		}
		await _SearchAsync(target, text, false, target._ReplaceTargets);
	}


	/// <summary>Replace All clicked: replaces all matches in the editor, or in its selection, in one step that can be
	///          undone.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonReplaceAll_Click(object? sender, EventArgs e)
	{
		if((_Target is not _ISearchWindow { _Form.IsDisposed: false } target) || (_Running is not null) || (_ComboFind.Text.Length == 0)) return;

		string text = _ComboFind.Text;
		string replacement = _TakeReplacement();
		if(_CreateSearch(text, out string error) is not _TextSearch search)
		{
			_Report(target, error, true);
			return;
		}
		if(_CheckInSelection.Checked && (!target._HasReplaceSelection))
		{
			_Report(target, "rqoon:find.noselection".LookUp("Select the text to replace in first."), true);
			return;
		}

		try
		{
			int count = target._ReplaceAll(search, replacement, _CheckInSelection.Checked);
			if(count == 0)
			{
				_Report(target, "rqoon:find.notfound".LookUp("“$TEXT” was not found.", ("TEXT", text)), true);
			}
			else { _Report(target, "rqoon:find.replaced".LookUp("Occurrences replaced: $COUNT", ("COUNT", count)), false); }
		}
		catch(RegexMatchTimeoutException)
		{
			_Report(target, "rqoon:find.timeout".LookUp("The search took too long and has been cancelled."), true);
		}
	}


	/// <summary>Close clicked (or Escape pressed): stops the running search, otherwise hides the window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonClose_Click(object? sender, EventArgs e)
	{
		if(_Running is not null)
		{
			_Running.Cancel();
			return;
		}
		Close();
	}
}
