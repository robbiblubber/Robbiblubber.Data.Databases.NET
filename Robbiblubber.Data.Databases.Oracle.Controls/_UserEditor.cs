namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle users (New › User… and Properties… of a user).</summary>
/// <remarks><para>Pages: "General" with the name, the authentication, the password, the account status, the tablespaces and the
///          profile; "Quotas"; "Roles" and "System Privileges" (<see cref="_GrantPages"/>).</para>
///          <para>The password is only changed if one is entered. Users cannot be renamed. Users that Oracle maintains and
///          common users are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _UserEditor: _DefinitionEditor<OracleUserDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Authentications in the order of the combo box.</summary>
	private static readonly OracleAuthentication[] _Authentications = [OracleAuthentication.PASSWORD, OracleAuthentication.EXTERNAL, OracleAuthentication.GLOBAL, OracleAuthentication.NONE];

	/// <summary>Column of the tablespace of a quota.</summary>
	private const int _COL_TABLESPACE = 0;

	/// <summary>Column of the size of a quota.</summary>
	private const int _COL_SIZE = 1;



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

	/// <summary>External or global name.</summary>
	private readonly TextBox _TextExternal = new();

	/// <summary>"Password expired" check box.</summary>
	private readonly CheckBox _CheckExpired = new() { AutoSize = true };

	/// <summary>"Account locked" check box.</summary>
	private readonly CheckBox _CheckLocked = new() { AutoSize = true };

	/// <summary>Account status.</summary>
	private readonly TextBox _TextStatus = new() { ReadOnly = true };

	/// <summary>Default tablespace.</summary>
	private readonly ComboBox _ComboTablespace = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Temporary tablespace.</summary>
	private readonly ComboBox _ComboTemporary = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Profile.</summary>
	private readonly ComboBox _ComboProfile = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Grid of the quotas.</summary>
	private readonly DataGridView _GridQuotas = _OracleEditors._CreateGrid();

	/// <summary>Column of the tablespaces of the quotas.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnTablespace;

	/// <summary>"Add" button of the quotas.</summary>
	private readonly Button _ButtonAdd = _OracleEditors._CreateButton("oracle:user.quota.add".LookUp("&Add"));

	/// <summary>"Remove" button of the quotas.</summary>
	private readonly Button _ButtonRemove = _OracleEditors._CreateButton("oracle:user.quota.remove".LookUp("&Remove"));

	/// <summary>Pages of the roles and system privileges.</summary>
	private readonly _GrantPages _Grants;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="folder">Folder "Users", NULL if unknown.</param>
	/// <param name="usedNames">Names of the users; a new user gets another name.</param>
	/// <param name="lists">Roles, system privileges, permanent and temporary tablespaces and profiles to choose from.</param>
	/// <param name="original">Definition of the existing user, NULL for a new user.</param>
	internal _UserEditor(ICatalog catalog, CatalogFolder? folder, IEnumerable<string> usedNames, _SecurityLists lists, OracleUserDefinition? original):
						 base(catalog, folder, CatalogKind.User, original)
	{
		Title = ((original is null) ? "oracle:user.title.new".LookUp("New User") : "oracle:user.title.properties".LookUp("User Properties: $name", ("name", original.Name)));

		_ComboAuthentication.Items.AddRange(["oracle:user.auth.password".LookUp("Password"), "oracle:user.auth.external".LookUp("External (operating system)"),
											 "oracle:user.auth.global".LookUp("Global (directory service)"), "oracle:user.auth.none".LookUp("None (schema only, no sign-in)")]);
		_ComboTablespace.Items.Add(string.Empty);
		_ComboTablespace.Items.AddRange(lists.Tablespaces.ToArray<object>());
		_ComboTemporary.Items.Add(string.Empty);
		_ComboTemporary.Items.AddRange(lists.TemporaryTablespaces.ToArray<object>());
		_ComboProfile.Items.AddRange(lists.Profiles.ToArray<object>());

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:user.authentication".LookUp("&Authentication:"), _ComboAuthentication);
		general.AddField("oracle:user.password".LookUp("&Password:"), _TextPassword);
		general.AddField("oracle:user.confirm".LookUp("Con&firm password:"), _TextConfirm);
		if(original is not null) { _OracleEditors._AddHint(general, "oracle:user.passwordhint".LookUp("Leave the password empty to keep it.")); }
		general.AddField("oracle:user.external".LookUp("E&xternal name:"), _TextExternal);
		_OracleEditors._AddHint(general, "oracle:user.externalhint".LookUp("Distinguished name of a global user; optional for external users."));
		_CheckExpired.Text = "oracle:user.expired".LookUp("Password e&xpired: the user must change it at the next sign-in");
		general.AddField(string.Empty, _CheckExpired);
		_CheckLocked.Text = "oracle:user.locked".LookUp("Account &locked");
		general.AddField(string.Empty, _CheckLocked);
		if(original is not null) { general.AddField("oracle:user.status".LookUp("Account status:"), _TextStatus); }
		general.AddField("oracle:user.tablespace".LookUp("&Default tablespace:"), _ComboTablespace);
		general.AddField("oracle:user.temporary".LookUp("&Temporary tablespace:"), _ComboTemporary);
		_OracleEditors._AddHint(general, "oracle:user.tablespacehint".LookUp("Empty for the defaults of the database."));
		general.AddField("oracle:user.profile".LookUp("P&rofile:"), _ComboProfile);
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason);

		_ColumnTablespace = _OracleEditors._ComboColumn("oracle:user.quota.tablespace".LookUp("Tablespace"), 60F, lists.Tablespaces);
		_GridQuotas.Columns.Add(_ColumnTablespace);
		_GridQuotas.Columns.Add(_OracleEditors._TextColumn("oracle:user.quota.size".LookUp("Quota"), 40F));
		CatalogEditorPage quotas = new("oracle:user.page.quotas".LookUp("Quotas"));
		quotas.AddFill(_OracleEditors._CreateGridPanel(_GridQuotas, _ButtonAdd, _ButtonRemove));
		_OracleEditors._AddHint(quotas, "oracle:user.quotahint".LookUp("A size such as 100M or 2G, or UNLIMITED. Removing a quota sets it to 0; the data stays."));

		_Grants = new(lists.Roles, lists.Privileges, true);
		Pages = [general, quotas, _Grants.RolesPage, _Grants.PrivilegesPage];

		_Show(original ?? new OracleUserDefinition(_OracleEditors._GetNewName("NEW_USER", usedNames)));
		if(IsReadOnly)
		{
			foreach(TextBox i in new[] { _TextName, _TextPassword, _TextConfirm, _TextExternal }) { i.ReadOnly = true; }
			_ComboAuthentication.Enabled = _ComboTablespace.Enabled = _ComboTemporary.Enabled = _ComboProfile.Enabled = _CheckExpired.Enabled = _CheckLocked.Enabled = false;
			_GridQuotas.ReadOnly = true;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = false;
			_Grants._SetReadOnly();
		}
		_UpdateFields();

		_Watch(_TextName, _ComboAuthentication, _TextPassword, _TextConfirm, _TextExternal, _CheckExpired, _CheckLocked, _ComboTablespace, _ComboTemporary, _ComboProfile);
		_OracleEditors._WatchGrid(_GridQuotas, _OnInputChanged);
		_Grants.Changed += (s, e) => _OnInputChanged();
		_ComboAuthentication.SelectedIndexChanged += (s, e) => _UpdateFields();
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => { if(_GridQuotas.SelectedRows.Count > 0) { _GridQuotas.Rows.Remove(_GridQuotas.SelectedRows[0]); } };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new user.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(ICatalog catalog, CatalogCommandContext context)
	{
		CatalogFolder? folder = _SecurityLists._GetFolder(catalog, context.Item, CatalogKind.User);
		_SecurityLists lists = await _SecurityLists._LoadAsync(catalog, context.CancellationToken);

		using _UserEditor editor = new(catalog, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), lists, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a user.</summary>
	/// <param name="user">User.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem user, CatalogCommandContext context)
	{
		OracleUserDefinition original = (await OracleUserDefinition.LoadAsync(user.Catalog, user.Name, context.CancellationToken) ??
										 throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", user.Name))));
		_SecurityLists lists = await _SecurityLists._LoadAsync(user.Catalog, context.CancellationToken);

		using _UserEditor editor = new(user.Catalog, (user.Parent as CatalogFolder), [], lists, original);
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


	/// <summary>Gets the "Account locked" check box, for tests.</summary>
	internal CheckBox _LockedBox
	{
		get { return _CheckLocked; }
	}


	/// <summary>Gets the box of the default tablespace, for tests.</summary>
	internal ComboBox _TablespaceBox
	{
		get { return _ComboTablespace; }
	}


	/// <summary>Gets the box of the profile, for tests.</summary>
	internal ComboBox _ProfileBox
	{
		get { return _ComboProfile; }
	}


	/// <summary>Gets the grid of the quotas, for tests.</summary>
	internal DataGridView _QuotasGrid
	{
		get { return _GridQuotas; }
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
		_TextPassword.Enabled = _TextConfirm.Enabled = _CheckExpired.Enabled = (authentication == OracleAuthentication.PASSWORD);
		_TextExternal.Enabled = (authentication is OracleAuthentication.EXTERNAL or OracleAuthentication.GLOBAL);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleUserDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_ComboAuthentication.SelectedIndex = Math.Max(Array.IndexOf(_Authentications, definition.Authentication), 0);
		_TextPassword.Text = _TextConfirm.Text = string.Empty;
		_TextExternal.Text = (definition.ExternalName ?? string.Empty);
		_CheckExpired.Checked = definition.PasswordExpired;
		_CheckLocked.Checked = definition.Locked;
		_TextStatus.Text = (definition.AccountStatus ?? string.Empty);
		foreach((ComboBox box, string? value) in new[] { (_ComboTablespace, definition.DefaultTablespace), (_ComboTemporary, definition.TemporaryTablespace), (_ComboProfile, definition.Profile) })
		{
			if((value is not null) && (!box.Items.Contains(value))) { box.Items.Add(value); }
			box.SelectedItem = (value ?? string.Empty);
		}

		_GridQuotas.Rows.Clear();
		foreach(OracleQuota i in definition.Quotas)
		{
			_OracleEditors._AddItem(_ColumnTablespace, i.Tablespace);
			_GridQuotas.Rows.Add(i.Tablespace, ((i.Bytes is long b) ? OracleSecurity.FormatSize(b) : OracleProfileLimit.UNLIMITED));
		}
		_Grants._Fill(definition.Roles, definition.Privileges);

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _TextName.ReadOnly = true; }
	}


	/// <inheritdoc/>
	protected override OracleUserDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleUserDefinition rval = (_Original?.Clone() ?? new OracleUserDefinition(string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Authentication = _Authentications[Math.Max(_ComboAuthentication.SelectedIndex, 0)];
		rval.Password = ((_TextPassword.Text.Length == 0) ? null : _TextPassword.Text);
		if(_TextPassword.Text != _TextConfirm.Text) { error = "oracle:user.error.confirm".LookUp("The passwords do not match."); }
		rval.ExternalName = _OracleEditors._NullIfEmpty(_TextExternal.Text.Trim());
		rval.PasswordExpired = _CheckExpired.Checked;
		rval.Locked = _CheckLocked.Checked;
		rval.DefaultTablespace = _OracleEditors._NullIfEmpty((_ComboTablespace.SelectedItem as string) ?? string.Empty);
		rval.TemporaryTablespace = _OracleEditors._NullIfEmpty((_ComboTemporary.SelectedItem as string) ?? string.Empty);
		rval.Profile = ((_ComboProfile.SelectedItem as string) ?? OracleProfileDefinition.DEFAULT);

		rval.Quotas.Clear();
		foreach(DataGridViewRow i in _GridQuotas.Rows)
		{
			string tablespace = _OracleEditors._GetText(i, _COL_TABLESPACE), size = _OracleEditors._GetText(i, _COL_SIZE);
			if(tablespace.Length == 0) { continue; }

			long? bytes = (size.Equals(OracleProfileLimit.UNLIMITED, StringComparison.OrdinalIgnoreCase) ? null : OracleSecurity.ParseSize(size));
			if((bytes is null) && (!size.Equals(OracleProfileLimit.UNLIMITED, StringComparison.OrdinalIgnoreCase)))
			{
				error ??= "oracle:user.error.quota".LookUp("The quota on $tablespace is a size such as 100M or UNLIMITED.", ("tablespace", tablespace));
			}
			rval.Quotas.Add(new OracleQuota(tablespace, bytes));
		}
		_Grants._Read(rval.Roles, rval.Privileges);
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleUserDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleUserDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleUserDefinition?> _LoadAsync(OracleUserDefinition definition, CancellationToken cancellationToken)
	{
		return OracleUserDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleUserDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleUserDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a quota on the first tablespace that has none, unlimited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = _GridQuotas.Rows.Cast<DataGridViewRow>().Select(m => _OracleEditors._GetText(m, _COL_TABLESPACE)).ToHashSet(StringComparer.Ordinal);
		if(_ColumnTablespace.Items.Cast<string>().FirstOrDefault(m => !used.Contains(m)) is not string tablespace) { return; }

		int n = _GridQuotas.Rows.Add(tablespace, OracleProfileLimit.UNLIMITED);
		_OracleEditors._Edit(_GridQuotas, _GridQuotas.Rows[n], _COL_SIZE);
	}
}
