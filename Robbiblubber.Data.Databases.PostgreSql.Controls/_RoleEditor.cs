namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL roles (New › User…, New › Role… and Properties… of a user or role).</summary>
/// <remarks><para>Pages: "General" with the name, "Can log in", the password, its expiry, the connection limit and the comment;
///          "Attributes" with superuser, CREATEDB, CREATEROLE, INHERIT, REPLICATION and BYPASSRLS; "Member of" with the roles the
///          role belongs to, each with ADMIN OPTION.</para>
///          <para>The password is only changed if one is entered; "Remove password" sets it to NULL. It is sent as a SCRAM
///          verifier. Predefined roles are shown read-only.</para>
///          <para>A user is a role that can log in. The title says "User" or "Role" as the editor was opened; the role is selected
///          afterwards in the folder "Users" or "Roles", depending on "Can log in".</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoleEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the role column of the membership grid.</summary>
	private const int _ROLE = 0;

	/// <summary>Index of the admin column of the membership grid.</summary>
	private const int _ADMIN = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Definition of the role in the database, NULL for a new role.</summary>
	private PostgreSqlRoleDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlRoleDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Attributes" page.</summary>
	private readonly CatalogEditorPage _PageAttributes;

	/// <summary>"Member of" page.</summary>
	private readonly CatalogEditorPage _PageMembers;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>"Can log in".</summary>
	private readonly CheckBox _CheckLogin = new() { AutoSize = true };

	/// <summary>Password.</summary>
	private readonly TextBox _TextPassword = new() { UseSystemPasswordChar = true };

	/// <summary>Password, repeated.</summary>
	private readonly TextBox _TextConfirm = new() { UseSystemPasswordChar = true };

	/// <summary>"Remove password".</summary>
	private readonly CheckBox _CheckNoPassword = new() { AutoSize = true };

	/// <summary>Expiry of the password.</summary>
	private readonly TextBox _TextValidUntil = new();

	/// <summary>Connection limit.</summary>
	private readonly TextBox _TextLimit = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>"Superuser".</summary>
	private readonly CheckBox _CheckSuperuser = new() { AutoSize = true };

	/// <summary>"Can create databases".</summary>
	private readonly CheckBox _CheckCreateDb = new() { AutoSize = true };

	/// <summary>"Can create roles".</summary>
	private readonly CheckBox _CheckCreateRole = new() { AutoSize = true };

	/// <summary>"Inherits privileges".</summary>
	private readonly CheckBox _CheckInherit = new() { AutoSize = true };

	/// <summary>"Replication".</summary>
	private readonly CheckBox _CheckReplication = new() { AutoSize = true };

	/// <summary>"Bypasses row level security".</summary>
	private readonly CheckBox _CheckBypassRls = new() { AutoSize = true };

	/// <summary>Grid of the memberships.</summary>
	private readonly DataGridView _GridMembers = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add" button of the memberships.</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove" button of the memberships.</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>Names of the roles of the server.</summary>
	private readonly string[] _Roles;

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="roles">Names of the roles of the server.</param>
	/// <param name="original">Definition of the existing role, NULL for a new role.</param>
	/// <param name="login">Determines if a new role can log in (a new user); ignored for an existing role.</param>
	internal _RoleEditor(ICatalog catalog, IReadOnlyList<string> roles, PostgreSqlRoleDefinition? original, bool login = false)
	{
		_Catalog = catalog;
		_Original = original;
		_Roles = roles.Where(m => m != original?.Name).ToArray();

		if(original is null)
		{
			Title = (login ? "postgresql:role.title.newuser".LookUp("New User") : "postgresql:role.title.new".LookUp("New Role"));
		}
		else if(original.CanLogin) { Title = "postgresql:role.title.userproperties".LookUp("User Properties: $name", ("name", original.Name)); }
		else { Title = "postgresql:role.title.properties".LookUp("Role Properties: $name", ("name", original.Name)); }

		_PageGeneral = new("postgresql:role.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:role.name".LookUp("&Name:"), _TextName);
		_CheckLogin.Text = "postgresql:role.canlogin".LookUp("Can &log in (user)");
		_PageGeneral.AddField(string.Empty, _CheckLogin);
		_PageGeneral.AddField("postgresql:role.password".LookUp("&Password:"), _TextPassword);
		_PageGeneral.AddField("postgresql:role.confirm".LookUp("Con&firm password:"), _TextConfirm);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true,
														 Text = ((original is null) ? "postgresql:role.passwordhint.new".LookUp("Leave it empty for a role without password.")
																					: "postgresql:role.passwordhint".LookUp("Leave it empty to keep the password.")) });
		if(original is not null)
		{
			_CheckNoPassword.Text = "postgresql:role.nopassword".LookUp("&Remove the password");
			_PageGeneral.AddField(string.Empty, _CheckNoPassword);
		}
		_PageGeneral.AddField("postgresql:role.validuntil".LookUp("Password &valid until:"), _TextValidUntil);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:role.validuntilhint".LookUp("For example 2027-12-31. Leave it empty for no expiry.") });
		_PageGeneral.AddField("postgresql:role.connectionlimit".LookUp("Connection &limit:"), _TextLimit);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:role.connectionlimithint".LookUp("Leave it empty for no limit.") });
		_PageGeneral.AddField("postgresql:role.comment".LookUp("C&omment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }

		_PageAttributes = new("postgresql:role.page.attributes".LookUp("Attributes"));
		_CheckSuperuser.Text = "postgresql:role.superuser".LookUp("&Superuser (bypasses all checks)");
		_CheckCreateDb.Text = "postgresql:role.createdb".LookUp("Can create &databases");
		_CheckCreateRole.Text = "postgresql:role.createrole".LookUp("Can create &roles");
		_CheckInherit.Text = "postgresql:role.inherit".LookUp("&Inherits the privileges of its roles");
		_CheckReplication.Text = "postgresql:role.replication".LookUp("Re&plication");
		_CheckBypassRls.Text = "postgresql:role.bypassrls".LookUp("&Bypasses row level security");
		foreach(CheckBox i in new[] { _CheckSuperuser, _CheckCreateDb, _CheckCreateRole, _CheckInherit, _CheckReplication, _CheckBypassRls }) { _PageAttributes.AddRow(i); }

		_PageMembers = new("postgresql:role.page.memberof".LookUp("Member of"));
		_GridMembers.Columns.Add(_PostgreSqlEditors._ComboColumn("postgresql:role.member.role".LookUp("Role"), 200, _Roles));
		_GridMembers.Columns.Add(_PostgreSqlEditors._CheckColumn("postgresql:role.member.admin".LookUp("Admin option"), 80));
		_ButtonAdd.Text = "postgresql:role.member.add".LookUp("&Add");
		_ButtonRemove.Text = "postgresql:role.member.remove".LookUp("&Remove");
		_PageMembers.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
										Text = "postgresql:role.memberhint".LookUp("The role has the privileges of these roles. With the admin option, it can add other roles to them.") });
		_PageMembers.AddFill(_PostgreSqlEditors._CreateGridPanel(_GridMembers, _ButtonAdd, _ButtonRemove));

		Pages = [_PageGeneral, _PageAttributes, _PageMembers];

		_Fill(original ?? new PostgreSqlRoleDefinition(_PostgreSqlEditors._GetNewName(login ? "new_user" : "new_role", roles)) { CanLogin = login });
		_SetReadOnly();

		foreach(TextBox i in new[] { _TextName, _TextPassword, _TextConfirm, _TextValidUntil, _TextLimit, _TextComment }) { i.TextChanged += _Input_Changed; }
		foreach(CheckBox i in new[] { _CheckLogin, _CheckNoPassword, _CheckSuperuser, _CheckCreateDb, _CheckCreateRole, _CheckInherit, _CheckReplication, _CheckBypassRls })
		{
			i.CheckedChanged += _Input_Changed;
		}
		_GridMembers.CurrentCellDirtyStateChanged += _GridMembers_CurrentCellDirtyStateChanged;
		_GridMembers.CellValueChanged += _GridMembers_CellValueChanged;
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new user or role.</summary>
	/// <param name="database">Database.</param>
	/// <param name="login">Determines if the new role can log in (a new user).</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlDatabaseItem database, bool login, CatalogCommandContext context)
	{
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(database.Catalog, context.CancellationToken);

		using _RoleEditor editor = new(database.Catalog, roles, null, login);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a role.</summary>
	/// <param name="role">Role.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the role no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlRoleItem role, CatalogCommandContext context)
	{
		PostgreSqlRoleDefinition original = (await role.GetRoleDefinitionAsync(context.CancellationToken)
											 ?? throw new InvalidOperationException("postgresql:role.missing".LookUp("The role $name no longer exists.", ("name", role.Name))));
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(role.Catalog, context.CancellationToken);

		using _RoleEditor editor = new(role.Catalog, roles, original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlRoleDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_CheckLogin.Checked = definition.CanLogin;
			_TextPassword.Text = _TextConfirm.Text = string.Empty;
			_CheckNoPassword.Checked = false;
			_TextValidUntil.Text = ((definition.ValidUntil is null or "infinity") ? string.Empty : definition.ValidUntil);
			_TextLimit.Text = ((definition.ConnectionLimit < 0) ? string.Empty : definition.ConnectionLimit.ToString(CultureInfo.InvariantCulture));
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_CheckSuperuser.Checked = definition.Superuser;
			_CheckCreateDb.Checked = definition.CreateDatabase;
			_CheckCreateRole.Checked = definition.CreateRole;
			_CheckInherit.Checked = definition.Inherit;
			_CheckReplication.Checked = definition.Replication;
			_CheckBypassRls.Checked = definition.BypassRowSecurity;

			_GridMembers.Rows.Clear();
			foreach(PostgreSqlMembership i in definition.MemberOf) { _GridMembers.Rows.Add(_PostgreSqlEditors._GetItem(_GridMembers.Columns[_ROLE], i.Role), i.Admin); }
		}
		finally { _Filling = false; }
		_UpdatePassword();
	}


	/// <summary>Makes the controls read-only if the role cannot be changed.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextPassword, _TextConfirm, _TextValidUntil, _TextLimit, _TextComment }) { i.ReadOnly = true; }
		foreach(CheckBox i in new[] { _CheckLogin, _CheckNoPassword, _CheckSuperuser, _CheckCreateDb, _CheckCreateRole, _CheckInherit, _CheckReplication, _CheckBypassRls }) { i.Enabled = false; }
		_GridMembers.ReadOnly = true;
		_ButtonAdd.Enabled = _ButtonRemove.Enabled = false;
	}


	/// <summary>Enables the password fields: they are disabled while the password is removed.</summary>
	private void _UpdatePassword()
	{
		if(IsReadOnly) { return; }
		_TextPassword.Enabled = _TextConfirm.Enabled = (!_CheckNoPassword.Checked);
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <param name="error">Error of the input that the definition cannot hold, NULL if there is none.</param>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlRoleDefinition _GetDefinition(out string? error)
	{
		error = null;
		PostgreSqlRoleDefinition rval = (_Original?.Clone() ?? new PostgreSqlRoleDefinition(string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.CanLogin = _CheckLogin.Checked;
		rval.Superuser = _CheckSuperuser.Checked;
		rval.CreateDatabase = _CheckCreateDb.Checked;
		rval.CreateRole = _CheckCreateRole.Checked;
		rval.Inherit = _CheckInherit.Checked;
		rval.Replication = _CheckReplication.Checked;
		rval.BypassRowSecurity = _CheckBypassRls.Checked;
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));

		string until = _TextValidUntil.Text.Trim();
		rval.ValidUntil = ((until.Length > 0) ? until : ((_Original?.ValidUntil == "infinity") ? "infinity" : null));

		string limit = _TextLimit.Text.Trim();
		if(limit.Length == 0) { rval.ConnectionLimit = -1; }
		else if(int.TryParse(limit, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n)) { rval.ConnectionLimit = n; }
		else { error = "postgresql:role.error.limitnumber".LookUp("The connection limit is no whole number."); }

		if(_CheckNoPassword.Checked) { rval.Password = string.Empty; }
		else if(_TextPassword.Text != _TextConfirm.Text) { error ??= "postgresql:role.error.confirm".LookUp("The passwords do not match."); }
		else { rval.Password = ((_TextPassword.Text.Length == 0) ? null : _TextPassword.Text); }

		rval.MemberOf.Clear();
		foreach(DataGridViewRow i in _GridMembers.Rows) { rval.MemberOf.Add(new PostgreSqlMembership(_PostgreSqlEditors._GetText(i, _ROLE), (i.Cells[_ADMIN].Value is true))); }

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


	/// <summary>Gets the "Can log in" check box, for tests.</summary>
	internal CheckBox _LoginBox
	{
		get { return _CheckLogin; }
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


	/// <summary>Gets the "Remove the password" check box, for tests.</summary>
	internal CheckBox _NoPasswordBox
	{
		get { return _CheckNoPassword; }
	}


	/// <summary>Gets the field of the password expiry, for tests.</summary>
	internal TextBox _ValidUntilBox
	{
		get { return _TextValidUntil; }
	}


	/// <summary>Gets the connection limit field, for tests.</summary>
	internal TextBox _LimitBox
	{
		get { return _TextLimit; }
	}


	/// <summary>Gets the "Can create databases" check box, for tests.</summary>
	internal CheckBox _CreateDbBox
	{
		get { return _CheckCreateDb; }
	}


	/// <summary>Gets the membership grid, for tests.</summary>
	internal DataGridView _MemberGrid
	{
		get { return _GridMembers; }
	}


	/// <summary>Gets the "Add" button of the memberships, for tests.</summary>
	internal Button _AddButton
	{
		get { return _ButtonAdd; }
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
			PostgreSqlRoleDefinition definition = _GetDefinition(out string? error);
			return (IsReadOnly ? null : (error ?? definition.GetError()));
		}
	}


	/// <inheritdoc/>
	/// <remarks>A new password is shown as its SCRAM verifier.</remarks>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlRoleDefinition definition = _GetDefinition(out string? error);
		return ((IsReadOnly || (error is not null) || (definition.GetError() is not null)) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the role is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlRoleDefinition definition = _GetDefinition(out _);
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlRoleDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Original.Password = null;
		_Loaded = null;
		_Fill(_Original);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	/// <remarks>The role is selected in the folder "Users" or "Roles", depending on "Can log in".</remarks>
	public CatalogCommandResult GetResult()
	{
		CatalogKind kind = (_CheckLogin.Checked ? CatalogKind.User : CatalogKind.Role);
		return new(true, _PostgreSqlEditors._GetServerFolder(_Catalog, kind), kind, _Original?.Name);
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
		if(sender == _CheckNoPassword) { _UpdatePassword(); }
		_OnInputChanged();
	}


	/// <summary>Commits check boxes and combo boxes at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridMembers_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		if(_GridMembers.IsCurrentCellDirty && (_GridMembers.CurrentCell is DataGridViewComboBoxCell or DataGridViewCheckBoxCell)) { _GridMembers.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>Reports changes of the memberships.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _GridMembers_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		_OnInputChanged();
	}


	/// <summary>Adds a membership in a role that is not listed yet.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		HashSet<string> used = new(_GridMembers.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _ROLE)), StringComparer.Ordinal);
		string? role = (_Roles.FirstOrDefault(m => (!used.Contains(m)) && (!m.StartsWith("pg_", StringComparison.Ordinal))) ?? _Roles.FirstOrDefault(m => !used.Contains(m)));

		DataGridViewRow row = _GridMembers.Rows[_GridMembers.Rows.Add(role!, false)];
		_PostgreSqlEditors._Edit(_GridMembers, row, _ROLE);
		_OnInputChanged();
	}


	/// <summary>Removes the selected membership.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_GridMembers.SelectedRows.Count == 0) { return; }

		_GridMembers.Rows.Remove(_GridMembers.SelectedRows[0]);
		_OnInputChanged();
	}
}
