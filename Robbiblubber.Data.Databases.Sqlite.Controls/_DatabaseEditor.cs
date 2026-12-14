namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the settings of SQLite databases (Properties… of a database).</summary>
/// <remarks><para>Pages: "General" (name, file, size and encoding, read-only) and "Settings" (journal mode, auto vacuum, page size,
///          user version, application ID).</para>
///          <para>Pragmas and VACUUM cannot run in a transaction; <see cref="SqliteDatabaseItem.ApplySettingsAsync"/> executes them
///          one after the other.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DatabaseEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Settings in the database.</summary>
	private SqliteDatabaseSettings _Original;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Settings" page.</summary>
	private readonly CatalogEditorPage _PageSettings;

	/// <summary>File.</summary>
	private readonly TextBox _TextFile = new() { ReadOnly = true };

	/// <summary>Size.</summary>
	private readonly TextBox _TextSize = new() { ReadOnly = true };

	/// <summary>Encoding.</summary>
	private readonly TextBox _TextEncoding = new() { ReadOnly = true };

	/// <summary>Journal mode.</summary>
	private readonly ComboBox _ComboJournal = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Auto vacuum.</summary>
	private readonly ComboBox _ComboVacuum = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Page size.</summary>
	private readonly ComboBox _ComboPageSize = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>User version.</summary>
	private readonly NumericUpDown _NumberVersion = new() { Minimum = int.MinValue, Maximum = int.MaxValue, TextAlign = HorizontalAlignment.Right };

	/// <summary>Application ID.</summary>
	private readonly NumericUpDown _NumberApplication = new() { Minimum = int.MinValue, Maximum = int.MaxValue, TextAlign = HorizontalAlignment.Right };

	/// <summary>Note that the changes compact the database.</summary>
	private readonly Label _LabelVacuum = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="original">Settings in the database.</param>
	internal _DatabaseEditor(SqliteDatabaseItem database, SqliteDatabaseSettings original)
	{
		_Database = database;
		_Original = original;

		Title = "sqlite:database.title".LookUp("Database Properties: $NAME", ("NAME", database.DisplayName));

		_PageGeneral = new("sqlite:database.page.general".LookUp("General"));
		_PageGeneral.AddField("sqlite:database.name".LookUp("Name:"), new TextBox { ReadOnly = true, Text = database.Name });
		_PageGeneral.AddField("sqlite:database.file".LookUp("File:"), _TextFile);
		_PageGeneral.AddField("sqlite:database.size".LookUp("Size:"), _TextSize);
		_PageGeneral.AddField("sqlite:database.encoding".LookUp("Encoding:"), _TextEncoding);
		_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
										   Text = "sqlite:database.encodinghint".LookUp("The encoding is set when the database is created and cannot be changed.") });

		_PageSettings = new("sqlite:database.page.settings".LookUp("Settings"));
		_PageSettings.AddField("sqlite:database.journalmode".LookUp("&Journal mode:"), _ComboJournal);
		_PageSettings.AddField("sqlite:database.autovacuum".LookUp("Auto &vacuum:"), _ComboVacuum);
		_PageSettings.AddField("sqlite:database.pagesize".LookUp("&Page size:"), _ComboPageSize);
		_PageSettings.AddField("sqlite:database.userversion".LookUp("&User version:"), _NumberVersion);
		_PageSettings.AddField("sqlite:database.applicationid".LookUp("Application &ID:"), _NumberApplication);
		_PageSettings.AddFooter(_LabelVacuum);

		_ComboJournal.Items.AddRange(SqliteDatabaseSettings.JournalModes.ToArray<object>());
		_ComboVacuum.Items.AddRange(SqliteDatabaseSettings.AutoVacuumModes.ToArray<object>());
		_ComboPageSize.Items.AddRange(SqliteDatabaseSettings.PageSizes.Select(m => (object) m.ToString(CultureInfo.InvariantCulture)).ToArray());

		Pages = [_PageGeneral, _PageSettings];
		_Fill();

		_ComboJournal.SelectedIndexChanged += _Input_Changed;
		_ComboVacuum.SelectedIndexChanged += _Input_Changed;
		_ComboPageSize.SelectedIndexChanged += _Input_Changed;
		_NumberVersion.ValueChanged += _Input_Changed;
		_NumberApplication.ValueChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Selects an item of a combo box; an item that is not there is added.</summary>
	/// <param name="box">Combo box.</param>
	/// <param name="value">Value.</param>
	private static void _Select(ComboBox box, string value)
	{
		int n = box.FindStringExact(value);
		if(n < 0) { n = box.Items.Add(value); }
		box.SelectedIndex = n;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the settings of the database.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextFile.Text = (string.IsNullOrEmpty(_Original.File) ? "sqlite:database.memory".LookUp("(in memory)") : _Original.File);
			_TextSize.Text = "sqlite:database.sizetext".LookUp("$SIZE bytes ($PAGES pages)", ("SIZE", _Original.Size.ToString("N0", CultureInfo.CurrentCulture)),
																							  ("PAGES", _Original.PageCount.ToString("N0", CultureInfo.CurrentCulture)));
			_TextEncoding.Text = _Original.Encoding;
			_Select(_ComboJournal, _Original.JournalMode.ToUpperInvariant());
			_Select(_ComboVacuum, _Original.AutoVacuum.ToUpperInvariant());
			_Select(_ComboPageSize, _Original.PageSize.ToString(CultureInfo.InvariantCulture));
			_NumberVersion.Value = Math.Clamp(_Original.UserVersion, int.MinValue, int.MaxValue);
			_NumberApplication.Value = Math.Clamp(_Original.ApplicationId, int.MinValue, int.MaxValue);
		}
		finally { _Filling = false; }
		_UpdateNote();
	}


	/// <summary>Gets the settings of the input.</summary>
	/// <returns>Returns the settings.</returns>
	private SqliteDatabaseSettings _GetSettings()
	{
		SqliteDatabaseSettings rval = _Original.Clone();
		rval.JournalMode = (Convert.ToString(_ComboJournal.SelectedItem, CultureInfo.InvariantCulture) ?? _Original.JournalMode);
		rval.AutoVacuum = (Convert.ToString(_ComboVacuum.SelectedItem, CultureInfo.InvariantCulture) ?? _Original.AutoVacuum);
		rval.PageSize = (long.TryParse(Convert.ToString(_ComboPageSize.SelectedItem, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out long size) ? size : _Original.PageSize);
		rval.UserVersion = (long) _NumberVersion.Value;
		rval.ApplicationId = (long) _NumberApplication.Value;

		return rval;
	}


	/// <summary>Shows the note that the changes compact the database.</summary>
	private void _UpdateNote()
	{
		_LabelVacuum.Text = (_GetSettings().RequiresVacuum(_Original) ? "sqlite:database.vacuumhint".LookUp("Changing auto vacuum or the page size compacts the database (VACUUM). This can take a while for large databases.")
																	   : string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the journal mode box, for tests.</summary>
	internal ComboBox _JournalBox
	{
		get { return _ComboJournal; }
	}


	/// <summary>Gets the auto vacuum box, for tests.</summary>
	internal ComboBox _VacuumBox
	{
		get { return _ComboVacuum; }
	}


	/// <summary>Gets the page size box, for tests.</summary>
	internal ComboBox _PageSizeBox
	{
		get { return _ComboPageSize; }
	}


	/// <summary>Gets the user version box, for tests.</summary>
	internal NumericUpDown _VersionBox
	{
		get { return _NumberVersion; }
	}


	/// <summary>Gets the note that the changes compact the database, for tests.</summary>
	internal string _VacuumNote
	{
		get { return _LabelVacuum.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _GetSettings().GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _GetSettings().GetStatements(_Original);
	}


	/// <inheritdoc/>
	/// <remarks>The settings are changed by <see cref="SqliteDatabaseItem.ApplySettingsAsync"/>, which executes the same statements
	///          without a transaction.</remarks>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return _Database.ApplySettingsAsync(_Original, _GetSettings(), cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = _GetSettings();
		_UpdateNote();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_UpdateNote();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
