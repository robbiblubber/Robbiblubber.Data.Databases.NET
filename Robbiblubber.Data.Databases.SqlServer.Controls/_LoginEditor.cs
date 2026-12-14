namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server logins (New › Login… and Properties… of a login).</summary>
/// <remarks><para>The page "General" has the name, the authentication, the password with its options, the default database and
///          language and if the login is enabled; "Server Roles" the fixed and user-defined server roles; "User Mapping" the users
///          of the login in the databases with their default schemas.</para>
///          <para>The password cannot be read: an empty password keeps it. A new password is sent as text in the statement, so
///          SQL Server checks it against the password policy.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _LoginEditor: _DefinitionEditor<SqlServerLoginDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column that maps the login to a database.</summary>
	private const int _COL_MAP = 0;

	/// <summary>Column of the databases.</summary>
	private const int _COL_DATABASE = 1;

	/// <summary>Column of the users.</summary>
	private const int _COL_USER = 2;

	/// <summary>Column of the default schemas.</summary>
	private const int _COL_SCHEMA = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Authentication.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Password.</summary>
	private readonly TextBox _TextPassword = new() { UseSystemPasswordChar = true };

	/// <summary>Password again.</summary>
	private readonly TextBox _TextConfirm = new() { UseSystemPasswordChar = true };

	/// <summary>Password policy.</summary>
	private readonly CheckBox _CheckPolicy = new() { AutoSize = true };

	/// <summary>Password expiration.</summary>
	private readonly CheckBox _CheckExpiration = new() { AutoSize = true };

	/// <summary>Password has to be changed.</summary>
	private readonly CheckBox _CheckMustChange = new() { AutoSize = true };

	/// <summary>Default database.</summary>
	private readonly ComboBox _ComboDatabase = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Default language.</summary>
	private readonly ComboBox _ComboLanguage = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Enabled.</summary>
	private readonly CheckBox _CheckEnabled = new() { AutoSize = true };

	/// <summary>Server roles.</summary>
	private readonly CheckedListBox _ListRoles;

	/// <summary>Users of the login in the databases.</summary>
	private readonly DataGridView _GridMappings = _SqlServerEditors._CreateGrid();

	/// <summary>Definition with the lists of the server.</summary>
	private readonly SqlServerLoginDefinition _Lists;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="folder">Folder of the logins, NULL if unknown.</param>
	/// <param name="usedNames">Names of the logins; a new login gets another name.</param>
	/// <param name="original">Definition of the existing login; for a new login a definition without name that holds the
	///                        lists.</param>
	/// <param name="isNew">Determines if the login is new.</param>
	internal _LoginEditor(ICatalog catalog, ICatalogItem? folder, IEnumerable<string> usedNames, SqlServerLoginDefinition original, bool isNew):
						  base(catalog, null, folder, SqlServerKinds.Login, (isNew ? null : original))
	{
		_Lists = original;
		Title = (isNew ? "sqlserver:login.title.new".LookUp("New Login") : "sqlserver:login.title.properties".LookUp("Login Properties: $name", ("name", original.Name)));

		// general
		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		_ComboType.Items.AddRange(["sqlserver:login.type.sql".LookUp("SQL Server authentication"), "sqlserver:login.type.windows".LookUp("Windows authentication")]);
		if(original.Type is not (SqlServerLoginDefinition.SQL or SqlServerLoginDefinition.WINDOWS)) { _ComboType.Items.Add(original.Type); }
		general.AddField("sqlserver:login.type".LookUp("&Authentication:"), _ComboType);
		general.AddField("sqlserver:login.password".LookUp("&Password:"), _TextPassword);
		general.AddField("sqlserver:login.confirm".LookUp("&Confirm password:"), _TextConfirm);
		if(!isNew) { _SqlServerEditors._AddHint(general, "sqlserver:login.passwordhint".LookUp("Empty keeps the password.")); }
		_CheckPolicy.Text = "sqlserver:login.policy".LookUp("Enforce password p&olicy");
		_CheckExpiration.Text = "sqlserver:login.expiration".LookUp("Enforce password e&xpiration");
		_CheckMustChange.Text = "sqlserver:login.mustchange".LookUp("User &must change password at next login");
		general.AddRow(_CheckPolicy);
		general.AddRow(_CheckExpiration);
		general.AddRow(_CheckMustChange);
		_ComboDatabase.Items.AddRange(original.Databases.ToArray<object>());
		general.AddField("sqlserver:login.database".LookUp("Default &database:"), _ComboDatabase);
		_ComboLanguage.Items.AddRange(original.Languages.ToArray<object>());
		general.AddField("sqlserver:login.language".LookUp("Default &language:"), _ComboLanguage);
		if(isNew) { _SqlServerEditors._AddHint(general, "sqlserver:login.defaultshint".LookUp("Empty for master and the language of the server.")); }
		_CheckEnabled.Text = "sqlserver:login.enabled".LookUp("&Enabled");
		general.AddRow(_CheckEnabled);
		_SqlServerEditors._AddFooter(general, original.ReadOnlyReason ?? (original.IsLocked ? "sqlserver:login.locked".LookUp("The login is locked out; a new password unlocks it.")
																							 : "sqlserver:login.passwordtext".LookUp("A new password is part of the statement as text, so SQL Server can check it against the password policy.")));

		// server roles
		CatalogEditorPage roles = new("sqlserver:login.page.roles".LookUp("Server Roles"));
		_ListRoles = _SqlServerEditors._CreateCheckedList(original.AvailableServerRoles);
		roles.AddFill(_ListRoles);
		_SqlServerEditors._AddHint(roles, "sqlserver:login.roleshint".LookUp("Every login is a member of public."));

		// user mapping
		CatalogEditorPage mappings = new("sqlserver:login.page.mappings".LookUp("User Mapping"));
		_GridMappings.Columns.Add(_SqlServerEditors._CheckColumn("sqlserver:login.col.map".LookUp("Map"), 12F));
		_GridMappings.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:login.col.database".LookUp("Database"), 40F));
		_GridMappings.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:login.col.user".LookUp("User"), 40F));
		_GridMappings.Columns.Add(_SqlServerEditors._TextColumn("sqlserver:login.col.schema".LookUp("Default schema"), 30F));
		_GridMappings.Columns[_COL_DATABASE].ReadOnly = true;
		mappings.AddFill(_GridMappings);
		_SqlServerEditors._AddHint(mappings, "sqlserver:login.mappingshint".LookUp("A user that is no longer mapped is dropped. The roles of a user are changed in its properties."));
		Pages = [general, roles, mappings];

		if(isNew)
		{
			SqlServerLoginDefinition definition = original.Clone();
			definition.Name = _SqlServerEditors._GetNewName("NewLogin", usedNames);
			_Show(definition);
		}
		else
		{
			_Show(original);
			if(IsReadOnly)
			{
				foreach(Control i in new Control[] { _TextName, _TextPassword, _TextConfirm, _CheckPolicy, _CheckExpiration, _CheckMustChange, _ComboDatabase, _ComboLanguage,
													 _CheckEnabled, _ListRoles }) { i.Enabled = false; }
				_GridMappings.ReadOnly = true;
			}
		}
		_UpdateFields();

		_Watch(_TextName, _ComboType, _TextPassword, _TextConfirm, _CheckPolicy, _CheckExpiration, _CheckMustChange, _ComboDatabase, _ComboLanguage, _CheckEnabled);
		_SqlServerEditors._WatchList(_ListRoles, _OnInputChanged);
		_SqlServerEditors._WatchGrid(_GridMappings, _OnInputChanged);
		_ComboType.SelectedIndexChanged += (s, e) => _UpdateFields();
		_CheckPolicy.CheckedChanged += (s, e) => _UpdateFields();
		_CheckExpiration.CheckedChanged += (s, e) => _UpdateFields();
		_GridMappings.CellValueChanged += _GridMappings_CellValueChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new login.</summary>
	/// <param name="item">Server or folder of the logins.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(ICatalogItem item, CatalogCommandContext context)
	{
		SqlServerLoginDefinition lists = (await SqlServerLoginDefinition.LoadAsync(item.Catalog, null, context.CancellationToken))!;
		CatalogFolder? folder = await _SqlServerEditors._FindFolderAsync(item, SqlServerKinds.Login, context.CancellationToken);

		using _LoginEditor editor = new(item.Catalog, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), lists, true);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a login.</summary>
	/// <param name="login">Login.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the login no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem login, CatalogCommandContext context)
	{
		SqlServerLoginDefinition original = (await SqlServerLoginDefinition.LoadAsync(login.Catalog, login.Name, context.CancellationToken) ??
											 throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", login.Name))));

		using _LoginEditor editor = new(login.Catalog, login.Parent, [], original, false);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the authentication box, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the password field, for tests.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the field that repeats the password, for tests.</summary>
	internal TextBox _ConfirmBox
	{
		get { return _TextConfirm; }
	}


	/// <summary>Gets the password policy box, for tests.</summary>
	internal CheckBox _PolicyBox
	{
		get { return _CheckPolicy; }
	}


	/// <summary>Gets the password expiration box, for tests.</summary>
	internal CheckBox _ExpirationBox
	{
		get { return _CheckExpiration; }
	}


	/// <summary>Gets the box of the password that has to be changed, for tests.</summary>
	internal CheckBox _MustChangeBox
	{
		get { return _CheckMustChange; }
	}


	/// <summary>Gets the default database box, for tests.</summary>
	internal ComboBox _DatabaseBox
	{
		get { return _ComboDatabase; }
	}


	/// <summary>Gets the enabled box, for tests.</summary>
	internal CheckBox _EnabledBox
	{
		get { return _CheckEnabled; }
	}


	/// <summary>Gets the list of the server roles, for tests.</summary>
	internal CheckedListBox _RolesList
	{
		get { return _ListRoles; }
	}


	/// <summary>Gets the grid of the users, for tests.</summary>
	internal DataGridView _MappingsGrid
	{
		get { return _GridMappings; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the authentication box.</summary>
	private string _Type
	{
		get
		{
			return _ComboType.SelectedIndex switch
			{
				0 => SqlServerLoginDefinition.SQL,
				1 => SqlServerLoginDefinition.WINDOWS,
				_ => (_Original?.Type ?? SqlServerLoginDefinition.SQL)
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the password fields for SQL Server logins, and the options that the password policy allows.</summary>
	private void _UpdateFields()
	{
		if(IsReadOnly) { return; }

		bool sql = (_Type == SqlServerLoginDefinition.SQL);
		_TextPassword.Enabled = _TextConfirm.Enabled = _CheckPolicy.Enabled = sql;
		_CheckExpiration.Enabled = (sql && _CheckPolicy.Checked);
		_CheckMustChange.Enabled = (sql && _CheckPolicy.Checked && _CheckExpiration.Checked);
		if(!_CheckExpiration.Enabled) { _CheckExpiration.Checked = false; }
		if(!_CheckMustChange.Enabled) { _CheckMustChange.Checked = false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerLoginDefinition definition)
	{
		_TextName.Text = definition.Name;
		_ComboType.SelectedIndex = definition.Type switch
		{
			SqlServerLoginDefinition.SQL => 0,
			SqlServerLoginDefinition.WINDOWS => 1,
			_ => (_ComboType.Items.Count - 1)
		};
		_ComboType.Enabled = (_Original is null);
		_TextPassword.Text = _TextConfirm.Text = string.Empty;
		_CheckPolicy.Checked = definition.CheckPolicy;
		_CheckExpiration.Checked = definition.CheckExpiration;
		_CheckMustChange.Checked = definition.MustChange;
		_ComboDatabase.Text = (definition.DefaultDatabase ?? string.Empty);
		_ComboLanguage.Text = (definition.DefaultLanguage ?? string.Empty);
		_CheckEnabled.Checked = definition.IsEnabled;
		_SqlServerEditors._SetChecked(_ListRoles, definition.ServerRoles);

		_GridMappings.Rows.Clear();
		foreach(string i in _Lists.Databases.Concat(definition.Mappings.Select(m => m.Database)).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			SqlServerUserMapping? mapping = definition.Mappings.FirstOrDefault(m => string.Equals(m.Database, i, StringComparison.OrdinalIgnoreCase));
			int n = _GridMappings.Rows.Add((mapping is not null), i, (mapping?.User ?? string.Empty), (mapping?.DefaultSchema ?? string.Empty));
			_GridMappings.Rows[n].Tag = i;
			if(mapping?.User == "dbo") { _GridMappings.Rows[n].ReadOnly = true; }
		}
	}


	/// <inheritdoc/>
	protected override SqlServerLoginDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerLoginDefinition rval = (_Original?.Clone() ?? _Lists.Clone());
		rval.Name = _TextName.Text.Trim();
		rval.Type = _Type;
		rval.Password = ((_TextPassword.Text.Length == 0) ? null : _TextPassword.Text);
		if(_TextPassword.Text != _TextConfirm.Text) { error = "sqlserver:login.error.confirm".LookUp("The passwords do not match."); }
		rval.CheckPolicy = _CheckPolicy.Checked;
		rval.CheckExpiration = _CheckExpiration.Checked;
		rval.MustChange = _CheckMustChange.Checked;
		rval.DefaultDatabase = _SqlServerEditors._NullIfEmpty(_ComboDatabase.Text.Trim());
		rval.DefaultLanguage = _SqlServerEditors._NullIfEmpty(_ComboLanguage.Text.Trim());
		rval.IsEnabled = _CheckEnabled.Checked;
		rval.ServerRoles = _SqlServerEditors._GetChecked(_ListRoles);
		rval.Mappings = _GridMappings.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[_COL_MAP].Value is true)
										 .Select(m => new SqlServerUserMapping((string) m.Tag!, _SqlServerEditors._GetText(m, _COL_USER),
																			   _SqlServerEditors._NullIfEmpty(_SqlServerEditors._GetText(m, _COL_SCHEMA))))
										 .ToList();
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerLoginDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerLoginDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerLoginDefinition?> _LoadAsync(SqlServerLoginDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerLoginDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerLoginDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerLoginDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>A database has been mapped: the user gets the name of the login if it has none.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridMappings_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.ColumnIndex != _COL_MAP) || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _GridMappings.Rows[e.RowIndex];
		if((row.Cells[_COL_MAP].Value is true) && (_SqlServerEditors._GetText(row, _COL_USER).Length == 0)) { row.Cells[_COL_USER].Value = _TextName.Text.Trim(); }
	}
}
