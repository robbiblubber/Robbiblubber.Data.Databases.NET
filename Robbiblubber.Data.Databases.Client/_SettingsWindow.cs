namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the settings window.</summary>
/// <remarks><para>A language or theme selected in the window is applied at once, so that the user sees the application in it. The
///          settings are saved when the window is closed with OK; otherwise the previous language and theme are restored. Changes made
///          in the theme editor are saved when the editor is closed with OK.</para>
///          <para>The syntax colors can be set separately for light and dark themes; a preview shows them in the current
///          theme.</para>
///          <para>Options of provider types (<see cref="DbProviderDescriptor.Options"/>) and plug-ins
///          (<see cref="PlugInHost.Options"/>) are shown on tabs after the tabs of rqoon: the options of the provider type of the
///          window the settings are opened from, and the options of plug-ins that apply to all connections or to that provider
///          type. They are validated and saved in <see cref="DbOptionsStore"/> when the window is closed with OK.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _SettingsWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Text of the preview; it shows every color slot.</summary>
	private const string _PREVIEW_TEXT = "-- Orders of a customer\n" +
										 "SELECT o.id, \"Order Date\", upper(c.name) AS name, CAST(o.total AS REAL)\n" +
										 "  FROM orders o JOIN customers c ON (c.id = o.customer_id)\n" +
										 " WHERE c.id = :customer AND o.total > 100.5;\n" +
										 "/transactions on\n" +
										 "SELECT ((1 + 2) * 3, 'Total', 'unterminated";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Values of the activation list, in the order of its items.</summary>
	private static readonly SqlResultActivation[] _Activations =
		[SqlResultActivation.DYNAMIC, SqlResultActivation.OUTPUT, SqlResultActivation.TABLE, SqlResultActivation.LOG];

	/// <summary>Values of the list of save questions, in the order of its items.</summary>
	private static readonly _SavePrompt[] _SavePrompts = [_SavePrompt.ALWAYS, _SavePrompt.FILES, _SavePrompt.NEVER];

	/// <summary>Keyword cases in the order of the combo box.</summary>
	private static readonly SqlKeywordCase[] _KeywordCases = [SqlKeywordCase.UPPER, SqlKeywordCase.LOWER, SqlKeywordCase.AS_TYPED];

	/// <summary>Color slots in the order of the combo box.</summary>
	private static readonly SqlEditorColorSlot[] _ColorSlots = Enum.GetValues<SqlEditorColorSlot>();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Language when the window was opened.</summary>
	private readonly Locale? _OriginalLocale;

	/// <summary>Theme when the window was opened.</summary>
	private readonly Theme _OriginalTheme;

	/// <summary>Syntax color overrides for light themes, indexed by color slot.</summary>
	private readonly Color[] _LightColors = (Color[]) _Settings._LightColors.Clone();

	/// <summary>Syntax color overrides for dark themes, indexed by color slot.</summary>
	private readonly Color[] _DarkColors = (Color[]) _Settings._DarkColors.Clone();

	/// <summary>Custom colors of the color dialog, NULL if it has not been shown.</summary>
	private Color[]? _CustomColors = null;

	/// <summary>Tabs of options: tab page, editor, options and the action that saves them.</summary>
	private readonly List<(TabPage Page, IOptionsEditor Editor, DbOptions Options, Action Save)> _OptionsTabs = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Key of the provider type of the window the settings are opened from, NULL for a window without
	///                           a connection; it determines which options are shown.</param>
	public _SettingsWindow(string? providerKey = null)
	{
		InitializeComponent();
		Icon = _Program._Icon;

		_OriginalLocale = Locale.Current;
		_SelectorLanguage.SelectedLocale = Locale.Current;
		_OriginalTheme = ThemeManager.Theme;
		_CheckAutoRefresh.Checked = _Settings._AutoRefresh;
		_CheckAutoUpdate.Checked = _Settings._AutoUpdate;
		_UpdateInstalledVersion();
		_CheckHighlight.Checked = _Settings._HighlightStatement;
		_CheckSyntax.Checked = _Settings._SyntaxHighlighting;
		_CheckBold.Checked = _Settings._BoldKeywords;
		_CheckBold.Enabled = _CheckSyntax.Checked;
		_CheckBraces.Checked = _Settings._MatchBraces;
		_FillSavePrompts();
		_ComboAskSave.SelectedIndex = Math.Max(0, Array.IndexOf(_SavePrompts, _Settings._AskSave));
		_NumberMaxRows.Value = Math.Clamp(_Settings._MaxRows, 0, (int) _NumberMaxRows.Maximum);
		_CheckEditShowData.Checked = _Settings._EditShowData;
		_CheckAlternatingRows.Checked = _Settings._AlternatingRows;
		_NumberHistoryLimit.Value = Math.Clamp(_Settings._HistoryLimit, 0, (int) _NumberHistoryLimit.Maximum);
		_CheckStopOnError.Checked = _Settings._StopOnError;
		_CheckReconnect.Checked = _Settings._AutoReconnect;
		_FillActivations();
		_ComboActivation.SelectedIndex = Math.Max(0, Array.IndexOf(_Activations, _Settings._Activation));
		_CheckEcho.Checked = _Settings._EchoStatements;
		_CheckSeparators.Checked = _Settings._ColumnSeparators;
		_CheckColumnNames.Checked = _Settings._ColumnNames;
		_CheckCompletionTyping.Checked = _Settings._CompletionOnTyping;
		_CheckCompletionSpace.Checked = _Settings._CompletionSpace;
		_CheckParameterHelp.Checked = _Settings._ParameterHelp;
		_FillKeywordCases();
		_ComboKeywordCase.SelectedIndex = Math.Max(0, Array.IndexOf(_KeywordCases, _Settings._KeywordCase));
		_InitPreview();
		_FillColorSlots();
		_ComboColorSlot.SelectedIndex = (int) SqlEditorColorSlot.KEYWORD;
		_CheckSyntax.CheckedChanged += _PreviewOption_CheckedChanged;
		_CheckBold.CheckedChanged += _PreviewOption_CheckedChanged;
		_CheckBraces.CheckedChanged += _PreviewOption_CheckedChanged;
		_CheckHighlight.CheckedChanged += _PreviewOption_CheckedChanged;
		_AddOptionsTabs(providerKey);
		Locale.LocaleChanged += _Locale_LocaleChanged;
		ThemeManager.ThemeChanged += _ThemeManager_ThemeChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the name of a color slot in the current language.</summary>
	/// <param name="slot">Color slot.</param>
	/// <returns>Returns the name.</returns>
	private static string _GetSlotName(SqlEditorColorSlot slot)
	{
		return slot switch
		{
			SqlEditorColorSlot.KEYWORD => "rqoon:settings.colors.keyword".LookUp("Keywords"),
			SqlEditorColorSlot.DATA_TYPE => "rqoon:settings.colors.datatype".LookUp("Data types"),
			SqlEditorColorSlot.FUNCTION => "rqoon:settings.colors.function".LookUp("Functions"),
			SqlEditorColorSlot.QUOTED_IDENTIFIER => "rqoon:settings.colors.quoted".LookUp("Quoted names"),
			SqlEditorColorSlot.STRING => "rqoon:settings.colors.string".LookUp("Strings"),
			SqlEditorColorSlot.NUMBER => "rqoon:settings.colors.number".LookUp("Numbers"),
			SqlEditorColorSlot.COMMENT => "rqoon:settings.colors.comment".LookUp("Comments"),
			SqlEditorColorSlot.PARAMETER => "rqoon:settings.colors.parameter".LookUp("Parameters"),
			SqlEditorColorSlot.OPERATOR => "rqoon:settings.colors.operator".LookUp("Operators and parentheses"),
			SqlEditorColorSlot.CLIENT_COMMAND => "rqoon:settings.colors.clientcommand".LookUp("Client commands"),
			SqlEditorColorSlot.ERROR => "rqoon:settings.colors.error".LookUp("Invalid text"),
			SqlEditorColorSlot.CURRENT_STATEMENT => "rqoon:settings.colors.statement".LookUp("Background of the current statement"),
			SqlEditorColorSlot.MATCHING_BRACE => "rqoon:settings.colors.matchingbrace".LookUp("Background of matching parentheses"),
			SqlEditorColorSlot.UNMATCHED_BRACE => "rqoon:settings.colors.unmatchedbrace".LookUp("Background of a parenthesis without partner"),
			_ => "rqoon:settings.colors.text".LookUp("Plain text and names")
		};
	}


	/// <summary>Gets the theme that provides the default colors for light or dark themes.</summary>
	/// <param name="dark">Determines if the theme for dark themes is returned.</param>
	/// <returns>Returns the current theme if it is of the given kind, otherwise the built-in light or dark theme.</returns>
	private static Theme _GetDefaultTheme(bool dark)
	{
		Theme rval = ThemeManager.Theme;
		return ((rval.IsDark == dark) ? rval : (dark ? Theme.DARK : Theme.LIGHT));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Adds a tab for options.</summary>
	/// <param name="text">Text of the tab.</param>
	/// <param name="options">Options.</param>
	/// <param name="editor">Editor.</param>
	/// <param name="save">Action that saves the options.</param>
	private void _AddOptionsTab(string text, DbOptions options, IOptionsEditor editor, Action save)
	{
		TabPage page = new() { Text = text, Padding = new(9), UseVisualStyleBackColor = true };

		editor.Control.Dock = DockStyle.Fill;
		editor.LoadFrom(options);
		page.Controls.Add(editor.Control);
		_TabMain.TabPages.Add(page);

		_OptionsTabs.Add((page, editor, options, save));
	}


	/// <summary>Adds the tabs for the options of a provider type and of the plug-ins.</summary>
	/// <param name="providerKey">Key of the provider type, NULL for none.</param>
	/// <remarks>Options of plug-ins that belong to another provider type are left out; options that cannot be shown are skipped, and the
	///          error is written to the error log.</remarks>
	private void _AddOptionsTabs(string? providerKey)
	{
		DbProviderDescriptor? descriptor = ((providerKey is null) ? null : DbProviders.Find(providerKey));
		DbOptions? options = descriptor?.Options;

		if((descriptor is not null) && (options is not null))
		{
			try
			{
				_AddOptionsTab((options.Text ?? descriptor.DisplayName), options, DbProviderVisuals.Find(descriptor.Key).CreateOptionsEditor(),
							   () => DbOptionsStore.Save(options, DbOptionsStore.PROVIDERS, descriptor.Key));
			}
			catch(Exception ex) { ErrorLog.Write(ex, "settings: options of provider " + descriptor.Key); }
		}

		foreach(PlugInOptions i in (_Program._Host?.Options ?? []))
		{
			if((i.ProviderKey is not null) && (!string.Equals(i.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase))) { continue; }

			try
			{
				_AddOptionsTab(i.Text, i.Options, _CreateOptionsEditor(i), i.Save);
			}
			catch(Exception ex) { ErrorLog.Write(ex, "settings: options " + i.Text); }
		}
	}


	/// <summary>Creates the editor of plug-in options: the editor of the plug-in, or the default editor if the plug-in has none or
	///          its editor cannot be created; then the plug-in gets a warning.</summary>
	/// <param name="options">Options.</param>
	/// <returns>Returns the editor.</returns>
	private static IOptionsEditor _CreateOptionsEditor(PlugInOptions options)
	{
		if(options.EditorFactory is null) { return new DefaultOptionsEditor(); }

		object? editor = null;
		try
		{
			editor = options.EditorFactory();
			if(editor is IOptionsEditor rval) { return rval; }

			options.Entry?.AddWarning("rqoon:plugins.editorinvalid".LookUp("The options \"$OPTIONS\" have no valid editor. The default editor is shown.", ("OPTIONS", options.Text)));
		}
		catch(Exception ex)
		{
			options.Entry?.AddWarning("rqoon:plugins.editorfailed".LookUp("The editor of the options \"$OPTIONS\" could not be created: $MESSAGE", ("OPTIONS", options.Text), ("MESSAGE", ex.Message)));
		}
		(editor as IDisposable)?.Dispose();
		return new DefaultOptionsEditor();
	}


	/// <summary>Validates the options on the tabs; for invalid options their tab is selected and the message is shown.</summary>
	/// <returns>Returns TRUE if all options are valid, otherwise returns FALSE.</returns>
	private bool _ValidateOptions()
	{
		foreach((TabPage Page, IOptionsEditor Editor, DbOptions Options, Action Save) i in _OptionsTabs)
		{
			if(i.Editor.ValidateInput(out string? message)) { continue; }

			_TabMain.SelectedTab = i.Page;
			ThemedMessageBox.Show(this, (message ?? string.Empty), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			return false;
		}
		return true;
	}


	/// <summary>Takes over and saves the options on the tabs; options that cannot be saved keep the new values until rqoon is
	///          closed, and the user is told.</summary>
	private void _SaveOptions()
	{
		foreach((TabPage Page, IOptionsEditor Editor, DbOptions Options, Action Save) i in _OptionsTabs)
		{
			i.Editor.SaveTo(i.Options);
			try
			{
				i.Save();
			}
			catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				ErrorLog.Write(ex, "settings: save options " + i.Page.Text);
				ThemedMessageBox.Show(this, "rqoon:options.savefailed".LookUp("The options \"$NAME\" could not be saved: $ERROR\n\nThey apply until rqoon is closed.",
																			   ("NAME", i.Page.Text), ("ERROR", ex.Message)),
									  "rqoon:app.name".LookUp("rqoon"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}
	}


	/// <summary>Fills the activation list with the texts of the current language; the selected item stays selected.</summary>
	private void _FillActivations()
	{
		int selected = _ComboActivation.SelectedIndex;

		_ComboActivation.BeginUpdate();
		_ComboActivation.Items.Clear();
		foreach(SqlResultActivation i in _Activations)
		{
			_ComboActivation.Items.Add(i switch
			{
				SqlResultActivation.OUTPUT => "rqoon:settings.activation.output".LookUp("Output"),
				SqlResultActivation.TABLE => "rqoon:settings.activation.table".LookUp("Data (run log if there are no data)"),
				SqlResultActivation.LOG => "rqoon:settings.activation.log".LookUp("Run log"),
				_ => "rqoon:settings.activation.dynamic".LookUp("Dynamic (output or run log if shown before, otherwise data)")
			});
		}
		_ComboActivation.EndUpdate();
		if(selected >= 0) { _ComboActivation.SelectedIndex = selected; }
	}


	/// <summary>Fills the list of color slots with the texts of the current language; the selected item stays selected.</summary>
	private void _FillColorSlots()
	{
		int selected = _ComboColorSlot.SelectedIndex;

		_ComboColorSlot.BeginUpdate();
		_ComboColorSlot.Items.Clear();
		foreach(SqlEditorColorSlot i in _ColorSlots) { _ComboColorSlot.Items.Add(_GetSlotName(i)); }
		_ComboColorSlot.EndUpdate();
		if(selected >= 0) { _ComboColorSlot.SelectedIndex = selected; }
	}


	/// <summary>Shows the installed version in the update group.</summary>
	private void _UpdateInstalledVersion()
	{
		Version version = (typeof(_Program).Assembly.GetName().Version ?? new Version(0, 0));
		_LabelInstalledVersion.Text = "rqoon:settings.update.version".LookUp("Installed version: $VERSION", ("VERSION", _Updater._Format(version)));
	}


	/// <summary>Initializes the preview.</summary>
	private void _InitPreview()
	{
		_Preview.Language = AnsiLanguage.Instance;
		_Preview.Text = _PREVIEW_TEXT;
		_Preview.SyntaxHighlighting = _CheckSyntax.Checked;
		_Preview.BoldKeywords = _CheckBold.Checked;
		_Preview.HighlightMatchingBraces = _CheckBraces.Checked;
		_Preview.HighlightCurrentStatement = _CheckHighlight.Checked;
		_Preview.Select(_Preview.Text.IndexOf("(c.id", StringComparison.Ordinal), 0);
	}


	/// <summary>Gets the selected color slot.</summary>
	/// <returns>Returns the color slot.</returns>
	private SqlEditorColorSlot _GetSelectedSlot()
	{
		return _ColorSlots[Math.Max(0, _ComboColorSlot.SelectedIndex)];
	}


	/// <summary>Gets the color that is shown for the selected slot in light or dark themes.</summary>
	/// <param name="dark">Determines if the color for dark themes is returned.</param>
	/// <returns>Returns the override if it is set, otherwise the default color.</returns>
	private Color _GetShownColor(bool dark)
	{
		SqlEditorColorSlot slot = _GetSelectedSlot();
		Color rval = (dark ? _DarkColors : _LightColors)[(int) slot];

		return (rval.IsEmpty ? _Preview.Colors.GetDefaultColor(slot, _GetDefaultTheme(dark)) : rval);
	}


	/// <summary>Updates the color controls and the preview.</summary>
	private void _UpdateColors()
	{
		SqlEditorColorSlot slot = _GetSelectedSlot();
		string def = "rqoon:settings.colors.default".LookUp("(default)");

		_LabelLightValue.Text = (_LightColors[(int) slot].IsEmpty ? def : _Settings._FormatColor(_LightColors[(int) slot]));
		_LabelDarkValue.Text = (_DarkColors[(int) slot].IsEmpty ? def : _Settings._FormatColor(_DarkColors[(int) slot]));
		_ButtonDefaultLight.Enabled = (!_LightColors[(int) slot].IsEmpty);
		_ButtonDefaultDark.Enabled = (!_DarkColors[(int) slot].IsEmpty);
		_ButtonResetColors.Enabled = (_LightColors.Any(m => !m.IsEmpty) || _DarkColors.Any(m => !m.IsEmpty));
		_SwatchLight.Invalidate();
		_SwatchDark.Invalidate();

		foreach(SqlEditorColorSlot i in _ColorSlots)
		{
			_Preview.Colors.SetThemeColor(i, false, _LightColors[(int) i]);
			_Preview.Colors.SetThemeColor(i, true, _DarkColors[(int) i]);
		}
	}


	/// <summary>Lets the user choose the color of the selected slot for light or dark themes.</summary>
	/// <param name="dark">Determines if the color for dark themes is chosen.</param>
	private void _ChangeColor(bool dark)
	{
		SqlEditorColorSlot slot = _GetSelectedSlot();
		string title = (dark ? "rqoon:settings.colors.dialogdark".LookUp("$ELEMENT (dark theme)", ("ELEMENT", _GetSlotName(slot)))
							 : "rqoon:settings.colors.dialoglight".LookUp("$ELEMENT (light theme)", ("ELEMENT", _GetSlotName(slot))));

		using ThemedColorDialog d = new() { Color = _GetShownColor(dark), Title = title };
		if(_CustomColors is not null) { d.CustomColors = _CustomColors; }
		if(d.ShowDialog(this) != DialogResult.OK) return;

		_CustomColors = d.CustomColors;
		(dark ? _DarkColors : _LightColors)[(int) slot] = Color.FromArgb(255, d.Color);
		_UpdateColors();
	}


	/// <summary>Removes the override of the selected slot for light or dark themes.</summary>
	/// <param name="dark">Determines if the override for dark themes is removed.</param>
	private void _ResetColor(bool dark)
	{
		(dark ? _DarkColors : _LightColors)[(int) _GetSelectedSlot()] = Color.Empty;
		_UpdateColors();
	}


	/// <summary>Fills the list of keyword cases with the texts of the current language; the selected item stays selected.</summary>
	private void _FillKeywordCases()
	{
		int selected = _ComboKeywordCase.SelectedIndex;

		_ComboKeywordCase.BeginUpdate();
		_ComboKeywordCase.Items.Clear();
		foreach(SqlKeywordCase i in _KeywordCases)
		{
			_ComboKeywordCase.Items.Add(i switch
			{
				SqlKeywordCase.LOWER => "rqoon:settings.keywordcase.lower".LookUp("Lower case (select)"),
				SqlKeywordCase.AS_TYPED => "rqoon:settings.keywordcase.typed".LookUp("As typed (lower case if typed in lower case)"),
				_ => "rqoon:settings.keywordcase.upper".LookUp("Upper case (SELECT)")
			});
		}
		_ComboKeywordCase.EndUpdate();
		if(selected >= 0) { _ComboKeywordCase.SelectedIndex = selected; }
	}


	/// <summary>Fills the list of save questions with the texts of the current language; the selected item stays selected.</summary>
	private void _FillSavePrompts()
	{
		int selected = _ComboAskSave.SelectedIndex;

		_ComboAskSave.BeginUpdate();
		_ComboAskSave.Items.Clear();
		foreach(_SavePrompt i in _SavePrompts)
		{
			_ComboAskSave.Items.Add(i switch
			{
				_SavePrompt.ALWAYS => "rqoon:settings.asksave.always".LookUp("Always"),
				_SavePrompt.NEVER => "rqoon:settings.asksave.never".LookUp("Never"),
				_ => "rqoon:settings.asksave.files".LookUp("Only for scripts with a file")
			});
		}
		_ComboAskSave.EndUpdate();
		if(selected >= 0) { _ComboAskSave.SelectedIndex = selected; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Restores the previous language and theme if the window has not been closed with OK.</summary>
	/// <param name="e">Event arguments.</param>
	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		if((DialogResult != DialogResult.OK) && (_OriginalLocale is not null) && (Locale.Current?.Key != _OriginalLocale.Key))
		{
			Locale.Current = _OriginalLocale;
		}
		if((DialogResult != DialogResult.OK) && (ThemeManager.Theme != _OriginalTheme) && ThemeManager.Themes.Contains(_OriginalTheme))
		{
			ThemeManager.Theme = _OriginalTheme;
			_Settings._SaveTheme();
		}
		Locale.LocaleChanged -= _Locale_LocaleChanged;
		ThemeManager.ThemeChanged -= _ThemeManager_ThemeChanged;
		foreach((TabPage Page, IOptionsEditor Editor, DbOptions Options, Action Save) i in _OptionsTabs) { i.Editor.Dispose(); }
		_OptionsTabs.Clear();
		base.OnFormClosed(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Language changed: the theme selector and the lists show their texts in the new language.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Locale_LocaleChanged(object? sender, EventArgs e)
	{
		_SelectorTheme.RefreshTexts();
		_FillSavePrompts();
		_FillActivations();
		_FillKeywordCases();
		_FillColorSlots();
		_UpdateColors();
		_UpdateInstalledVersion();
	}


	/// <summary>Theme changed: the default colors of the kind of the theme may have changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ThemeManager_ThemeChanged(object? sender, EventArgs e)
	{
		_SwatchLight.Invalidate();
		_SwatchDark.Invalidate();
	}


	/// <summary>OK clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(!_ValidateOptions())
		{
			DialogResult = DialogResult.None;
			return;
		}

		if((_SelectorLanguage.SelectedLocale is Locale l) && (l.Key != Locale.Current?.Key)) { Locale.Current = l; }
		_Settings._AutoRefresh = _CheckAutoRefresh.Checked;
		_Settings._AutoUpdate = _CheckAutoUpdate.Checked;
		_Settings._HighlightStatement = _CheckHighlight.Checked;
		_Settings._SyntaxHighlighting = _CheckSyntax.Checked;
		_Settings._BoldKeywords = _CheckBold.Checked;
		_Settings._MatchBraces = _CheckBraces.Checked;
		_Settings._AskSave = _SavePrompts[Math.Max(0, _ComboAskSave.SelectedIndex)];
		_Settings._MaxRows = (int) _NumberMaxRows.Value;
		_Settings._EditShowData = _CheckEditShowData.Checked;
		_Settings._AlternatingRows = _CheckAlternatingRows.Checked;
		_Settings._HistoryLimit = (int) _NumberHistoryLimit.Value;
		_Settings._StopOnError = _CheckStopOnError.Checked;
		_Settings._AutoReconnect = _CheckReconnect.Checked;
		_Settings._Activation = _Activations[Math.Max(0, _ComboActivation.SelectedIndex)];
		_Settings._EchoStatements = _CheckEcho.Checked;
		_Settings._ColumnSeparators = _CheckSeparators.Checked;
		_Settings._ColumnNames = _CheckColumnNames.Checked;
		_Settings._CompletionOnTyping = _CheckCompletionTyping.Checked;
		_Settings._CompletionSpace = _CheckCompletionSpace.Checked;
		_Settings._ParameterHelp = _CheckParameterHelp.Checked;
		_Settings._KeywordCase = _KeywordCases[Math.Max(0, _ComboKeywordCase.SelectedIndex)];
		Array.Copy(_LightColors, _Settings._LightColors, _LightColors.Length);
		Array.Copy(_DarkColors, _Settings._DarkColors, _DarkColors.Length);
		_Settings._Save();
		_SaveOptions();

		foreach(_SqlWindow i in _Program._SqlWindows) { i._ApplySettings(); }
	}


	/// <summary>Handles the Click event of the update check button: checks for updates and shows the result.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCheckUpdates_Click(object? sender, EventArgs e)
	{
		_Updater._CheckNow(this, false);
	}


	/// <summary>Handles the CheckedChanged event of the syntax check box: bold keywords need syntax colors.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckSyntax_CheckedChanged(object? sender, EventArgs e)
	{
		_CheckBold.Enabled = _CheckSyntax.Checked;
	}


	/// <summary>Handles the CheckedChanged event of the check boxes that the preview shows.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _PreviewOption_CheckedChanged(object? sender, EventArgs e)
	{
		_Preview.SyntaxHighlighting = _CheckSyntax.Checked;
		_Preview.BoldKeywords = _CheckBold.Checked;
		_Preview.HighlightMatchingBraces = _CheckBraces.Checked;
		_Preview.HighlightCurrentStatement = _CheckHighlight.Checked;
	}


	/// <summary>Element selected.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboColorSlot_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_UpdateColors();
	}


	/// <summary>Paints a color swatch.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Swatch_Paint(object? sender, PaintEventArgs e)
	{
		if(sender is not Control c) return;

		Rectangle r = new(0, 0, c.Width - 1, c.Height - 1);
		using(SolidBrush b = new(_GetShownColor(c == _SwatchDark))) { e.Graphics.FillRectangle(b, r); }
		using(Pen p = new(ThemeManager.GetTheme(c)[ThemeColor.FIELD_BORDER])) { e.Graphics.DrawRectangle(p, r); }
	}


	/// <summary>Change clicked for light themes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonChangeLight_Click(object? sender, EventArgs e)
	{
		_ChangeColor(false);
	}


	/// <summary>Change clicked for dark themes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonChangeDark_Click(object? sender, EventArgs e)
	{
		_ChangeColor(true);
	}


	/// <summary>Default clicked for light themes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDefaultLight_Click(object? sender, EventArgs e)
	{
		_ResetColor(false);
	}


	/// <summary>Default clicked for dark themes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDefaultDark_Click(object? sender, EventArgs e)
	{
		_ResetColor(true);
	}


	/// <summary>Reset all clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonResetColors_Click(object? sender, EventArgs e)
	{
		Array.Clear(_LightColors);
		Array.Clear(_DarkColors);
		_UpdateColors();
	}
}
