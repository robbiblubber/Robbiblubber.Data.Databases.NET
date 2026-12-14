namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MongoDB users (<see cref="MongoDbUserDefinition"/>).</summary>
/// <remarks><para>The page "General" has the name, the password and the mechanisms; of an existing user the name cannot be changed,
///          and an empty password keeps the password. "Roles" lists the roles of the database and of <c>admin</c>; roles of other
///          databases are added as <c>role@db</c>. "Custom Data" and "Restrictions" take documents and arrays in the shell
///          syntax.</para>
///          <para>Users of <c>$external</c> have no password and no mechanisms.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _UserEditor: _DefinitionEditor<MongoDbUserDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Template with the roles and users of the database.</summary>
	private readonly MongoDbUserDefinition _Template;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Password.</summary>
	private readonly TextBox _TextPassword = _MongoDbEditors._CreatePasswordBox();

	/// <summary>Confirmation of the password.</summary>
	private readonly TextBox _TextConfirm = _MongoDbEditors._CreatePasswordBox();

	/// <summary>Mechanism SCRAM-SHA-256.</summary>
	private readonly CheckBox _CheckSha256 = new() { Text = "SCRAM-SHA-256", AutoSize = true, Margin = new Padding(0, 3, 12, 3) };

	/// <summary>Mechanism SCRAM-SHA-1.</summary>
	private readonly CheckBox _CheckSha1 = new() { Text = "SCRAM-SHA-1", AutoSize = true, Margin = new Padding(0, 3, 12, 3) };

	/// <summary>Roles.</summary>
	private readonly CheckedListBox _ListRoles;

	/// <summary>Role of another database to add.</summary>
	private readonly TextBox _TextOther = new() { Width = 240 };

	/// <summary>"Add" button for <see cref="_TextOther"/>.</summary>
	private readonly Button _ButtonAdd;

	/// <summary>Custom data.</summary>
	private readonly SqlEditor _CustomData;

	/// <summary>Authentication restrictions.</summary>
	private readonly SqlEditor _Restrictions;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder of the users, NULL if it is not known.</param>
	/// <param name="template">Template of a new user, or the definition of an existing user.</param>
	/// <param name="isNew">Determines if a user is created.</param>
	/// <param name="context">Context of the command, NULL for tests.</param>
	internal _UserEditor(ICatalog catalog, CatalogFolder? folder, MongoDbUserDefinition template, bool isNew, CatalogCommandContext? context):
						 base(catalog, template.Database, folder, CatalogKind.User, (isNew ? null : template))
	{
		_Template = template;
		_ListRoles = _MongoDbEditors._CreateCheckedList(template.AvailableRoles);
		_ButtonAdd = _MongoDbEditors._CreateButton("mongodb:user.addrole".LookUp("&Add"));
		_ButtonAdd.Margin = new Padding(6, 0, 0, 0);
		_CustomData = _MongoDbEditors._CreateShellEditor(context);
		_Restrictions = _MongoDbEditors._CreateShellEditor(context);
		Title = (isNew ? "mongodb:user.title.new".LookUp("New User")
					   : "mongodb:user.title.properties".LookUp("User Properties: $name", ("name", template.QualifiedName)));

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		general.AddField("mongodb:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("mongodb:editor.database".LookUp("Database:"), _TextDatabase);
		if(!template.IsExternal)
		{
			general.AddField((isNew ? "mongodb:user.password".LookUp("&Password:") : "mongodb:user.newpassword".LookUp("New &password:")), _TextPassword);
			general.AddField("mongodb:user.confirm".LookUp("&Confirm:"), _TextConfirm);
			FlowLayoutPanel mechanisms = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
			mechanisms.Controls.AddRange([_CheckSha256, _CheckSha1]);
			general.AddField("mongodb:user.mechanisms".LookUp("Mechanisms:"), mechanisms);
		}
		_MongoDbEditors._AddFooter(general, template.IsExternal ? "mongodb:user.externalhint".LookUp("Users of $external sign in with x.509, LDAP or Kerberos and have no password here.")
																: (isNew ? null : "mongodb:user.passwordhint".LookUp("Leave the password empty to keep it. Users cannot be renamed.")));

		CatalogEditorPage roles = new("mongodb:user.page.roles".LookUp("Roles"));
		roles.AddFill(_ListRoles);
		FlowLayoutPanel other = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		other.Controls.AddRange([_TextOther, _ButtonAdd]);
		roles.AddField("mongodb:user.otherrole".LookUp("&Other role:"), other);
		_MongoDbEditors._AddHint(roles, "mongodb:user.otherhint".LookUp("A role of another database, as role@database, for example read@reports."));

		CatalogEditorPage custom = new("mongodb:user.page.customdata".LookUp("Custom Data"));
		_MongoDbEditors._AddHint(custom, "mongodb:user.customdatahint".LookUp("Any document that is stored with the user, for example { team: \"sales\" }; empty for none."));
		custom.AddFill(_CustomData);

		CatalogEditorPage restrictions = new("mongodb:user.page.restrictions".LookUp("Restrictions"));
		_MongoDbEditors._AddHint(restrictions, "mongodb:user.restrictionshint".LookUp("Addresses the user may sign in from, for example [{ clientSource: [\"10.0.0.0/8\"], serverAddress: [\"10.0.0.5\"] }]; empty for any."));
		restrictions.AddFill(_Restrictions);
		Pages = [general, roles, custom, restrictions];

		if(isNew)
		{
			MongoDbUserDefinition definition = template.Clone();
			definition.Name = _MongoDbEditors._GetNewName("newUser", template.Users);
			_Show(definition);
		}
		else
		{
			_Show(template);
			_TextName.ReadOnly = true;
		}

		_Watch(_TextName, _TextPassword, _TextConfirm, _CheckSha256, _CheckSha1, _CustomData, _Restrictions);
		_MongoDbEditors._WatchList(_ListRoles, _OnInputChanged);
		_TextOther.TextChanged += (s, e) => _UpdateAdd();
		_ButtonAdd.Click += (s, e) => _AddOther();
		_UpdateAdd();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new user.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the command.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		MongoDbUserDefinition template = (await MongoDbUserDefinition.LoadAsync(database.Catalog, database.Name, null, context.CancellationToken))!;
		CatalogFolder? folder = await _MongoDbEditors._GetFolderAsync(database, CatalogKind.User, context.CancellationToken);

		using _UserEditor editor = new(database.Catalog, folder, template, true, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an existing user.</summary>
	/// <param name="user">User.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the command.</returns>
	internal static async Task<CatalogCommandResult> _EditAsync(MongoDbUserItem user, CatalogCommandContext context)
	{
		MongoDbUserDefinition original = (await MongoDbUserDefinition.LoadAsync(user.Catalog, user.Database, user.Name, context.CancellationToken) ??
										  throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", user.QualifiedName))));

		using _UserEditor editor = new(user.Catalog, (user.Parent as CatalogFolder), original, false, context);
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


	/// <summary>Gets the password field, for tests.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the confirmation field, for tests.</summary>
	internal TextBox _ConfirmBox
	{
		get { return _TextConfirm; }
	}


	/// <summary>Gets the list of roles, for tests.</summary>
	internal CheckedListBox _RolesList
	{
		get { return _ListRoles; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the "Add" button if the other role is valid and not in the list yet.</summary>
	private void _UpdateAdd()
	{
		MongoDbRoleReference? role = MongoDbRoleReference.Parse(_TextOther.Text, _Database);
		_ButtonAdd.Enabled = ((role is not null) && (role.Role.Length > 0) && (!_ListRoles.Items.Cast<string>().Contains(role.ToString(), StringComparer.Ordinal)));
	}


	/// <summary>Adds the other role to the list and checks it.</summary>
	private void _AddOther()
	{
		if(MongoDbRoleReference.Parse(_TextOther.Text, _Database) is not MongoDbRoleReference role) { return; }

		int n = _ListRoles.Items.Add(role.ToString());
		_ListRoles.SetItemChecked(n, true);
		_TextOther.Text = string.Empty;
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(MongoDbUserDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextDatabase.Text = definition.Database;
		_TextPassword.Text = _TextConfirm.Text = string.Empty;
		_CheckSha256.Checked = definition.Mechanisms.Contains("SCRAM-SHA-256");
		_CheckSha1.Checked = definition.Mechanisms.Contains("SCRAM-SHA-1");
		_MongoDbEditors._SetChecked(_ListRoles, definition.Roles.Select(m => m.ToString()));
		_CustomData.Text = (definition.CustomData ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
		_Restrictions.Text = (definition.AuthenticationRestrictions ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override MongoDbUserDefinition _GetDefinition(out string? error)
	{
		error = null;
		MongoDbUserDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _TextName.Text.Trim();

		if(!rval.IsExternal)
		{
			if(_TextPassword.Text != _TextConfirm.Text) { error = "mongodb:user.error.confirm".LookUp("The passwords do not match."); }
			rval.Password = (((_Original is not null) && (_TextPassword.Text.Length == 0)) ? null : _TextPassword.Text);
			rval.Mechanisms = MongoDbUserDefinition.AllMechanisms.Where(m => ((m == "SCRAM-SHA-256") ? _CheckSha256.Checked : _CheckSha1.Checked)).ToList();
		}
		rval.Roles = MongoDbRoleReference._Sort(_MongoDbEditors._GetChecked(_ListRoles).Select(m => MongoDbRoleReference.Parse(m, rval.Database)).OfType<MongoDbRoleReference>());
		rval.CustomData = _MongoDbEditors._NullIfEmpty(_CustomData.Text.ReplaceLineEndings("\n"));
		rval.AuthenticationRestrictions = _MongoDbEditors._NullIfEmpty(_Restrictions.Text.ReplaceLineEndings("\n"));
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(MongoDbUserDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(MongoDbUserDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override async Task<MongoDbUserDefinition?> _LoadAsync(MongoDbUserDefinition definition, CancellationToken cancellationToken)
	{
		return await MongoDbUserDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(MongoDbUserDefinition definition)
	{
		return definition.Name;
	}
}
