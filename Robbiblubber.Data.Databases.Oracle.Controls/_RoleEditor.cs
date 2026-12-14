namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle roles (New › Role… and Properties… of a role).</summary>
/// <remarks><para>Pages: "General" with the name and the authentication; "Roles" and "System Privileges"
///          (<see cref="_GrantPages"/>).</para>
///          <para>The password is only changed if one is entered. Roles cannot be renamed. Roles that Oracle maintains and
///          common roles are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoleEditor: _DefinitionEditor<OracleRoleDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Authentications in the order of the combo box.</summary>
	private static readonly OracleAuthentication[] _Authentications = [OracleAuthentication.NONE, OracleAuthentication.PASSWORD, OracleAuthentication.PACKAGE,
																	   OracleAuthentication.EXTERNAL, OracleAuthentication.GLOBAL];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Authentication.</summary>
	private readonly ComboBox _ComboAuthentication = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Password.</summary>
	private readonly TextBox _TextPassword = new() { UseSystemPasswordChar = true };

	/// <summary>Confirmation of the password.</summary>
	private readonly TextBox _TextConfirm = new() { UseSystemPasswordChar = true };

	/// <summary>Schema of the package.</summary>
	private readonly TextBox _TextPackageSchema = new();

	/// <summary>Package.</summary>
	private readonly TextBox _TextPackage = new();

	/// <summary>Pages of the roles and system privileges.</summary>
	private readonly _GrantPages _Grants;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="folder">Folder "Roles", NULL if unknown.</param>
	/// <param name="usedNames">Names of the roles; a new role gets another name.</param>
	/// <param name="lists">Roles and system privileges to choose from.</param>
	/// <param name="original">Definition of the existing role, NULL for a new role.</param>
	internal _RoleEditor(ICatalog catalog, CatalogFolder? folder, IEnumerable<string> usedNames, _SecurityLists lists, OracleRoleDefinition? original):
						 base(catalog, folder, CatalogKind.Role, original)
	{
		Title = ((original is null) ? "oracle:role.title.new".LookUp("New Role") : "oracle:role.title.properties".LookUp("Role Properties: $name", ("name", original.Name)));

		_ComboAuthentication.Items.AddRange(["oracle:role.auth.none".LookUp("Not identified"), "oracle:role.auth.password".LookUp("Password"),
											 "oracle:role.auth.package".LookUp("Package (secure application role)"), "oracle:role.auth.external".LookUp("External (operating system)"),
											 "oracle:role.auth.global".LookUp("Global (directory service)")]);

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:role.authentication".LookUp("&Authentication:"), _ComboAuthentication);
		general.AddField("oracle:role.password".LookUp("&Password:"), _TextPassword);
		general.AddField("oracle:role.confirm".LookUp("Con&firm password:"), _TextConfirm);
		if(original is not null) { _OracleEditors._AddHint(general, "oracle:role.passwordhint".LookUp("Leave the password empty to keep it.")); }
		general.AddField("oracle:role.packageschema".LookUp("Package &schema:"), _TextPackageSchema);
		general.AddField("oracle:role.package".LookUp("Pac&kage:"), _TextPackage);
		_OracleEditors._AddHint(general, "oracle:role.packagehint".LookUp("The package enables the role with DBMS_SESSION.SET_ROLE; the schema is optional."));
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason);

		_Grants = new(lists.Roles.Where(m => m != original?.Name).ToList(), lists.Privileges, false);
		Pages = [general, _Grants.RolesPage, _Grants.PrivilegesPage];

		_Show(original ?? new OracleRoleDefinition(_OracleEditors._GetNewName("NEW_ROLE", usedNames)));
		if(IsReadOnly)
		{
			foreach(TextBox i in new[] { _TextName, _TextPassword, _TextConfirm, _TextPackageSchema, _TextPackage }) { i.ReadOnly = true; }
			_ComboAuthentication.Enabled = false;
			_Grants._SetReadOnly();
		}
		_UpdateFields();

		_Watch(_TextName, _ComboAuthentication, _TextPassword, _TextConfirm, _TextPackageSchema, _TextPackage);
		_Grants.Changed += (s, e) => _OnInputChanged();
		_ComboAuthentication.SelectedIndexChanged += (s, e) => _UpdateFields();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new role.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(ICatalog catalog, CatalogCommandContext context)
	{
		CatalogFolder? folder = _SecurityLists._GetFolder(catalog, context.Item, CatalogKind.Role);
		_SecurityLists lists = await _SecurityLists._LoadAsync(catalog, context.CancellationToken);

		using _RoleEditor editor = new(catalog, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), lists, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a role.</summary>
	/// <param name="role">Role.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the role no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem role, CatalogCommandContext context)
	{
		OracleRoleDefinition original = (await OracleRoleDefinition.LoadAsync(role.Catalog, role.Name, context.CancellationToken) ??
										 throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", role.Name))));
		_SecurityLists lists = await _SecurityLists._LoadAsync(role.Catalog, context.CancellationToken);

		using _RoleEditor editor = new(role.Catalog, (role.Parent as CatalogFolder), [], lists, original);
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


	/// <summary>Gets the box of the authentication, for tests.</summary>
	internal ComboBox _AuthenticationBox
	{
		get { return _ComboAuthentication; }
	}


	/// <summary>Gets the password field, for tests.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the field of the confirmation of the password, for tests.</summary>
	internal TextBox _ConfirmBox
	{
		get { return _TextConfirm; }
	}


	/// <summary>Gets the field of the package, for tests.</summary>
	internal TextBox _PackageBox
	{
		get { return _TextPackage; }
	}


	/// <summary>Gets the pages of the roles and system privileges, for tests.</summary>
	internal _GrantPages _GrantsPages
	{
		get { return _Grants; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the fields of the selected authentication.</summary>
	private void _UpdateFields()
	{
		if(IsReadOnly) { return; }

		OracleAuthentication authentication = _Authentications[Math.Max(_ComboAuthentication.SelectedIndex, 0)];
		_TextPassword.Enabled = _TextConfirm.Enabled = (authentication == OracleAuthentication.PASSWORD);
		_TextPackageSchema.Enabled = _TextPackage.Enabled = (authentication == OracleAuthentication.PACKAGE);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleRoleDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_ComboAuthentication.SelectedIndex = Math.Max(Array.IndexOf(_Authentications, definition.Authentication), 0);
		_TextPassword.Text = _TextConfirm.Text = string.Empty;
		_TextPackageSchema.Text = ((definition.PackageSchema is null) ? string.Empty : _OracleEditors._GetTypedName(definition.PackageSchema));
		_TextPackage.Text = ((definition.Package is null) ? string.Empty : _OracleEditors._GetTypedName(definition.Package));
		_Grants._Fill(definition.Roles, definition.Privileges);

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _TextName.ReadOnly = true; }
	}


	/// <inheritdoc/>
	protected override OracleRoleDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleRoleDefinition rval = (_Original?.Clone() ?? new OracleRoleDefinition(string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Authentication = _Authentications[Math.Max(_ComboAuthentication.SelectedIndex, 0)];
		rval.Password = ((_TextPassword.Text.Length == 0) ? null : _TextPassword.Text);
		if(_TextPassword.Text != _TextConfirm.Text) { error = "oracle:role.error.confirm".LookUp("The passwords do not match."); }

		string schema = _TextPackageSchema.Text.Trim(), package = _TextPackage.Text.Trim();
		rval.PackageSchema = ((schema.Length == 0) ? null : _OracleEditors._GetStoredName(schema));
		rval.Package = ((package.Length == 0) ? null : _OracleEditors._GetStoredName(package));

		_Grants._Read(rval.Roles, rval.Privileges);
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleRoleDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleRoleDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleRoleDefinition?> _LoadAsync(OracleRoleDefinition definition, CancellationToken cancellationToken)
	{
		return OracleRoleDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleRoleDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleRoleDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
