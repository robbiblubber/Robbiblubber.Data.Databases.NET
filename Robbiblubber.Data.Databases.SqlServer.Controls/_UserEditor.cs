namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the users of SQL Server databases (New › User… and Properties… of a user).</summary>
/// <remarks><para>The page "General" has the name, the database, the type (with login or without login), the login and the
///          default schema; "Roles" the roles of the database the user is a member of.</para>
///          <para>The type of an existing user cannot be changed; its login can be changed (<c>ALTER USER … WITH LOGIN</c>), for
///          example for a user whose login has been dropped.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _UserEditor: _DefinitionEditor<SqlServerUserDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition with the lists of the database.</summary>
	private readonly SqlServerUserDefinition _Lists;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Login.</summary>
	private readonly ComboBox _ComboLogin = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Default schema.</summary>
	private readonly ComboBox _ComboSchema = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Roles.</summary>
	private readonly CheckedListBox _ListRoles;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database item.</param>
	/// <param name="folder">Folder of the users, NULL if unknown.</param>
	/// <param name="usedNames">Names of the users; a new user gets another name.</param>
	/// <param name="original">Definition of the existing user; for a new user a definition without name that holds the
	///                        lists.</param>
	/// <param name="isNew">Determines if the user is new.</param>
	internal _UserEditor(ICatalog catalog, SqlServerDatabaseItem database, ICatalogItem? folder, IEnumerable<string> usedNames, SqlServerUserDefinition original, bool isNew):
						 base(catalog, _SqlServerEditors._Database(database), folder, CatalogKind.User, (isNew ? null : original))
	{
		_Lists = original;
		Title = (isNew ? "sqlserver:user.title.new".LookUp("New User") : "sqlserver:user.title.properties".LookUp("User Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.database".LookUp("Database:"), _TextDatabase);
		_ComboType.Items.AddRange(["sqlserver:user.type.login".LookUp("User of a login"), "sqlserver:user.type.nologin".LookUp("User without login")]);
		if(original.Type is not (SqlServerUserDefinition.LOGIN or SqlServerUserDefinition.WITHOUT_LOGIN)) { _ComboType.Items.Add(original.Type); }
		general.AddField("sqlserver:user.type".LookUp("&Type:"), _ComboType);
		_ComboLogin.Items.AddRange(original.Logins.ToArray<object>());
		general.AddField("sqlserver:user.login".LookUp("&Login:"), _ComboLogin);
		_ComboSchema.Items.AddRange(original.Schemas.ToArray<object>());
		general.AddField("sqlserver:user.schema".LookUp("Default &schema:"), _ComboSchema);
		if(isNew) { _SqlServerEditors._AddHint(general, "sqlserver:user.schemahint".LookUp("Empty for dbo.")); }
		_SqlServerEditors._AddFooter(general, original.ReadOnlyReason);

		CatalogEditorPage roles = new("sqlserver:user.page.roles".LookUp("Roles"));
		_ListRoles = _SqlServerEditors._CreateCheckedList(original.AvailableRoles);
		roles.AddFill(_ListRoles);
		_SqlServerEditors._AddHint(roles, "sqlserver:user.roleshint".LookUp("Every user is a member of public."));
		Pages = [general, roles];

		_TextDatabase.Text = database.Name;
		if(isNew)
		{
			SqlServerUserDefinition definition = original.Clone();
			definition.Name = _SqlServerEditors._GetNewName("NewUser", usedNames);
			_Show(definition);
		}
		else
		{
			_Show(original);
			if(IsReadOnly)
			{
				foreach(Control i in new Control[] { _TextName, _ComboLogin, _ComboSchema, _ListRoles }) { i.Enabled = false; }
			}
		}
		_UpdateLogin();

		_Watch(_TextName, _ComboType, _ComboLogin, _ComboSchema);
		_SqlServerEditors._WatchList(_ListRoles, _OnInputChanged);
		_ComboType.SelectedIndexChanged += (s, e) => _UpdateLogin();
		_ComboLogin.SelectedIndexChanged += _ComboLogin_SelectedIndexChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new user.</summary>
	/// <param name="database">Database.</param>
	/// <param name="item">Database or folder of the users.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerDatabaseItem database, ICatalogItem item, CatalogCommandContext context)
	{
		SqlServerUserDefinition lists = (await SqlServerUserDefinition.LoadAsync(database.Catalog, _SqlServerEditors._Database(database), null, context.CancellationToken))!;
		CatalogFolder? folder = await _SqlServerEditors._FindFolderAsync(item, CatalogKind.User, context.CancellationToken);

		using _UserEditor editor = new(database.Catalog, database, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), lists, true);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a user.</summary>
	/// <param name="user">User.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem user, CatalogCommandContext context)
	{
		SqlServerDatabaseItem database = (user.Database ?? throw new InvalidOperationException("The user has no database."));
		SqlServerUserDefinition original = (await SqlServerUserDefinition.LoadAsync(user.Catalog, _SqlServerEditors._Database(database), user.Name, context.CancellationToken) ??
											throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", user.Name))));

		using _UserEditor editor = new(user.Catalog, database, user.Parent, [], original, false);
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


	/// <summary>Gets the type box, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the login box, for tests.</summary>
	internal ComboBox _LoginBox
	{
		get { return _ComboLogin; }
	}


	/// <summary>Gets the default schema box, for tests.</summary>
	internal ComboBox _SchemaBox
	{
		get { return _ComboSchema; }
	}


	/// <summary>Gets the list of the roles, for tests.</summary>
	internal CheckedListBox _RolesList
	{
		get { return _ListRoles; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the type box.</summary>
	private string _Type
	{
		get
		{
			return _ComboType.SelectedIndex switch
			{
				0 => SqlServerUserDefinition.LOGIN,
				1 => SqlServerUserDefinition.WITHOUT_LOGIN,
				_ => (_Original?.Type ?? SqlServerUserDefinition.LOGIN)
			};
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the login for users of a login.</summary>
	private void _UpdateLogin()
	{
		if(!IsReadOnly) { _ComboLogin.Enabled = (_Type == SqlServerUserDefinition.LOGIN); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerUserDefinition definition)
	{
		_TextName.Text = definition.Name;
		_ComboType.SelectedIndex = definition.Type switch
		{
			SqlServerUserDefinition.LOGIN => 0,
			SqlServerUserDefinition.WITHOUT_LOGIN => 1,
			_ => (_ComboType.Items.Count - 1)
		};
		_ComboType.Enabled = (_Original is null);
		_ComboLogin.Text = (definition.Login ?? string.Empty);
		_ComboSchema.Text = (definition.DefaultSchema ?? string.Empty);
		_SqlServerEditors._SetChecked(_ListRoles, definition.Roles);
	}


	/// <inheritdoc/>
	protected override SqlServerUserDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerUserDefinition rval = (_Original?.Clone() ?? _Lists.Clone());
		rval.Name = _TextName.Text.Trim();
		rval.Type = _Type;
		rval.Login = ((rval.Type == SqlServerUserDefinition.LOGIN) ? _SqlServerEditors._NullIfEmpty(_ComboLogin.Text.Trim()) : null);
		rval.DefaultSchema = _SqlServerEditors._NullIfEmpty(_ComboSchema.Text.Trim());
		rval.Roles = _SqlServerEditors._GetChecked(_ListRoles);
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerUserDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerUserDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerUserDefinition?> _LoadAsync(SqlServerUserDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerUserDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerUserDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerUserDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>A login has been chosen: a new user that still has its proposed name gets the name of the login.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboLogin_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Filling || (_Original is not null) || (_ComboLogin.SelectedItem is not string login)) { return; }
		if(_TextName.Text.StartsWith("NewUser", StringComparison.Ordinal)) { _TextName.Text = login; }
	}
}
