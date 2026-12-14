namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL databases (New › Database… and Properties… of a database in the folder
///          "Databases").</summary>
/// <remarks><para>Pages: "General" with the name, the owner, the connection limit, "Template" (IS_TEMPLATE), "Allows connections"
///          and the comment; "Storage" with the template to copy, the encoding, the locale provider and its locale, the locales of
///          the C library and the tablespace.</para>
///          <para>Empty fields of a new database take the value of the template. The template, the encoding and the locales of
///          an existing database cannot be changed; the database of the connection cannot be renamed or moved to another
///          tablespace. <c>template0</c> is shown read-only.</para>
///          <para><c>CREATE DATABASE</c> and <c>ALTER DATABASE … SET TABLESPACE</c> are executed on their own, outside of the
///          transaction of the other statements.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DatabaseEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Common encodings, offered in the encoding box.</summary>
	private static readonly string[] _ENCODINGS = ["UTF8", "LATIN1", "LATIN9", "WIN1252", "SQL_ASCII"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Folder that holds the database, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the database on the server, NULL for a new database.</summary>
	private PostgreSqlDatabaseDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlDatabaseDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Storage" page.</summary>
	private readonly CatalogEditorPage _PageStorage;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Connection limit.</summary>
	private readonly TextBox _TextLimit = new();

	/// <summary>"Template".</summary>
	private readonly CheckBox _CheckTemplate = new() { AutoSize = true };

	/// <summary>"Allows connections".</summary>
	private readonly CheckBox _CheckConnections = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Template to copy.</summary>
	private readonly ComboBox _ComboTemplate = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Encoding.</summary>
	private readonly ComboBox _ComboEncoding = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Locale provider.</summary>
	private readonly ComboBox _ComboProvider = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Locale of the locale provider.</summary>
	private readonly TextBox _TextLocale = new();

	/// <summary>Locale for the sort order (LC_COLLATE).</summary>
	private readonly ComboBox _ComboCollate = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Locale for the character classification (LC_CTYPE).</summary>
	private readonly ComboBox _ComboCType = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Tablespace.</summary>
	private readonly ComboBox _ComboTablespace = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="folder">Folder that holds the database, NULL if unknown.</param>
	/// <param name="roles">Names of the roles of the server.</param>
	/// <param name="databases">Names of the databases of the server.</param>
	/// <param name="tablespaces">Names of the tablespaces of the server.</param>
	/// <param name="locales">Locales of the C library that the server knows.</param>
	/// <param name="original">Definition of the existing database, NULL for a new database.</param>
	internal _DatabaseEditor(ICatalog catalog, CatalogFolder? folder, IReadOnlyList<string> roles, IReadOnlyList<string> databases, IReadOnlyList<string> tablespaces,
							 IReadOnlyList<string> locales, PostgreSqlDatabaseDefinition? original)
	{
		_Catalog = catalog;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:database.title.new".LookUp("New Database")
									: "postgresql:database.title.properties".LookUp("Database Properties: $name", ("name", original.Name)));

		_ComboOwner.Items.AddRange(roles.Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToArray<object>());
		_ComboTemplate.Items.AddRange(databases.ToArray<object>());
		_ComboEncoding.Items.AddRange(_ENCODINGS);
		_ComboProvider.Items.AddRange(["postgresql:database.provider.default".LookUp("(as the template)"), PostgreSqlDatabaseDefinition.LIBC,
									   PostgreSqlDatabaseDefinition.ICU, PostgreSqlDatabaseDefinition.BUILTIN]);
		_ComboCollate.Items.AddRange(locales.ToArray<object>());
		_ComboCType.Items.AddRange(locales.ToArray<object>());
		if(original is null) { _ComboTablespace.Items.Add("postgresql:database.tablespace.default".LookUp("(as the template)")); }
		_ComboTablespace.Items.AddRange(tablespaces.ToArray<object>());

		_PageGeneral = new("postgresql:database.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:database.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:database.owner".LookUp("&Owner:"), _ComboOwner);
		if(original is null) { _PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:database.ownerhint".LookUp("Leave it empty for the current user.") }); }
		_PageGeneral.AddField("postgresql:database.connectionlimit".LookUp("Connection &limit:"), _TextLimit);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:database.connectionlimithint".LookUp("Leave it empty for no limit.") });
		_CheckTemplate.Text = "postgresql:database.istemplate".LookUp("&Template (users with CREATEDB can copy it)");
		_CheckConnections.Text = "postgresql:database.allowconnections".LookUp("&Allows connections");
		_PageGeneral.AddField(string.Empty, _CheckTemplate);
		_PageGeneral.AddField(string.Empty, _CheckConnections);
		_PageGeneral.AddField("postgresql:database.comment".LookUp("C&omment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }
		else if(original?.IsCurrent == true)
		{
			_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
											   Text = "postgresql:database.currenthint".LookUp("This is the database of the connection; it cannot be renamed or moved to another tablespace.") });
		}

		_PageStorage = new("postgresql:database.page.storage".LookUp("Storage"));
		if(original is null)
		{
			_PageStorage.AddField("postgresql:database.template".LookUp("&Copy of:"), _ComboTemplate);
			_PageStorage.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(420, 0),
															Text = "postgresql:database.templatehint".LookUp("Leave it empty for template1. Another encoding or locale than the template's needs template0.") });
		}
		_PageStorage.AddField("postgresql:database.encoding".LookUp("&Encoding:"), _ComboEncoding);
		_PageStorage.AddField("postgresql:database.provider".LookUp("Locale &provider:"), _ComboProvider);
		_PageStorage.AddField("postgresql:database.locale".LookUp("Lo&cale:"), _TextLocale);
		_PageStorage.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:database.localehint".LookUp("For icu, for example de-AT; for builtin, C or C.UTF-8.") });
		_PageStorage.AddField("postgresql:database.collate".LookUp("&Sort order (LC_COLLATE):"), _ComboCollate);
		_PageStorage.AddField("postgresql:database.ctype".LookUp("C&haracter classes (LC_CTYPE):"), _ComboCType);
		_PageStorage.AddField("postgresql:database.tablespace".LookUp("&Tablespace:"), _ComboTablespace);
		if(original is null)
		{
			_PageStorage.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), MaximumSize = new Size(420, 0),
											   Text = "postgresql:database.storagehint".LookUp("Empty fields take the value of the template. The encoding and the locales cannot be changed later.") });
		}

		Pages = [_PageGeneral, _PageStorage];

		_Fill(original ?? new PostgreSqlDatabaseDefinition(_PostgreSqlEditors._GetNewName("new_database", databases)));
		_SetReadOnly();

		foreach(TextBox i in new[] { _TextName, _TextLimit, _TextComment, _TextLocale }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboOwner, _ComboTemplate, _ComboEncoding, _ComboProvider, _ComboCollate, _ComboCType, _ComboTablespace })
		{
			i.TextChanged += _Input_Changed;
			i.SelectedIndexChanged += _Input_Changed;
		}
		foreach(CheckBox i in new[] { _CheckTemplate, _CheckConnections }) { i.CheckedChanged += _Input_Changed; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new database.</summary>
	/// <param name="database">Database of the connection.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlDatabaseItem database, CatalogCommandContext context)
	{
		CatalogFolder? folder = _PostgreSqlEditors._GetServerFolder(database.Catalog, PostgreSqlKinds.Database);

		using _DatabaseEditor editor = await _CreateEditorAsync(database.Catalog, folder, null, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a database.</summary>
	/// <param name="database">Database in the folder "Databases".</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the database no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlServerDatabaseItem database, CatalogCommandContext context)
	{
		PostgreSqlDatabaseDefinition original = (await database.GetDatabaseDefinitionAsync(context.CancellationToken)
												 ?? throw new InvalidOperationException("postgresql:database.missing".LookUp("The database $name no longer exists.", ("name", database.Name))));

		using _DatabaseEditor editor = await _CreateEditorAsync(database.Catalog, (database.Parent as CatalogFolder), original, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Creates an editor with the roles, databases, tablespaces and locales of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder that holds the database, NULL if unknown.</param>
	/// <param name="original">Definition of the existing database, NULL for a new database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_DatabaseEditor> _CreateEditorAsync(ICatalog catalog, CatalogFolder? folder, PostgreSqlDatabaseDefinition? original, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(catalog, cancellationToken);
		IReadOnlyList<string> databases = await PostgreSqlDatabaseDefinition.GetDatabaseNamesAsync(catalog, cancellationToken);
		IReadOnlyList<string> tablespaces = await PostgreSqlDatabaseDefinition.GetTablespaceNamesAsync(catalog, cancellationToken);
		IReadOnlyList<string> locales = await PostgreSqlDatabaseDefinition.GetLocaleNamesAsync(catalog, cancellationToken);

		return new _DatabaseEditor(catalog, folder, roles, databases, tablespaces, locales, original);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Disables an editable combo box and shows a value in it (<see cref="_PostgreSqlEditors._Lock"/>).</summary>
	/// <param name="box">Combo box.</param>
	/// <param name="value">Value, NULL for none.</param>
	private static void _Lock(ComboBox box, string? value)
	{
		_PostgreSqlEditors._Lock(box, value);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlDatabaseDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_ComboOwner.Text = (definition.Owner ?? string.Empty);
			_TextLimit.Text = ((definition.ConnectionLimit < 0) ? string.Empty : definition.ConnectionLimit.ToString(CultureInfo.InvariantCulture));
			_CheckTemplate.Checked = definition.IsTemplate;
			_CheckConnections.Checked = definition.AllowConnections;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_ComboTemplate.Text = ((_Original is null) ? (definition.Template ?? string.Empty) : string.Empty);
			_ComboEncoding.Text = (definition.Encoding ?? string.Empty);
			_ComboProvider.SelectedIndex = Math.Max(_ComboProvider.Items.IndexOf(definition.LocaleProvider ?? string.Empty), 0);
			_TextLocale.Text = (definition.Locale ?? string.Empty);
			_ComboCollate.Text = (definition.Collate ?? string.Empty);
			_ComboCType.Text = (definition.CType ?? string.Empty);
			_ComboTablespace.SelectedIndex = ((definition.Tablespace is null) ? ((_ComboTablespace.Items.Count > 0) ? 0 : -1)
																			  : _ComboTablespace.Items.IndexOf(definition.Tablespace));
		}
		finally { _Filling = false; }
		_UpdateLocale();
	}


	/// <summary>Makes the controls read-only that cannot be changed: all for <c>template0</c>; the storage, except for the
	///          tablespace, for existing databases; the name and the tablespace for the database of the connection.</summary>
	private void _SetReadOnly()
	{
		if(_Original is null) { return; }

		_Lock(_ComboEncoding, _Original.Encoding);
		_Lock(_ComboCollate, _Original.Collate);
		_Lock(_ComboCType, _Original.CType);
		_ComboProvider.Enabled = false;
		_TextLocale.ReadOnly = true;
		if(_Original.IsCurrent)
		{
			_TextName.ReadOnly = true;
			_ComboTablespace.Enabled = false;
		}
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextLimit, _TextComment }) { i.ReadOnly = true; }
		_Lock(_ComboOwner, _Original.Owner);
		foreach(Control i in new Control[] { _ComboTablespace, _CheckTemplate, _CheckConnections }) { i.Enabled = false; }
	}


	/// <summary>Enables the locale box: it is used for icu and builtin.</summary>
	private void _UpdateLocale()
	{
		if(_Original is not null) { return; }
		_TextLocale.Enabled = (_GetProvider() is PostgreSqlDatabaseDefinition.ICU or PostgreSqlDatabaseDefinition.BUILTIN);
	}


	/// <summary>Gets the selected locale provider.</summary>
	/// <returns>Returns the locale provider, NULL for the one of the template.</returns>
	private string? _GetProvider()
	{
		return ((_ComboProvider.SelectedIndex > 0) ? (string) _ComboProvider.SelectedItem! : null);
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <param name="error">Error of the input that the definition cannot hold, NULL if there is none.</param>
	/// <returns>Returns the definition.</returns>
	/// <remarks>The encoding and the locales of an existing database are taken from the original definition.</remarks>
	private PostgreSqlDatabaseDefinition _GetDefinition(out string? error)
	{
		error = null;
		PostgreSqlDatabaseDefinition rval = (_Original?.Clone() ?? new PostgreSqlDatabaseDefinition(string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = (_PostgreSqlEditors._NullIfEmpty(_ComboOwner.Text.Trim()) ?? _Original?.Owner);
		rval.IsTemplate = _CheckTemplate.Checked;
		rval.AllowConnections = _CheckConnections.Checked;
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));

		string limit = _TextLimit.Text.Trim();
		if(limit.Length == 0) { rval.ConnectionLimit = -1; }
		else if(int.TryParse(limit, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n)) { rval.ConnectionLimit = n; }
		else { error = "postgresql:database.error.limitnumber".LookUp("The connection limit is no whole number."); }

		if(_Original is null)
		{
			rval.Template = _PostgreSqlEditors._NullIfEmpty(_ComboTemplate.Text.Trim());
			rval.Encoding = _PostgreSqlEditors._NullIfEmpty(_ComboEncoding.Text.Trim());
			rval.LocaleProvider = _GetProvider();
			rval.Locale = ((rval.LocaleProvider is PostgreSqlDatabaseDefinition.ICU or PostgreSqlDatabaseDefinition.BUILTIN) ? _PostgreSqlEditors._NullIfEmpty(_TextLocale.Text.Trim()) : null);
			rval.Collate = _PostgreSqlEditors._NullIfEmpty(_ComboCollate.Text.Trim());
			rval.CType = _PostgreSqlEditors._NullIfEmpty(_ComboCType.Text.Trim());
			rval.Tablespace = ((_ComboTablespace.SelectedIndex > 0) ? (string) _ComboTablespace.SelectedItem! : null);
		}
		else { rval.Tablespace = ((_ComboTablespace.SelectedItem as string) ?? _Original.Tablespace); }

		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the owner box, for tests.</summary>
	internal ComboBox _OwnerBox
	{
		get { return _ComboOwner; }
	}


	/// <summary>Gets the connection limit field, for tests.</summary>
	internal TextBox _LimitBox
	{
		get { return _TextLimit; }
	}


	/// <summary>Gets the "Template" check box, for tests.</summary>
	internal CheckBox _TemplateCheckBox
	{
		get { return _CheckTemplate; }
	}


	/// <summary>Gets the "Allows connections" check box, for tests.</summary>
	internal CheckBox _ConnectionsCheckBox
	{
		get { return _CheckConnections; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the template box, for tests.</summary>
	internal ComboBox _TemplateBox
	{
		get { return _ComboTemplate; }
	}


	/// <summary>Gets the encoding box, for tests.</summary>
	internal ComboBox _EncodingBox
	{
		get { return _ComboEncoding; }
	}


	/// <summary>Gets the locale provider box, for tests.</summary>
	internal ComboBox _ProviderBox
	{
		get { return _ComboProvider; }
	}


	/// <summary>Gets the locale field, for tests.</summary>
	internal TextBox _LocaleBox
	{
		get { return _TextLocale; }
	}


	/// <summary>Gets the LC_COLLATE box, for tests.</summary>
	internal ComboBox _CollateBox
	{
		get { return _ComboCollate; }
	}


	/// <summary>Gets the tablespace box, for tests.</summary>
	internal ComboBox _TablespaceBox
	{
		get { return _ComboTablespace; }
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			PostgreSqlDatabaseDefinition definition = _GetDefinition(out string? error);
			return (IsReadOnly ? null : (error ?? definition.GetError(_Original)));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlDatabaseDefinition definition = _GetDefinition(out string? error);
		return ((IsReadOnly || (error is not null) || (definition.GetError(_Original) is not null)) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	/// <remarks>CREATE DATABASE and SET TABLESPACE are executed on their own, the other statements in one transaction; then the
	///          database is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlDatabaseDefinition definition = _GetDefinition(out _);
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlDatabaseDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>After a new database has been created, the editor shows it like an existing database.</remarks>
	public void Applied()
	{
		bool created = (_Original is null);

		_Original = (_Loaded ?? _GetDefinition(out _));
		_Loaded = null;
		if(created)
		{
			_ComboTablespace.Items.RemoveAt(0);
			_Lock(_ComboTemplate, null);
		}

		_Fill(_Original);
		_SetReadOnly();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, PostgreSqlKinds.Database, (_Original?.Name ?? _TextName.Text.Trim()));
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(sender == _ComboProvider) { _UpdateLocale(); }
		_OnInputChanged();
	}
}
