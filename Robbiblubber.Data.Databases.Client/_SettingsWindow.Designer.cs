namespace Robbiblubber.Data.Databases.Client;

using Robbiblubber.Data.Databases.Controls;

partial class _SettingsWindow
{
	/// <summary>
	/// Required designer variable.
	/// </summary>
	private System.ComponentModel.IContainer components = null;

	/// <summary>
	/// Clean up any resources being used.
	/// </summary>
	/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (components != null))
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	#region Windows Form Designer generated code

	/// <summary>
	/// Required method for Designer support - do not modify
	/// the contents of this method with the code editor.
	/// </summary>
	private void InitializeComponent()
	{
		components = new System.ComponentModel.Container();
		_Locale = new Robbiblubber.Localization.Controls.LocaleProvider(components);
		_ThemeProvider = new Robbiblubber.Spellbook.Controls.Themes.ThemeProvider(components);
		_PageEnvironment = new TabPage();
		_GroupExplorer = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckAutoRefresh = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_GroupUpdates = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckAutoUpdate = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_LabelInstalledVersion = new Label();
		_ButtonCheckUpdates = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_GroupTheme = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_LabelTheme = new Label();
		_SelectorTheme = new Robbiblubber.Spellbook.Controls.Themes.ThemeSelector();
		_GroupLanguages = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_LabelLanguage = new Label();
		_SelectorLanguage = new Robbiblubber.Localization.Controls.LocaleSelector();
		_ButtonOK = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_ButtonCancel = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_TabMain = new Robbiblubber.Spellbook.Controls.ThemedTabControl();
		_PageEditor = new TabPage();
		_GroupEditor = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckHighlight = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckSyntax = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckBold = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckBraces = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_LabelAskSave = new Label();
		_ComboAskSave = new ComboBox();
		_GroupResults = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_LabelMaxRows = new Label();
		_NumberMaxRows = new NumericUpDown();
		_GroupExecution = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckStopOnError = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckReconnect = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_PageExecution = new TabPage();
		_GroupAfterRun = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_GroupHistory = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_LabelHistoryLimit = new Label();
		_NumberHistoryLimit = new NumericUpDown();
		_LabelActivation = new Label();
		_ComboActivation = new ComboBox();
		_PageOutput = new TabPage();
		_PageCompletion = new TabPage();
		_GroupCompletion = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckCompletionTyping = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckParameterHelp = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckCompletionSpace = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_LabelKeywordCase = new Label();
		_ComboKeywordCase = new ComboBox();
		_GroupOutput = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_CheckEcho = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckSeparators = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckColumnNames = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckEditShowData = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_CheckAlternatingRows = new Robbiblubber.Spellbook.Controls.ThemedCheckBox();
		_PageColors = new TabPage();
		_GroupColors = new Robbiblubber.Spellbook.Controls.ThemedGroupBox();
		_LabelColorSlot = new Label();
		_ComboColorSlot = new ComboBox();
		_ButtonResetColors = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_LabelLight = new Label();
		_SwatchLight = new Panel();
		_LabelLightValue = new Label();
		_ButtonChangeLight = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_ButtonDefaultLight = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_LabelDark = new Label();
		_SwatchDark = new Panel();
		_LabelDarkValue = new Label();
		_ButtonChangeDark = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_ButtonDefaultDark = new Robbiblubber.Spellbook.Controls.ThemedButton();
		_LabelPreview = new Label();
		_Preview = new SqlEditor();
		_PageEnvironment.SuspendLayout();
		_GroupExplorer.SuspendLayout();
		_GroupUpdates.SuspendLayout();
		_GroupTheme.SuspendLayout();
		_GroupLanguages.SuspendLayout();
		_TabMain.SuspendLayout();
		_PageEditor.SuspendLayout();
		_GroupEditor.SuspendLayout();
		_PageCompletion.SuspendLayout();
		_GroupCompletion.SuspendLayout();
		_GroupResults.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _NumberMaxRows).BeginInit();
		_GroupExecution.SuspendLayout();
		_PageExecution.SuspendLayout();
		_GroupAfterRun.SuspendLayout();
		_GroupHistory.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _NumberHistoryLimit).BeginInit();
		_PageOutput.SuspendLayout();
		_GroupOutput.SuspendLayout();
		_PageColors.SuspendLayout();
		_GroupColors.SuspendLayout();
		SuspendLayout();
		//
		// _Locale
		//
		_Locale.ContainerControl = this;
		//
		// _ThemeProvider
		//
		_ThemeProvider.ContainerControl = this;
		//
		// _PageEnvironment
		//
		_PageEnvironment.Controls.Add(_GroupUpdates);
		_PageEnvironment.Controls.Add(_GroupExplorer);
		_PageEnvironment.Controls.Add(_GroupTheme);
		_PageEnvironment.Controls.Add(_GroupLanguages);
		_Locale.SetLocaleSymbol(_PageEnvironment, "rqoon:settings.environment");
		_PageEnvironment.Location = new Point(4, 24);
		_PageEnvironment.Name = "_PageEnvironment";
		_PageEnvironment.Padding = new Padding(9);
		_PageEnvironment.Size = new Size(648, 380);
		_PageEnvironment.TabIndex = 0;
		_PageEnvironment.Text = "Environment";
		_PageEnvironment.UseVisualStyleBackColor = true;
		//
		// _GroupExplorer
		//
		_GroupExplorer.Controls.Add(_CheckAutoRefresh);
		_GroupExplorer.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupExplorer, "rqoon:settings.explorer");
		_GroupExplorer.Location = new Point(9, 177);
		_GroupExplorer.Name = "_GroupExplorer";
		_GroupExplorer.Padding = new Padding(9, 6, 9, 9);
		_GroupExplorer.Size = new Size(630, 59);
		_GroupExplorer.TabIndex = 2;
		_GroupExplorer.TabStop = false;
		_GroupExplorer.Text = "Explorer";
		//
		// _CheckAutoRefresh
		//
		_CheckAutoRefresh.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckAutoRefresh, "rqoon:settings.autorefresh");
		_CheckAutoRefresh.Location = new Point(12, 28);
		_CheckAutoRefresh.Name = "_CheckAutoRefresh";
		_CheckAutoRefresh.Size = new Size(270, 19);
		_CheckAutoRefresh.TabIndex = 0;
		_CheckAutoRefresh.Text = "&Refresh automatically after changes to the structure";
		_CheckAutoRefresh.UseVisualStyleBackColor = true;
		//
		// _GroupUpdates
		//
		_GroupUpdates.Controls.Add(_CheckAutoUpdate);
		_GroupUpdates.Controls.Add(_LabelInstalledVersion);
		_GroupUpdates.Controls.Add(_ButtonCheckUpdates);
		_GroupUpdates.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupUpdates, "rqoon:settings.update");
		_GroupUpdates.Location = new Point(9, 236);
		_GroupUpdates.Name = "_GroupUpdates";
		_GroupUpdates.Padding = new Padding(9, 6, 9, 9);
		_GroupUpdates.Size = new Size(630, 92);
		_GroupUpdates.TabIndex = 3;
		_GroupUpdates.TabStop = false;
		_GroupUpdates.Text = "Updates";
		//
		// _CheckAutoUpdate
		//
		_CheckAutoUpdate.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckAutoUpdate, "rqoon:settings.update.auto");
		_CheckAutoUpdate.Location = new Point(12, 28);
		_CheckAutoUpdate.Name = "_CheckAutoUpdate";
		_CheckAutoUpdate.Size = new Size(192, 19);
		_CheckAutoUpdate.TabIndex = 0;
		_CheckAutoUpdate.Text = "Install updates &automatically";
		_CheckAutoUpdate.UseVisualStyleBackColor = true;
		//
		// _LabelInstalledVersion
		//
		_LabelInstalledVersion.AutoSize = true;
		_LabelInstalledVersion.Location = new Point(12, 60);
		_LabelInstalledVersion.Name = "_LabelInstalledVersion";
		_LabelInstalledVersion.Size = new Size(100, 15);
		_LabelInstalledVersion.TabIndex = 1;
		_LabelInstalledVersion.Text = "Installed version:";
		//
		// _ButtonCheckUpdates
		//
		_ButtonCheckUpdates.Anchor =  AnchorStyles.Top | AnchorStyles.Right;
		_Locale.SetLocaleSymbol(_ButtonCheckUpdates, "rqoon:settings.update.check");
		_ButtonCheckUpdates.Location = new Point(468, 52);
		_ButtonCheckUpdates.Name = "_ButtonCheckUpdates";
		_ButtonCheckUpdates.Size = new Size(150, 28);
		_ButtonCheckUpdates.TabIndex = 2;
		_ButtonCheckUpdates.Text = "Check &Now";
		_ButtonCheckUpdates.UseVisualStyleBackColor = true;
		_ButtonCheckUpdates.Click += _ButtonCheckUpdates_Click;
		//
		// _GroupTheme
		//
		_GroupTheme.Controls.Add(_LabelTheme);
		_GroupTheme.Controls.Add(_SelectorTheme);
		_GroupTheme.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupTheme, "rqoon:settings.appearance");
		_GroupTheme.Location = new Point(9, 93);
		_GroupTheme.Name = "_GroupTheme";
		_GroupTheme.Padding = new Padding(9, 6, 9, 9);
		_GroupTheme.Size = new Size(630, 84);
		_GroupTheme.TabIndex = 1;
		_GroupTheme.TabStop = false;
		_GroupTheme.Text = "Appearance";
		//
		// _LabelTheme
		//
		_LabelTheme.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelTheme, "rqoon:settings.theme");
		_LabelTheme.Location = new Point(12, 24);
		_LabelTheme.Name = "_LabelTheme";
		_LabelTheme.Size = new Size(47, 15);
		_LabelTheme.TabIndex = 0;
		_LabelTheme.Text = "&Theme:";
		//
		// _SelectorTheme
		//
		_SelectorTheme.Anchor =  AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_SelectorTheme.Location = new Point(12, 44);
		_SelectorTheme.Name = "_SelectorTheme";
		_SelectorTheme.SaveOnEditorOk = true;
		_SelectorTheme.Size = new Size(606, 24);
		_SelectorTheme.TabIndex = 1;
		//
		// _GroupLanguages
		//
		_GroupLanguages.Controls.Add(_LabelLanguage);
		_GroupLanguages.Controls.Add(_SelectorLanguage);
		_GroupLanguages.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupLanguages, "rqoon:settings.languages");
		_GroupLanguages.Location = new Point(9, 9);
		_GroupLanguages.Name = "_GroupLanguages";
		_GroupLanguages.Padding = new Padding(9, 6, 9, 9);
		_GroupLanguages.Size = new Size(630, 84);
		_GroupLanguages.TabIndex = 0;
		_GroupLanguages.TabStop = false;
		_GroupLanguages.Text = "Languages";
		//
		// _LabelLanguage
		//
		_LabelLanguage.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelLanguage, "rqoon:settings.uilanguage");
		_LabelLanguage.Location = new Point(12, 24);
		_LabelLanguage.Name = "_LabelLanguage";
		_LabelLanguage.Size = new Size(137, 15);
		_LabelLanguage.TabIndex = 0;
		_LabelLanguage.Text = "&User Interface Language:";
		//
		// _SelectorLanguage
		//
		_SelectorLanguage.Anchor =  AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_SelectorLanguage.Location = new Point(12, 44);
		_SelectorLanguage.Name = "_SelectorLanguage";
		_SelectorLanguage.Size = new Size(606, 24);
		_SelectorLanguage.TabIndex = 1;
		//
		// _PageEditor
		//
		_PageEditor.Controls.Add(_GroupResults);
		_PageEditor.Controls.Add(_GroupEditor);
		_Locale.SetLocaleSymbol(_PageEditor, "rqoon:settings.editor");
		_PageEditor.Location = new Point(4, 24);
		_PageEditor.Name = "_PageEditor";
		_PageEditor.Padding = new Padding(9);
		_PageEditor.Size = new Size(648, 380);
		_PageEditor.TabIndex = 1;
		_PageEditor.Text = "SQL Editor";
		_PageEditor.UseVisualStyleBackColor = true;
		//
		// _GroupEditor
		//
		_GroupEditor.Controls.Add(_CheckSyntax);
		_GroupEditor.Controls.Add(_CheckBold);
		_GroupEditor.Controls.Add(_CheckBraces);
		_GroupEditor.Controls.Add(_CheckHighlight);
		_GroupEditor.Controls.Add(_LabelAskSave);
		_GroupEditor.Controls.Add(_ComboAskSave);
		_GroupEditor.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupEditor, "rqoon:settings.editorgroup");
		_GroupEditor.Location = new Point(9, 9);
		_GroupEditor.Name = "_GroupEditor";
		_GroupEditor.Padding = new Padding(9, 6, 9, 9);
		_GroupEditor.Size = new Size(630, 190);
		_GroupEditor.TabIndex = 0;
		_GroupEditor.TabStop = false;
		_GroupEditor.Text = "Editor";
		//
		// _CheckSyntax
		//
		_CheckSyntax.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckSyntax, "rqoon:settings.syntax");
		_CheckSyntax.Location = new Point(12, 28);
		_CheckSyntax.Name = "_CheckSyntax";
		_CheckSyntax.Size = new Size(124, 19);
		_CheckSyntax.TabIndex = 0;
		_CheckSyntax.Text = "Use s&yntax highlighting";
		_CheckSyntax.UseVisualStyleBackColor = true;
		_CheckSyntax.CheckedChanged += _CheckSyntax_CheckedChanged;
		//
		// _CheckBold
		//
		_CheckBold.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckBold, "rqoon:settings.bold");
		_CheckBold.Location = new Point(30, 52);
		_CheckBold.Name = "_CheckBold";
		_CheckBold.Size = new Size(160, 19);
		_CheckBold.TabIndex = 1;
		_CheckBold.Text = "Show keywords in &bold";
		_CheckBold.UseVisualStyleBackColor = true;
		//
		// _CheckBraces
		//
		_CheckBraces.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckBraces, "rqoon:settings.braces");
		_CheckBraces.Location = new Point(12, 76);
		_CheckBraces.Name = "_CheckBraces";
		_CheckBraces.Size = new Size(200, 19);
		_CheckBraces.TabIndex = 2;
		_CheckBraces.Text = "Highlight matching &parentheses";
		_CheckBraces.UseVisualStyleBackColor = true;
		//
		// _CheckHighlight
		//
		_CheckHighlight.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckHighlight, "rqoon:settings.highlight");
		_CheckHighlight.Location = new Point(12, 100);
		_CheckHighlight.Name = "_CheckHighlight";
		_CheckHighlight.Size = new Size(250, 19);
		_CheckHighlight.TabIndex = 3;
		_CheckHighlight.Text = "&Highlight the statement at the cursor";
		_CheckHighlight.UseVisualStyleBackColor = true;
		//
		// _LabelAskSave
		//
		_LabelAskSave.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelAskSave, "rqoon:settings.asksave");
		_LabelAskSave.Location = new Point(12, 130);
		_LabelAskSave.Name = "_LabelAskSave";
		_LabelAskSave.Size = new Size(200, 15);
		_LabelAskSave.TabIndex = 4;
		_LabelAskSave.Text = "Ask to &save changes before closing:";
		//
		// _ComboAskSave
		//
		_ComboAskSave.Anchor =  AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_ComboAskSave.DropDownStyle = ComboBoxStyle.DropDownList;
		_ComboAskSave.Location = new Point(12, 150);
		_ComboAskSave.Name = "_ComboAskSave";
		_ComboAskSave.Size = new Size(606, 23);
		_ComboAskSave.TabIndex = 5;
		//
		// _GroupResults
		//
		_GroupResults.Controls.Add(_LabelMaxRows);
		_GroupResults.Controls.Add(_NumberMaxRows);
		_GroupResults.Controls.Add(_CheckEditShowData);
		_GroupResults.Controls.Add(_CheckAlternatingRows);
		_GroupResults.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupResults, "rqoon:settings.results");
		_GroupResults.Location = new Point(9, 199);
		_GroupResults.Name = "_GroupResults";
		_GroupResults.Padding = new Padding(9, 6, 9, 9);
		_GroupResults.Size = new Size(630, 133);
		_GroupResults.TabIndex = 1;
		_GroupResults.TabStop = false;
		_GroupResults.Text = "Results";
		//
		// _LabelMaxRows
		//
		_LabelMaxRows.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelMaxRows, "rqoon:settings.maxrows");
		_LabelMaxRows.Location = new Point(12, 24);
		_LabelMaxRows.Name = "_LabelMaxRows";
		_LabelMaxRows.Size = new Size(230, 15);
		_LabelMaxRows.TabIndex = 0;
		_LabelMaxRows.Text = "&Maximum rows per result (0 for all rows):";
		//
		// _NumberMaxRows
		//
		_NumberMaxRows.Increment = new decimal(new int[] { 100, 0, 0, 0 });
		_NumberMaxRows.Location = new Point(12, 44);
		_NumberMaxRows.Maximum = new decimal(new int[] { 10000000, 0, 0, 0 });
		_NumberMaxRows.Name = "_NumberMaxRows";
		_NumberMaxRows.Size = new Size(120, 23);
		_NumberMaxRows.TabIndex = 1;
		_NumberMaxRows.TextAlign = HorizontalAlignment.Right;
		_NumberMaxRows.ThousandsSeparator = true;
		//
		// _CheckEditShowData
		//
		_CheckEditShowData.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckEditShowData, "rqoon:settings.editshowdata");
		_CheckEditShowData.Location = new Point(12, 78);
		_CheckEditShowData.Name = "_CheckEditShowData";
		_CheckEditShowData.Size = new Size(250, 19);
		_CheckEditShowData.TabIndex = 2;
		_CheckEditShowData.Text = "\"Show &Data\" in the explorer opens the data for editing";
		_CheckEditShowData.UseVisualStyleBackColor = true;
		//
		// _CheckAlternatingRows
		//
		_CheckAlternatingRows.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckAlternatingRows, "rqoon:settings.alternatingrows");
		_CheckAlternatingRows.Location = new Point(12, 103);
		_CheckAlternatingRows.Name = "_CheckAlternatingRows";
		_CheckAlternatingRows.Size = new Size(250, 19);
		_CheckAlternatingRows.TabIndex = 3;
		_CheckAlternatingRows.Text = "Show rows in &alternating colors";
		_CheckAlternatingRows.UseVisualStyleBackColor = true;
		//
		// _GroupExecution
		//
		_GroupExecution.Controls.Add(_CheckStopOnError);
		_GroupExecution.Controls.Add(_CheckReconnect);
		_GroupExecution.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupExecution, "rqoon:settings.script");
		_GroupExecution.Location = new Point(9, 9);
		_GroupExecution.Name = "_GroupExecution";
		_GroupExecution.Padding = new Padding(9, 6, 9, 9);
		_GroupExecution.Size = new Size(630, 84);
		_GroupExecution.TabIndex = 0;
		_GroupExecution.TabStop = false;
		_GroupExecution.Text = "Script";
		//
		// _CheckStopOnError
		//
		_CheckStopOnError.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckStopOnError, "rqoon:settings.stoponerror");
		_CheckStopOnError.Location = new Point(12, 28);
		_CheckStopOnError.Name = "_CheckStopOnError";
		_CheckStopOnError.Size = new Size(250, 19);
		_CheckStopOnError.TabIndex = 0;
		_CheckStopOnError.Text = "&Stop at the first error";
		_CheckStopOnError.UseVisualStyleBackColor = true;
		//
		// _CheckReconnect
		//
		_CheckReconnect.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckReconnect, "rqoon:settings.reconnect");
		_CheckReconnect.Location = new Point(12, 53);
		_CheckReconnect.Name = "_CheckReconnect";
		_CheckReconnect.Size = new Size(250, 19);
		_CheckReconnect.TabIndex = 1;
		_CheckReconnect.Text = "&Reconnect automatically on execute";
		_CheckReconnect.UseVisualStyleBackColor = true;
		//
		// _PageExecution
		//
		_PageExecution.Controls.Add(_GroupHistory);
		_PageExecution.Controls.Add(_GroupAfterRun);
		_PageExecution.Controls.Add(_GroupExecution);
		_Locale.SetLocaleSymbol(_PageExecution, "rqoon:settings.execution");
		_PageExecution.Location = new Point(4, 24);
		_PageExecution.Name = "_PageExecution";
		_PageExecution.Padding = new Padding(9);
		_PageExecution.Size = new Size(648, 380);
		_PageExecution.TabIndex = 3;
		_PageExecution.Text = "Execution";
		_PageExecution.UseVisualStyleBackColor = true;
		//
		// _GroupAfterRun
		//
		_GroupAfterRun.Controls.Add(_LabelActivation);
		_GroupAfterRun.Controls.Add(_ComboActivation);
		_GroupAfterRun.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupAfterRun, "rqoon:settings.afterrun");
		_GroupAfterRun.Location = new Point(9, 93);
		_GroupAfterRun.Name = "_GroupAfterRun";
		_GroupAfterRun.Padding = new Padding(9, 6, 9, 9);
		_GroupAfterRun.Size = new Size(630, 84);
		_GroupAfterRun.TabIndex = 1;
		_GroupAfterRun.TabStop = false;
		_GroupAfterRun.Text = "After Execution";
		//
		// _LabelActivation
		//
		_LabelActivation.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelActivation, "rqoon:settings.activation");
		_LabelActivation.Location = new Point(12, 24);
		_LabelActivation.Name = "_LabelActivation";
		_LabelActivation.Size = new Size(130, 15);
		_LabelActivation.TabIndex = 0;
		_LabelActivation.Text = "Sho&w after execution:";
		//
		// _ComboActivation
		//
		_ComboActivation.Anchor =  AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_ComboActivation.DropDownStyle = ComboBoxStyle.DropDownList;
		_ComboActivation.Location = new Point(12, 44);
		_ComboActivation.Name = "_ComboActivation";
		_ComboActivation.Size = new Size(606, 23);
		_ComboActivation.TabIndex = 1;
		//
		// _GroupHistory
		//
		_GroupHistory.Controls.Add(_LabelHistoryLimit);
		_GroupHistory.Controls.Add(_NumberHistoryLimit);
		_GroupHistory.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupHistory, "rqoon:settings.history");
		_GroupHistory.Location = new Point(9, 177);
		_GroupHistory.Name = "_GroupHistory";
		_GroupHistory.Padding = new Padding(9, 6, 9, 9);
		_GroupHistory.Size = new Size(630, 84);
		_GroupHistory.TabIndex = 2;
		_GroupHistory.TabStop = false;
		_GroupHistory.Text = "History";
		//
		// _LabelHistoryLimit
		//
		_LabelHistoryLimit.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelHistoryLimit, "rqoon:settings.historylimit");
		_LabelHistoryLimit.Location = new Point(12, 24);
		_LabelHistoryLimit.Name = "_LabelHistoryLimit";
		_LabelHistoryLimit.Size = new Size(300, 15);
		_LabelHistoryLimit.TabIndex = 0;
		_LabelHistoryLimit.Text = "Ma&ximum entries per connection (0 for no limit):";
		//
		// _NumberHistoryLimit
		//
		_NumberHistoryLimit.Increment = new decimal(new int[] { 1000, 0, 0, 0 });
		_NumberHistoryLimit.Location = new Point(12, 44);
		_NumberHistoryLimit.Maximum = new decimal(new int[] { 10000000, 0, 0, 0 });
		_NumberHistoryLimit.Name = "_NumberHistoryLimit";
		_NumberHistoryLimit.Size = new Size(120, 23);
		_NumberHistoryLimit.TabIndex = 1;
		_NumberHistoryLimit.TextAlign = HorizontalAlignment.Right;
		_NumberHistoryLimit.ThousandsSeparator = true;
		//
		// _PageOutput
		//
		_PageOutput.Controls.Add(_GroupOutput);
		_Locale.SetLocaleSymbol(_PageOutput, "rqoon:settings.outputpage");
		_PageOutput.Location = new Point(4, 24);
		_PageOutput.Name = "_PageOutput";
		_PageOutput.Padding = new Padding(9);
		_PageOutput.Size = new Size(648, 380);
		_PageOutput.TabIndex = 4;
		_PageOutput.Text = "Output";
		_PageOutput.UseVisualStyleBackColor = true;
		//
		// _GroupOutput
		//
		_GroupOutput.Controls.Add(_CheckEcho);
		_GroupOutput.Controls.Add(_CheckSeparators);
		_GroupOutput.Controls.Add(_CheckColumnNames);
		_GroupOutput.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupOutput, "rqoon:settings.outputgroup");
		_GroupOutput.Location = new Point(9, 9);
		_GroupOutput.Name = "_GroupOutput";
		_GroupOutput.Padding = new Padding(9, 6, 9, 9);
		_GroupOutput.Size = new Size(630, 109);
		_GroupOutput.TabIndex = 0;
		_GroupOutput.TabStop = false;
		_GroupOutput.Text = "Text Output";
		//
		// _CheckEcho
		//
		_CheckEcho.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckEcho, "rqoon:settings.echo");
		_CheckEcho.Location = new Point(12, 28);
		_CheckEcho.Name = "_CheckEcho";
		_CheckEcho.Size = new Size(250, 19);
		_CheckEcho.TabIndex = 0;
		_CheckEcho.Text = "Write the &statement before its results";
		_CheckEcho.UseVisualStyleBackColor = true;
		//
		// _CheckSeparators
		//
		_CheckSeparators.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckSeparators, "rqoon:settings.separators");
		_CheckSeparators.Location = new Point(12, 53);
		_CheckSeparators.Name = "_CheckSeparators";
		_CheckSeparators.Size = new Size(250, 19);
		_CheckSeparators.TabIndex = 1;
		_CheckSeparators.Text = "Separate columns with &vertical lines";
		_CheckSeparators.UseVisualStyleBackColor = true;
		//
		// _CheckColumnNames
		//
		_CheckColumnNames.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckColumnNames, "rqoon:settings.columnnames");
		_CheckColumnNames.Location = new Point(12, 78);
		_CheckColumnNames.Name = "_CheckColumnNames";
		_CheckColumnNames.Size = new Size(250, 19);
		_CheckColumnNames.TabIndex = 2;
		_CheckColumnNames.Text = "Write the column &names";
		_CheckColumnNames.UseVisualStyleBackColor = true;
		//
		// _PageCompletion
		//
		_PageCompletion.Controls.Add(_GroupCompletion);
		_Locale.SetLocaleSymbol(_PageCompletion, "rqoon:settings.completionpage");
		_PageCompletion.Location = new Point(4, 24);
		_PageCompletion.Name = "_PageCompletion";
		_PageCompletion.Padding = new Padding(9);
		_PageCompletion.Size = new Size(648, 380);
		_PageCompletion.TabIndex = 2;
		_PageCompletion.Text = "Auto Completion";
		_PageCompletion.UseVisualStyleBackColor = true;
		//
		// _GroupCompletion
		//
		_GroupCompletion.Controls.Add(_CheckCompletionTyping);
		_GroupCompletion.Controls.Add(_CheckCompletionSpace);
		_GroupCompletion.Controls.Add(_LabelKeywordCase);
		_GroupCompletion.Controls.Add(_ComboKeywordCase);
		_GroupCompletion.Controls.Add(_CheckParameterHelp);
		_GroupCompletion.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupCompletion, "rqoon:settings.completiongroup");
		_GroupCompletion.Location = new Point(9, 9);
		_GroupCompletion.Name = "_GroupCompletion";
		_GroupCompletion.Padding = new Padding(9, 6, 9, 9);
		_GroupCompletion.Size = new Size(630, 165);
		_GroupCompletion.TabIndex = 0;
		_GroupCompletion.TabStop = false;
		_GroupCompletion.Text = "Auto Completion";
		//
		// _CheckCompletionTyping
		//
		_CheckCompletionTyping.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckCompletionTyping, "rqoon:settings.completiontyping");
		_CheckCompletionTyping.Location = new Point(12, 28);
		_CheckCompletionTyping.Name = "_CheckCompletionTyping";
		_CheckCompletionTyping.Size = new Size(300, 19);
		_CheckCompletionTyping.TabIndex = 0;
		_CheckCompletionTyping.Text = "Show &suggestions while typing (otherwise Ctrl+Space)";
		_CheckCompletionTyping.UseVisualStyleBackColor = true;
		//
		// _CheckCompletionSpace
		//
		_CheckCompletionSpace.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckCompletionSpace, "rqoon:settings.completionspace");
		_CheckCompletionSpace.Location = new Point(12, 52);
		_CheckCompletionSpace.Name = "_CheckCompletionSpace";
		_CheckCompletionSpace.Size = new Size(300, 19);
		_CheckCompletionSpace.TabIndex = 1;
		_CheckCompletionSpace.Text = "Space &accepts the selected suggestion";
		_CheckCompletionSpace.UseVisualStyleBackColor = true;
		//
		// _LabelKeywordCase
		//
		_LabelKeywordCase.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelKeywordCase, "rqoon:settings.keywordcase");
		_LabelKeywordCase.Location = new Point(12, 82);
		_LabelKeywordCase.Name = "_LabelKeywordCase";
		_LabelKeywordCase.Size = new Size(200, 15);
		_LabelKeywordCase.TabIndex = 2;
		_LabelKeywordCase.Text = "Insert &keywords and functions in:";
		//
		// _ComboKeywordCase
		//
		_ComboKeywordCase.Anchor =  AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_ComboKeywordCase.DropDownStyle = ComboBoxStyle.DropDownList;
		_ComboKeywordCase.Location = new Point(12, 102);
		_ComboKeywordCase.Name = "_ComboKeywordCase";
		_ComboKeywordCase.Size = new Size(606, 23);
		_ComboKeywordCase.TabIndex = 3;
		//
		// _CheckParameterHelp
		//
		_CheckParameterHelp.AutoSize = true;
		_Locale.SetLocaleSymbol(_CheckParameterHelp, "rqoon:settings.parameterhelp");
		_CheckParameterHelp.Location = new Point(12, 134);
		_CheckParameterHelp.Name = "_CheckParameterHelp";
		_CheckParameterHelp.Size = new Size(300, 19);
		_CheckParameterHelp.TabIndex = 4;
		_CheckParameterHelp.Text = "Show &parameter help in calls (Ctrl+Shift+Space)";
		_CheckParameterHelp.UseVisualStyleBackColor = true;
		//
		// _PageColors
		//
		_PageColors.Controls.Add(_GroupColors);
		_Locale.SetLocaleSymbol(_PageColors, "rqoon:settings.colorspage");
		_PageColors.Location = new Point(4, 24);
		_PageColors.Name = "_PageColors";
		_PageColors.Padding = new Padding(9);
		_PageColors.Size = new Size(648, 380);
		_PageColors.TabIndex = 5;
		_PageColors.Text = "Syntax Colors";
		_PageColors.UseVisualStyleBackColor = true;
		//
		// _GroupColors
		//
		_GroupColors.Controls.Add(_LabelColorSlot);
		_GroupColors.Controls.Add(_ComboColorSlot);
		_GroupColors.Controls.Add(_ButtonResetColors);
		_GroupColors.Controls.Add(_LabelLight);
		_GroupColors.Controls.Add(_SwatchLight);
		_GroupColors.Controls.Add(_LabelLightValue);
		_GroupColors.Controls.Add(_ButtonChangeLight);
		_GroupColors.Controls.Add(_ButtonDefaultLight);
		_GroupColors.Controls.Add(_LabelDark);
		_GroupColors.Controls.Add(_SwatchDark);
		_GroupColors.Controls.Add(_LabelDarkValue);
		_GroupColors.Controls.Add(_ButtonChangeDark);
		_GroupColors.Controls.Add(_ButtonDefaultDark);
		_GroupColors.Controls.Add(_LabelPreview);
		_GroupColors.Controls.Add(_Preview);
		_GroupColors.Dock = DockStyle.Top;
		_Locale.SetLocaleSymbol(_GroupColors, "rqoon:settings.colorsgroup");
		_GroupColors.Location = new Point(9, 9);
		_GroupColors.Name = "_GroupColors";
		_GroupColors.Padding = new Padding(9, 6, 9, 9);
		_GroupColors.Size = new Size(630, 362);
		_GroupColors.TabIndex = 0;
		_GroupColors.TabStop = false;
		_GroupColors.Text = "Syntax Colors";
		//
		// _LabelColorSlot
		//
		_LabelColorSlot.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelColorSlot, "rqoon:settings.colors.element");
		_LabelColorSlot.Location = new Point(12, 26);
		_LabelColorSlot.Name = "_LabelColorSlot";
		_LabelColorSlot.Size = new Size(53, 15);
		_LabelColorSlot.TabIndex = 0;
		_LabelColorSlot.Text = "&Element:";
		//
		// _ComboColorSlot
		//
		_ComboColorSlot.DropDownStyle = ComboBoxStyle.DropDownList;
		_ComboColorSlot.Location = new Point(12, 46);
		_ComboColorSlot.MaxDropDownItems = 15;
		_ComboColorSlot.Name = "_ComboColorSlot";
		_ComboColorSlot.Size = new Size(300, 23);
		_ComboColorSlot.TabIndex = 1;
		_ComboColorSlot.SelectedIndexChanged += _ComboColorSlot_SelectedIndexChanged;
		//
		// _ButtonResetColors
		//
		_Locale.SetLocaleSymbol(_ButtonResetColors, "rqoon:settings.colors.reset");
		_ButtonResetColors.Location = new Point(468, 44);
		_ButtonResetColors.Name = "_ButtonResetColors";
		_ButtonResetColors.Size = new Size(150, 28);
		_ButtonResetColors.TabIndex = 2;
		_ButtonResetColors.Text = "Reset &all";
		_ButtonResetColors.UseVisualStyleBackColor = true;
		_ButtonResetColors.Click += _ButtonResetColors_Click;
		//
		// _LabelLight
		//
		_LabelLight.AutoEllipsis = true;
		_Locale.SetLocaleSymbol(_LabelLight, "rqoon:settings.colors.light");
		_LabelLight.Location = new Point(12, 93);
		_LabelLight.Name = "_LabelLight";
		_LabelLight.Size = new Size(110, 15);
		_LabelLight.TabIndex = 3;
		_LabelLight.Text = "Light theme:";
		//
		// _SwatchLight
		//
		_SwatchLight.Cursor = Cursors.Hand;
		_SwatchLight.Location = new Point(126, 87);
		_SwatchLight.Name = "_SwatchLight";
		_SwatchLight.Size = new Size(48, 26);
		_SwatchLight.TabIndex = 4;
		_SwatchLight.Click += _ButtonChangeLight_Click;
		_SwatchLight.Paint += _Swatch_Paint;
		//
		// _LabelLightValue
		//
		_LabelLightValue.AutoEllipsis = true;
		_LabelLightValue.Location = new Point(186, 93);
		_LabelLightValue.Name = "_LabelLightValue";
		_LabelLightValue.Size = new Size(96, 15);
		_LabelLightValue.TabIndex = 5;
		_LabelLightValue.Text = "";
		//
		// _ButtonChangeLight
		//
		_Locale.SetLocaleSymbol(_ButtonChangeLight, "rqoon:settings.colors.changelight");
		_ButtonChangeLight.Location = new Point(290, 86);
		_ButtonChangeLight.Name = "_ButtonChangeLight";
		_ButtonChangeLight.Size = new Size(100, 28);
		_ButtonChangeLight.TabIndex = 6;
		_ButtonChangeLight.Text = "C&hange…";
		_ButtonChangeLight.UseVisualStyleBackColor = true;
		_ButtonChangeLight.Click += _ButtonChangeLight_Click;
		//
		// _ButtonDefaultLight
		//
		_Locale.SetLocaleSymbol(_ButtonDefaultLight, "rqoon:settings.colors.defaultlight");
		_ButtonDefaultLight.Location = new Point(518, 86);
		_ButtonDefaultLight.Name = "_ButtonDefaultLight";
		_ButtonDefaultLight.Size = new Size(100, 28);
		_ButtonDefaultLight.TabIndex = 7;
		_ButtonDefaultLight.Text = "&Default";
		_ButtonDefaultLight.UseVisualStyleBackColor = true;
		_ButtonDefaultLight.Click += _ButtonDefaultLight_Click;
		//
		// _LabelDark
		//
		_LabelDark.AutoEllipsis = true;
		_Locale.SetLocaleSymbol(_LabelDark, "rqoon:settings.colors.dark");
		_LabelDark.Location = new Point(12, 133);
		_LabelDark.Name = "_LabelDark";
		_LabelDark.Size = new Size(110, 15);
		_LabelDark.TabIndex = 8;
		_LabelDark.Text = "Dark theme:";
		//
		// _SwatchDark
		//
		_SwatchDark.Cursor = Cursors.Hand;
		_SwatchDark.Location = new Point(126, 127);
		_SwatchDark.Name = "_SwatchDark";
		_SwatchDark.Size = new Size(48, 26);
		_SwatchDark.TabIndex = 9;
		_SwatchDark.Click += _ButtonChangeDark_Click;
		_SwatchDark.Paint += _Swatch_Paint;
		//
		// _LabelDarkValue
		//
		_LabelDarkValue.AutoEllipsis = true;
		_LabelDarkValue.Location = new Point(186, 133);
		_LabelDarkValue.Name = "_LabelDarkValue";
		_LabelDarkValue.Size = new Size(96, 15);
		_LabelDarkValue.TabIndex = 10;
		_LabelDarkValue.Text = "";
		//
		// _ButtonChangeDark
		//
		_Locale.SetLocaleSymbol(_ButtonChangeDark, "rqoon:settings.colors.changedark");
		_ButtonChangeDark.Location = new Point(290, 126);
		_ButtonChangeDark.Name = "_ButtonChangeDark";
		_ButtonChangeDark.Size = new Size(100, 28);
		_ButtonChangeDark.TabIndex = 11;
		_ButtonChangeDark.Text = "Chan&ge…";
		_ButtonChangeDark.UseVisualStyleBackColor = true;
		_ButtonChangeDark.Click += _ButtonChangeDark_Click;
		//
		// _ButtonDefaultDark
		//
		_Locale.SetLocaleSymbol(_ButtonDefaultDark, "rqoon:settings.colors.defaultdark");
		_ButtonDefaultDark.Location = new Point(518, 126);
		_ButtonDefaultDark.Name = "_ButtonDefaultDark";
		_ButtonDefaultDark.Size = new Size(100, 28);
		_ButtonDefaultDark.TabIndex = 12;
		_ButtonDefaultDark.Text = "Defa&ult";
		_ButtonDefaultDark.UseVisualStyleBackColor = true;
		_ButtonDefaultDark.Click += _ButtonDefaultDark_Click;
		//
		// _LabelPreview
		//
		_LabelPreview.AutoSize = true;
		_Locale.SetLocaleSymbol(_LabelPreview, "rqoon:settings.colors.preview");
		_LabelPreview.Location = new Point(12, 172);
		_LabelPreview.Name = "_LabelPreview";
		_LabelPreview.Size = new Size(51, 15);
		_LabelPreview.TabIndex = 13;
		_LabelPreview.Text = "&Preview:";
		//
		// _Preview
		//
		_Preview.AutoCompletion = false;
		_Preview.DetectUrls = false;
		_Preview.Location = new Point(12, 192);
		_Preview.Name = "_Preview";
		_Preview.ParameterHelp = false;
		_Preview.ReadOnly = true;
		_Preview.Size = new Size(606, 158);
		_Preview.TabIndex = 14;
		_Preview.WordWrap = false;
		//
		// _ButtonOK
		//
		_ButtonOK.Anchor =  AnchorStyles.Bottom | AnchorStyles.Right;
		_ButtonOK.DialogResult = DialogResult.OK;
		_Locale.SetLocaleSymbol(_ButtonOK, "rqoon:dialog.ok");
		_ButtonOK.Location = new Point(506, 432);
		_ButtonOK.Name = "_ButtonOK";
		_ButtonOK.Size = new Size(78, 26);
		_ButtonOK.TabIndex = 1;
		_ButtonOK.Text = "OK";
		_ButtonOK.UseVisualStyleBackColor = true;
		_ButtonOK.Click += _ButtonOK_Click;
		//
		// _ButtonCancel
		//
		_ButtonCancel.Anchor =  AnchorStyles.Bottom | AnchorStyles.Right;
		_ButtonCancel.DialogResult = DialogResult.Cancel;
		_Locale.SetLocaleSymbol(_ButtonCancel, "rqoon:dialog.cancel");
		_ButtonCancel.Location = new Point(590, 432);
		_ButtonCancel.Name = "_ButtonCancel";
		_ButtonCancel.Size = new Size(78, 26);
		_ButtonCancel.TabIndex = 2;
		_ButtonCancel.Text = "Cancel";
		_ButtonCancel.UseVisualStyleBackColor = true;
		//
		// _TabMain
		//
		_TabMain.Anchor =  AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		_TabMain.Controls.Add(_PageEnvironment);
		_TabMain.Controls.Add(_PageEditor);
		_TabMain.Controls.Add(_PageColors);
		_TabMain.Controls.Add(_PageCompletion);
		_TabMain.Controls.Add(_PageExecution);
		_TabMain.Controls.Add(_PageOutput);
		_TabMain.Location = new Point(12, 12);
		_TabMain.Name = "_TabMain";
		_TabMain.SelectedIndex = 0;
		_TabMain.Size = new Size(656, 408);
		_TabMain.TabIndex = 0;
		//
		// _SettingsWindow
		//
		AcceptButton = _ButtonOK;
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		CancelButton = _ButtonCancel;
		ClientSize = new Size(680, 470);
		Controls.Add(_TabMain);
		Controls.Add(_ButtonOK);
		Controls.Add(_ButtonCancel);
		FormBorderStyle = FormBorderStyle.FixedDialog;
		_Locale.SetLocaleSymbol(this, "rqoon:settings.title");
		MaximizeBox = false;
		MinimizeBox = false;
		Name = "_SettingsWindow";
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Text = "Settings";
		_PageEnvironment.ResumeLayout(false);
		_GroupExplorer.ResumeLayout(false);
		_GroupExplorer.PerformLayout();
		_GroupUpdates.ResumeLayout(false);
		_GroupUpdates.PerformLayout();
		_GroupTheme.ResumeLayout(false);
		_GroupTheme.PerformLayout();
		_GroupLanguages.ResumeLayout(false);
		_GroupLanguages.PerformLayout();
		_TabMain.ResumeLayout(false);
		_PageEditor.ResumeLayout(false);
		_GroupEditor.ResumeLayout(false);
		_GroupEditor.PerformLayout();
		_GroupResults.ResumeLayout(false);
		_GroupResults.PerformLayout();
		((System.ComponentModel.ISupportInitialize) _NumberMaxRows).EndInit();
		_GroupExecution.ResumeLayout(false);
		_GroupExecution.PerformLayout();
		_PageExecution.ResumeLayout(false);
		_GroupAfterRun.ResumeLayout(false);
		_GroupAfterRun.PerformLayout();
		_GroupHistory.ResumeLayout(false);
		_GroupHistory.PerformLayout();
		((System.ComponentModel.ISupportInitialize) _NumberHistoryLimit).EndInit();
		_PageOutput.ResumeLayout(false);
		_GroupOutput.ResumeLayout(false);
		_GroupOutput.PerformLayout();
		_PageColors.ResumeLayout(false);
		_GroupColors.ResumeLayout(false);
		_GroupColors.PerformLayout();
		_PageCompletion.ResumeLayout(false);
		_GroupCompletion.ResumeLayout(false);
		_GroupCompletion.PerformLayout();
		ResumeLayout(false);
	}

	#endregion

	private Robbiblubber.Localization.Controls.LocaleProvider _Locale;
	private Robbiblubber.Spellbook.Controls.Themes.ThemeProvider _ThemeProvider;
	private Robbiblubber.Spellbook.Controls.ThemedTabControl _TabMain;
	private System.Windows.Forms.TabPage _PageEnvironment;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupLanguages;
	private System.Windows.Forms.Label _LabelLanguage;
	private Robbiblubber.Localization.Controls.LocaleSelector _SelectorLanguage;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupTheme;
	private System.Windows.Forms.Label _LabelTheme;
	private Robbiblubber.Spellbook.Controls.Themes.ThemeSelector _SelectorTheme;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupExplorer;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckAutoRefresh;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupUpdates;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckAutoUpdate;
	private System.Windows.Forms.Label _LabelInstalledVersion;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonCheckUpdates;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonOK;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonCancel;
	private System.Windows.Forms.TabPage _PageEditor;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupEditor;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckHighlight;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckSyntax;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckBold;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckBraces;
	private System.Windows.Forms.Label _LabelAskSave;
	private System.Windows.Forms.ComboBox _ComboAskSave;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupResults;
	private System.Windows.Forms.Label _LabelMaxRows;
	private System.Windows.Forms.NumericUpDown _NumberMaxRows;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupExecution;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckStopOnError;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckReconnect;
	private System.Windows.Forms.TabPage _PageExecution;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupAfterRun;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupHistory;
	private System.Windows.Forms.Label _LabelHistoryLimit;
	private System.Windows.Forms.NumericUpDown _NumberHistoryLimit;
	private System.Windows.Forms.Label _LabelActivation;
	private System.Windows.Forms.ComboBox _ComboActivation;
	private System.Windows.Forms.TabPage _PageOutput;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupOutput;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckEcho;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckSeparators;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckColumnNames;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckEditShowData;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckAlternatingRows;
	private System.Windows.Forms.TabPage _PageCompletion;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupCompletion;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckCompletionTyping;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckParameterHelp;
	private Robbiblubber.Spellbook.Controls.ThemedCheckBox _CheckCompletionSpace;
	private System.Windows.Forms.Label _LabelKeywordCase;
	private System.Windows.Forms.ComboBox _ComboKeywordCase;
	private System.Windows.Forms.TabPage _PageColors;
	private Robbiblubber.Spellbook.Controls.ThemedGroupBox _GroupColors;
	private System.Windows.Forms.Label _LabelColorSlot;
	private System.Windows.Forms.ComboBox _ComboColorSlot;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonResetColors;
	private System.Windows.Forms.Label _LabelLight;
	private System.Windows.Forms.Panel _SwatchLight;
	private System.Windows.Forms.Label _LabelLightValue;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonChangeLight;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonDefaultLight;
	private System.Windows.Forms.Label _LabelDark;
	private System.Windows.Forms.Panel _SwatchDark;
	private System.Windows.Forms.Label _LabelDarkValue;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonChangeDark;
	private Robbiblubber.Spellbook.Controls.ThemedButton _ButtonDefaultDark;
	private System.Windows.Forms.Label _LabelPreview;
	private SqlEditor _Preview;
}
