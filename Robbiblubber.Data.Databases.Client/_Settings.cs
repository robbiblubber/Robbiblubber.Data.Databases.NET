namespace Robbiblubber.Data.Databases.Client;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.History;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class keeps the settings of the application.</summary>
/// <remarks><para>The settings are saved in the user configuration directory: the language and the view options in
///          <c>rqoon.settings</c>, the themes in <c>rqoon.themes</c>, the window layouts in <c>rqoon.layout</c> and the recent
///          scripts in <c>rqoon.recent</c> and the usage of auto completion items in <c>rqoon.usage</c>. The update options are
///          kept in <c>rqoon.settings</c> too.</para>
///          <para>The view options are taken over from the window in which they have been changed last and apply to new
///          windows.</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _Settings
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Maximum number of entries in the search history.</summary>
	internal const int _HISTORY_SIZE = 10;

	/// <summary>Time after a change of the zoom factors until they are saved, in milliseconds.</summary>
	internal const int _ZOOM_SAVE_DELAY = 1500;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Timer that saves the settings after the zoom factors have changed, NULL until they change.</summary>
	private static System.Windows.Forms.Timer? _ZoomSaveTimer = null;

	/// <summary>Errors that occurred while loading the settings and the themes.</summary>
	private static readonly List<_LoadFailure> _Failures = [];

	/// <summary>Determines if the settings file could not be read; then it is not overwritten.</summary>
	private static bool _Unreadable = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static events                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when a zoom factor has changed (<see cref="_SetZoom"/>); all windows apply them.</summary>
	internal static event EventHandler? _ZoomChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the file name of the settings file.</summary>
	internal static string _FileName
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "rqoon.settings"); }
	}


	/// <summary>Gets the file name of the theme file.</summary>
	internal static string _ThemeFileName
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "rqoon.themes"); }
	}


	/// <summary>Gets the file name of the recent list file.</summary>
	internal static string _RecentFileName
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "rqoon.recent"); }
	}


	/// <summary>Gets the file name of the auto completion usage file.</summary>
	internal static string _UsageFileName
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "rqoon.usage"); }
	}


	/// <summary>Gets the file name of the window layout file.</summary>
	internal static string _LayoutFileName
	{
		get { return Path.Combine(PathOp.UserConfigurationPath, "rqoon.layout"); }
	}


	/// <summary>Gets if a language has been saved; otherwise the application follows the user interface language of
	///          Windows.</summary>
	internal static bool _HasLocale
	{
		get; private set;
	}


	/// <summary>Gets or sets if SQL windows show the catalog explorer.</summary>
	internal static bool _ShowExplorer
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if SQL windows show the sidebar (explorer and docked panels) on the right.</summary>
	internal static bool _SidebarRight
	{
		get; set;
	}


	/// <summary>Gets or sets the width of the sidebar of SQL windows, in logical units (96 DPI).</summary>
	internal static int _SidebarWidth
	{
		get; set;
	} = 260;


	/// <summary>Gets or sets if SQL windows show the history tab.</summary>
	internal static bool _ShowHistory
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if SQL windows show the favorites tab.</summary>
	internal static bool _ShowFavorites
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if SQL windows show the bind variables tab.</summary>
	internal static bool _ShowBindVariables
	{
		get; set;
	} = true;


	/// <summary>Gets or sets when SQL windows ask for the values of bind variables before executing.</summary>
	internal static _BindAsk _AskBind
	{
		get; set;
	} = _BindAsk.MISSING;


	/// <summary>Gets or sets the maximum number of history entries per connection, 0 for no limit.</summary>
	internal static int _HistoryLimit
	{
		get; set;
	} = SqlHistory.DEFAULT_MAX_COUNT;


	/// <summary>Gets or sets if the catalog explorer shows system objects.</summary>
	internal static bool _ShowSystemObjects
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the catalog explorer shows the data types of columns.</summary>
	internal static bool _ShowDataTypes
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the SQL editor highlights the statement at the cursor.</summary>
	internal static bool _HighlightStatement
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the SQL editor and the definitions color the syntax.</summary>
	internal static bool _SyntaxHighlighting
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if keywords are bold in the SQL editor and the definitions.</summary>
	internal static bool _BoldKeywords
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the SQL editor highlights the parenthesis at the cursor and its partner.</summary>
	internal static bool _MatchBraces
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if auto completion starts while typing; otherwise it starts with Ctrl+Space only.</summary>
	internal static bool _CompletionOnTyping
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if Space accepts the selected auto completion item.</summary>
	internal static bool _CompletionSpace
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the parameter help is shown in calls.</summary>
	internal static bool _ParameterHelp
	{
		get; set;
	} = true;


	/// <summary>Gets or sets how auto completion inserts keywords, built-in functions and data types.</summary>
	internal static SqlKeywordCase _KeywordCase
	{
		get; set;
	} = SqlKeywordCase.UPPER;


	/// <summary>Gets the syntax color overrides for light themes, indexed by <see cref="SqlEditorColorSlot"/>;
	///          <see cref="Color.Empty"/> uses the default color.</summary>
	internal static Color[] _LightColors
	{
		get;
	} = new Color[Enum.GetValues<SqlEditorColorSlot>().Length];


	/// <summary>Gets the syntax color overrides for dark themes, indexed by <see cref="SqlEditorColorSlot"/>;
	///          <see cref="Color.Empty"/> uses the default color.</summary>
	internal static Color[] _DarkColors
	{
		get;
	} = new Color[Enum.GetValues<SqlEditorColorSlot>().Length];


	/// <summary>Gets the usage history of auto completion, shared by all editors.</summary>
	internal static AutoCompletionUsageHistory _CompletionUsage
	{
		get;
	} = new();


	/// <summary>Gets or sets the maximum number of rows read per result, 0 for all rows.</summary>
	internal static int _MaxRows
	{
		get; set;
	} = 1000;


	/// <summary>Gets or sets if Show Data in the explorer edits the data at once, where the result can be edited.</summary>
	internal static bool _EditShowData
	{
		get; set;
	} = false;


	/// <summary>Gets the zoom factor of the script editors; <see cref="_SetZoom"/> changes it.</summary>
	internal static float _ScriptZoom
	{
		get; private set;
	} = 1f;


	/// <summary>Gets the zoom factor of the text output and the definitions; <see cref="_SetZoom"/> changes it.</summary>
	internal static float _OutputZoom
	{
		get; private set;
	} = 1f;


	/// <summary>Gets the zoom factor of the result tables; <see cref="_SetZoom"/> changes it.</summary>
	internal static float _TableZoom
	{
		get; private set;
	} = 1f;


	/// <summary>Gets or sets if every second row of the result tables has a slightly different background.</summary>
	internal static bool _AlternatingRows
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the execution of a script stops at the first error.</summary>
	internal static bool _StopOnError
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the explorers of the SQL windows with the same connection are refreshed after successful DDL
	///          statements.</summary>
	/// <remarks>DDL statements in a transaction refresh the explorers when the transaction ends.</remarks>
	internal static bool _AutoRefresh
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if a SQL window reconnects without asking when a script is executed while it is disconnected.</summary>
	internal static bool _AutoReconnect
	{
		get; set;
	} = false;


	/// <summary>Gets or sets for which scripts with unsaved changes the user is asked to save them before they are closed.</summary>
	internal static _SavePrompt _AskSave
	{
		get; set;
	} = _SavePrompt.FILES;


	/// <summary>Gets or sets which tab of the results is shown after a script has been executed.</summary>
	internal static SqlResultActivation _Activation
	{
		get; set;
	} = SqlResultActivation.DYNAMIC;


	/// <summary>Gets or sets if the output writes every statement before its results.</summary>
	internal static bool _EchoStatements
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the output separates the columns of tables with vertical lines.</summary>
	internal static bool _ColumnSeparators
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the output writes the column names of tables.</summary>
	internal static bool _ColumnNames
	{
		get; set;
	} = true;


	/// <summary>Gets the recent search texts, the latest first.</summary>
	internal static List<string> _FindHistory
	{
		get;
	} = new();


	/// <summary>Gets the keys of the expanded files and folders of the connection dialog
	///          (<see cref="Controls.ConnectionTreeView.ExpandedKeys"/>).</summary>
	internal static List<string> _ConnectionsExpanded
	{
		get;
	} = new();


	/// <summary>Gets the saved states of the plug-in panels by key.</summary>
	internal static Dictionary<string, _PanelSettings> _Panels
	{
		get;
	} = new(StringComparer.OrdinalIgnoreCase);


	/// <summary>Gets the recent replacements, the latest first.</summary>
	internal static List<string> _ReplaceHistory
	{
		get;
	} = new();


	/// <summary>Gets or sets the parts of SQL windows that are searched.</summary>
	internal static _SearchTargets _FindTargets
	{
		get; set;
	} = _SearchTargets.EDITOR;


	/// <summary>Gets or sets if searches distinguish upper and lower case.</summary>
	internal static bool _FindMatchCase
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if searches find whole words only.</summary>
	internal static bool _FindWholeWord
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if search texts are regular expressions.</summary>
	internal static bool _FindRegularExpression
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if Replace All replaces in the selection only.</summary>
	internal static bool _FindInSelection
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if updates are installed without asking (see <see cref="_Updater"/>).</summary>
	internal static bool _AutoUpdate
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if an update has been found while windows were open; it is installed at the next start if updates
	///          are installed automatically.</summary>
	internal static bool _UpdatePending
	{
		get; set;
	} = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Limits a zoom factor read from the settings file to 0.5 to 4 and rounds it to tenths.</summary>
	/// <param name="zoom">Zoom factor.</param>
	/// <returns>Returns the zoom factor, 1 for an invalid value.</returns>
	private static float _ClampZoom(double zoom)
	{
		return (float) Math.Round(Math.Clamp((double.IsFinite(zoom) ? zoom : 1.0), 0.5, 4.0), 1);
	}


	/// <summary>Handles the Tick event of the timer that saves the zoom factors.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _ZoomSaveTimer_Tick(object? sender, EventArgs e)
	{
		_ZoomSaveTimer?.Stop();
		_Save();
	}


	/// <summary>Gets the key of a syntax color in the settings file.</summary>
	/// <param name="slot">Color slot.</param>
	/// <param name="dark">Determines if the key of the color for dark themes is returned.</param>
	/// <returns>Returns the key.</returns>
	private static string _GetColorKey(SqlEditorColorSlot slot, bool dark)
	{
		return ("colors/" + (dark ? "dark/" : "light/") + slot.ToString().Replace("_", "").ToLowerInvariant());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Changes zoom factors: all windows apply them (<see cref="_ZoomChanged"/>), and they are saved shortly after the
	///          last change.</summary>
	/// <param name="script">Zoom factor of the script editors, NULL to keep it.</param>
	/// <param name="output">Zoom factor of the text output, NULL to keep it.</param>
	/// <param name="tables">Zoom factor of the result tables, NULL to keep it.</param>
	/// <param name="save">Determines if the settings are saved.</param>
	internal static void _SetZoom(float? script = null, float? output = null, float? tables = null, bool save = true)
	{
		bool changed = false;
		if((script is float s) && ((s = _ClampZoom(s)) != _ScriptZoom)) { _ScriptZoom = s; changed = true; }
		if((output is float o) && ((o = _ClampZoom(o)) != _OutputZoom)) { _OutputZoom = o; changed = true; }
		if((tables is float t) && ((t = _ClampZoom(t)) != _TableZoom)) { _TableZoom = t; changed = true; }
		if(!changed) return;

		_ZoomChanged?.Invoke(null, EventArgs.Empty);
		if(!save) return;

		if(_ZoomSaveTimer is null)
		{
			_ZoomSaveTimer = new() { Interval = _ZOOM_SAVE_DELAY };
			_ZoomSaveTimer.Tick += _ZoomSaveTimer_Tick;
		}
		_ZoomSaveTimer.Stop();
		_ZoomSaveTimer.Start();
	}


	/// <summary>Adds an entry to a history list.</summary>
	/// <param name="history">History list.</param>
	/// <param name="value">Entry.</param>
	/// <remarks>The entry is moved to the top of the list; the list is limited to <see cref="_HISTORY_SIZE"/> entries.</remarks>
	internal static void _AddToHistory(List<string> history, string value)
	{
		history.Remove(value);
		history.Insert(0, value);
		if(history.Count > _HISTORY_SIZE) { history.RemoveRange(_HISTORY_SIZE, (history.Count - _HISTORY_SIZE)); }
	}


	/// <summary>Applies the syntax color overrides to a color table.</summary>
	/// <param name="colors">Color table.</param>
	internal static void _ApplyColors(SqlEditorColors colors)
	{
		foreach(SqlEditorColorSlot i in Enum.GetValues<SqlEditorColorSlot>())
		{
			colors.SetThemeColor(i, false, _LightColors[(int) i]);
			colors.SetThemeColor(i, true, _DarkColors[(int) i]);
		}
	}


	/// <summary>Parses a color in the form <c>#RRGGBB</c>.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the color, <see cref="Color.Empty"/> if the text is no color.</returns>
	internal static Color _ParseColor(string? text)
	{
		text = text?.Trim();
		if((text is null) || (text.Length != 7) || (text[0] != '#')) { return Color.Empty; }
		if(!int.TryParse(text.AsSpan(1), NumberStyles.HexNumber, null, out int rgb)) { return Color.Empty; }

		return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
	}


	/// <summary>Formats a color in the form <c>#RRGGBB</c>.</summary>
	/// <param name="color">Color.</param>
	/// <returns>Returns the text, an empty string for <see cref="Color.Empty"/>.</returns>
	internal static string _FormatColor(Color color)
	{
		return (color.IsEmpty ? "" : $"#{color.R:X2}{color.G:X2}{color.B:X2}");
	}


	/// <summary>Gets the saved state of a plug-in panel; a state is created if there is none.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <returns>Returns the state.</returns>
	internal static _PanelSettings _GetPanel(string key)
	{
		if(!_Panels.TryGetValue(key, out _PanelSettings? rval)) { _Panels[key] = rval = new(); }
		return rval;
	}


	/// <summary>Loads the settings and the themes.</summary>
	/// <remarks>Missing values keep their defaults. Errors are written to the error log; errors of the settings and the themes are
	///          kept for <see cref="_GetLoadFailures"/>. A settings file that exists but cannot be read is not overwritten by
	///          <see cref="_Save"/> in this session.</remarks>
	internal static void _Load()
	{
		_Failures.Clear();
		_Unreadable = false;
		try
		{
			ThemeManager.Load(new SharedThemeStore(null, _ThemeFileName));
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "settings: load themes");
			_Failures.Add(new(true, ex));
		}

		try
		{
			if(File.Exists(_UsageFileName)) { _CompletionUsage.Import(File.ReadAllText(_UsageFileName)); }
		}
		catch(Exception ex) { ErrorLog.Write(ex, "settings: load completion usage"); }

		try
		{
			if(!File.Exists(_FileName)) return;

			DdnElement cfg = Ddn.Open(_FileName);
			string? key = cfg["locale"].Value;
			if((!string.IsNullOrWhiteSpace(key)) && Locale.Locales.TryGet(key, out Locale? l)) {
				Locale.Current = l;
				_HasLocale = true;
			}

			_ShowExplorer = cfg.Get("view/explorer", true);
			_SidebarRight = cfg.Get("view/sidebarright", false);
			_SidebarWidth = Math.Max(80, cfg.Get("view/sidebarwidth", 260));
			_ShowHistory = cfg.Get("view/history", true);
			_ShowFavorites = cfg.Get("view/favorites", true);
			_ShowBindVariables = cfg.Get("view/bind", true);
			string bind = cfg.Get("bind/ask", nameof(_BindAsk.MISSING));
			_AskBind = ((Enum.TryParse(bind, true, out _BindAsk b) && Enum.IsDefined(b)) ? b : _BindAsk.MISSING);
			_HistoryLimit = Math.Max(0, cfg.Get("history/limit", SqlHistory.DEFAULT_MAX_COUNT));
			_ShowSystemObjects = cfg.Get("view/system", true);
			_ShowDataTypes = cfg.Get("view/types", true);
			_AutoRefresh = cfg.Get("explorer/autorefresh", true);
			_HighlightStatement = cfg.Get("editor/highlight", true);
			_SyntaxHighlighting = cfg.Get("editor/syntax", true);
			_BoldKeywords = cfg.Get("editor/bold", false);
			_MatchBraces = cfg.Get("editor/braces", true);
			_CompletionOnTyping = cfg.Get("completion/typing", true);
			_CompletionSpace = cfg.Get("completion/space", true);
			_ParameterHelp = cfg.Get("completion/parameterhelp", true);
			string keywordCase = cfg.Get("completion/keywordcase", nameof(SqlKeywordCase.UPPER));
			_KeywordCase = ((Enum.TryParse(keywordCase, true, out SqlKeywordCase k) && Enum.IsDefined(k)) ? k : SqlKeywordCase.UPPER);
			string ask = cfg.Get("editor/asksave", nameof(_SavePrompt.FILES));
			_AskSave = ((Enum.TryParse(ask, true, out _SavePrompt s) && Enum.IsDefined(s)) ? s : _SavePrompt.FILES);
			_MaxRows = Math.Max(0, cfg.Get("results/maxrows", 1000));
			_EditShowData = cfg.Get("results/editshowdata", false);
			_AlternatingRows = cfg.Get("results/alternatingrows", false);
			_StopOnError = cfg.Get("query/stoponerror", true);
			_AutoReconnect = cfg.Get("query/autoreconnect", false);
			string activation = cfg.Get("query/activation", nameof(SqlResultActivation.DYNAMIC));
			_Activation = ((Enum.TryParse(activation, true, out SqlResultActivation a) && Enum.IsDefined(a)) ? a : SqlResultActivation.DYNAMIC);
			_EchoStatements = cfg.Get("output/echo", true);
			_ColumnSeparators = cfg.Get("output/separators", true);
			_ColumnNames = cfg.Get("output/columnnames", true);
			_ScriptZoom = _ClampZoom(cfg.Get("zoom/script", 1.0));
			_OutputZoom = _ClampZoom(cfg.Get("zoom/output", 1.0));
			_TableZoom = _ClampZoom(cfg.Get("zoom/tables", 1.0));
			_FindHistory.Clear();
			_FindHistory.AddRange(cfg.Get<string[]>("find/history", []).Where(m => !string.IsNullOrEmpty(m)).Take(_HISTORY_SIZE));
			_FindTargets = (((_SearchTargets) cfg.Get("find/targets", (int) _SearchTargets.EDITOR)) & _SearchTargets.ALL);
			_FindMatchCase = cfg.Get("find/case", false);
			_FindWholeWord = cfg.Get("find/word", false);
			_FindRegularExpression = cfg.Get("find/regex", false);
			_ReplaceHistory.Clear();
			_ReplaceHistory.AddRange(cfg.Get<string[]>("find/replace", []).Where(m => !string.IsNullOrEmpty(m)).Take(_HISTORY_SIZE));
			_FindInSelection = cfg.Get("find/selection", false);
			_AutoUpdate = cfg.Get("update/auto", false);
			_UpdatePending = cfg.Get("update/pending", false);
			_ConnectionsExpanded.Clear();
			_ConnectionsExpanded.AddRange(cfg.Get<string[]>("connections/expanded", []).Where(m => !string.IsNullOrEmpty(m)));
			_Panels.Clear();
			foreach(DdnElement i in cfg["panels"].Sections) { _Panels[i.Name] = _PanelSettings._Read(i); }
			foreach(SqlEditorColorSlot i in Enum.GetValues<SqlEditorColorSlot>())
			{
				_LightColors[(int) i] = _ParseColor(cfg.Get(_GetColorKey(i, false), ""));
				_DarkColors[(int) i] = _ParseColor(cfg.Get(_GetColorKey(i, true), ""));
			}
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "settings: load");
			_Failures.Add(new(false, ex));
			_Unreadable = File.Exists(_FileName);
		}
	}


	/// <summary>Gets the errors that occurred in the last <see cref="_Load"/>.</summary>
	/// <returns>Returns the errors; they are shown once the language is known.</returns>
	internal static IReadOnlyList<_LoadFailure> _GetLoadFailures()
	{
		return _Failures.ToArray();
	}


	/// <summary>Saves the usage history of auto completion.</summary>
	/// <remarks>Errors are written to the error log.</remarks>
	internal static void _SaveUsage()
	{
		try
		{
			File.WriteAllText(_UsageFileName, _CompletionUsage.Export());
		}
		catch(Exception ex) { ErrorLog.Write(ex, "settings: save completion usage"); }
	}


	/// <summary>Saves the themes.</summary>
	/// <remarks>Errors are written to the error log, and a warning is shown once per session.</remarks>
	internal static void _SaveTheme()
	{
		try
		{
			ThemeManager.Save();
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "settings: save themes");
			_Program._WarnOnce("themes.save", "rqoon:themes.savefailed".LookUp("The themes could not be saved: $ERROR", ("ERROR", ex.Message)));
		}
	}


	/// <summary>Saves the settings and the themes.</summary>
	/// <remarks>Errors are written to the error log, and a warning is shown once per session. The settings are not saved if the
	///          settings file could not be read (see <see cref="_Load"/>), so that it is not overwritten with the defaults.</remarks>
	internal static void _Save()
	{
		_SaveTheme();
		if(_Unreadable) return;

		try
		{
			DdnElement cfg = Ddn.Open(_FileName, true);
			cfg.Set("locale", Locale.Current?.Key);
			cfg.Set("view/explorer", _ShowExplorer);
			cfg.Set("view/sidebarright", _SidebarRight);
			cfg.Set("view/sidebarwidth", _SidebarWidth);
			cfg.Set("view/history", _ShowHistory);
			cfg.Set("view/favorites", _ShowFavorites);
			cfg.Set("view/bind", _ShowBindVariables);
			cfg.Set("bind/ask", _AskBind.ToString());
			cfg.Set("history/limit", _HistoryLimit);
			cfg.Set("view/system", _ShowSystemObjects);
			cfg.Set("view/types", _ShowDataTypes);
			cfg.Set("explorer/autorefresh", _AutoRefresh);
			cfg.Set("editor/highlight", _HighlightStatement);
			cfg.Set("editor/syntax", _SyntaxHighlighting);
			cfg.Set("editor/bold", _BoldKeywords);
			cfg.Set("editor/braces", _MatchBraces);
			cfg.Set("completion/typing", _CompletionOnTyping);
			cfg.Set("completion/space", _CompletionSpace);
			cfg.Set("completion/parameterhelp", _ParameterHelp);
			cfg.Set("completion/keywordcase", _KeywordCase.ToString());
			cfg.Set("editor/asksave", _AskSave.ToString());
			cfg.Set("results/maxrows", _MaxRows);
			cfg.Set("results/editshowdata", _EditShowData);
			cfg.Set("results/alternatingrows", _AlternatingRows);
			cfg.Set("query/stoponerror", _StopOnError);
			cfg.Set("query/autoreconnect", _AutoReconnect);
			cfg.Set("query/activation", _Activation.ToString());
			cfg.Set("output/echo", _EchoStatements);
			cfg.Set("output/separators", _ColumnSeparators);
			cfg.Set("output/columnnames", _ColumnNames);
			cfg.Set("zoom/script", Math.Round((double) _ScriptZoom, 1));
			cfg.Set("zoom/output", Math.Round((double) _OutputZoom, 1));
			cfg.Set("zoom/tables", Math.Round((double) _TableZoom, 1));
			cfg.Set("find/history", _FindHistory);
			cfg.Set("find/targets", (int) _FindTargets);
			cfg.Set("find/case", _FindMatchCase);
			cfg.Set("find/word", _FindWholeWord);
			cfg.Set("find/regex", _FindRegularExpression);
			cfg.Set("find/replace", _ReplaceHistory);
			cfg.Set("find/selection", _FindInSelection);
			cfg.Set("update/auto", _AutoUpdate);
			cfg.Set("update/pending", _UpdatePending);
			cfg.Set("connections/expanded", _ConnectionsExpanded);
			cfg.Remove("panels");
			foreach(KeyValuePair<string, _PanelSettings> i in _Panels) { i.Value._Write(cfg["panels"].Element(i.Key)); }
			foreach(SqlEditorColorSlot i in Enum.GetValues<SqlEditorColorSlot>())
			{
				cfg.Set(_GetColorKey(i, false), _FormatColor(_LightColors[(int) i]));
				cfg.Set(_GetColorKey(i, true), _FormatColor(_DarkColors[(int) i]));
			}
			cfg.Save(_FileName);
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "settings: save");
			_Program._WarnOnce("settings.save", "rqoon:settings.savefailed".LookUp("The settings could not be saved: $ERROR", ("ERROR", ex.Message)));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _LoadFailure                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This record describes an error that occurred while loading the settings or the themes.</summary>
	/// <param name="Themes">Determines if the error occurred while loading the themes; otherwise the settings.</param>
	/// <param name="Error">Error.</param>
	internal sealed record _LoadFailure(bool Themes, Exception Error);
}
