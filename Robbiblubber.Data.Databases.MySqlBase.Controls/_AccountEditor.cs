namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of users and roles of the MySQL family (New › User…, New › Role… and Properties… of
///          a user or role).</summary>
/// <remarks><para>Users have the pages "General" (name, host, authentication plug-in, password, expiry, lock and, on MySQL, the
///          comment), "Limits" (hourly limits, simultaneous connections, on MariaDB the statement time, and the SSL requirement)
///          and "Member of" (granted roles with ADMIN OPTION and default role). Roles have "General" (name, host on MySQL),
///          "Member of" and "Members" (the accounts the role is granted to).</para>
///          <para>The password is only changed if one is entered; it is sent as hash where the plug-in allows it
///          (<see cref="MySqlBaseAccountDefinition"/>). System accounts are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _AccountEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the account column of the grids.</summary>
	private const int _ACCOUNT = 0;

	/// <summary>Index of the admin column of the grids.</summary>
	private const int _ADMIN = 1;

	/// <summary>Index of the default column of the role grid.</summary>
	private const int _DEFAULT = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Folder that holds the account, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Determines if the account is a role.</summary>
	private readonly bool _IsRole;

	/// <summary>Determines if the account is a system account, which is shown read-only.</summary>
	private readonly bool _ReadOnly;

	/// <summary>Definition of the account on the server, NULL for a new account.</summary>
	private MySqlBaseAccountDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private MySqlBaseAccountDefinition? _Loaded = null;

	/// <summary>Roles as they are written in SQL by their names as they are shown.</summary>
	private readonly Dictionary<string, string> _Roles = new(StringComparer.Ordinal);

	/// <summary>Accounts as they are written in SQL by their names as they are shown.</summary>
	private readonly Dictionary<string, string> _Accounts = new(StringComparer.Ordinal);

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Host.</summary>
	private readonly TextBox _TextHost = new();

	/// <summary>Authentication plug-in.</summary>
	private readonly ComboBox _ComboPlugin = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Password.</summary>
	private readonly TextBox _TextPassword = new() { UseSystemPasswordChar = true };

	/// <summary>Password, repeated.</summary>
	private readonly TextBox _TextConfirm = new() { UseSystemPasswordChar = true };

	/// <summary>"Password expired".</summary>
	private readonly CheckBox _CheckExpired = new() { AutoSize = true };

	/// <summary>Lifetime of the password.</summary>
	private readonly ComboBox _ComboLifetime = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Days of the lifetime.</summary>
	private readonly TextBox _TextDays = new();

	/// <summary>"Account locked".</summary>
	private readonly CheckBox _CheckLocked = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new();

	/// <summary>Queries per hour.</summary>
	private readonly TextBox _TextQueries = new();

	/// <summary>Updates per hour.</summary>
	private readonly TextBox _TextUpdates = new();

	/// <summary>Connections per hour.</summary>
	private readonly TextBox _TextConnections = new();

	/// <summary>Simultaneous connections.</summary>
	private readonly TextBox _TextUserConnections = new();

	/// <summary>Maximum statement time (MariaDB).</summary>
	private readonly TextBox _TextStatementTime = new();

	/// <summary>SSL requirement.</summary>
	private readonly ComboBox _ComboSsl = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Required issuer.</summary>
	private readonly TextBox _TextIssuer = new();

	/// <summary>Required subject.</summary>
	private readonly TextBox _TextSubject = new();

	/// <summary>Required cipher.</summary>
	private readonly TextBox _TextCipher = new();

	/// <summary>Grid of the granted roles.</summary>
	private readonly DataGridView _GridRoles = _MySqlBaseEditors._CreateGrid();

	/// <summary>"Add" button of the granted roles.</summary>
	private readonly Button _ButtonAddRole = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button of the granted roles.</summary>
	private readonly Button _ButtonRemoveRole = _MySqlBaseEditors._CreateButton();

	/// <summary>Grid of the members of a role.</summary>
	private readonly DataGridView _GridMembers = _MySqlBaseEditors._CreateGrid();

	/// <summary>"Add" button of the members.</summary>
	private readonly Button _ButtonAddMember = _MySqlBaseEditors._CreateButton();

	/// <summary>"Remove" button of the members.</summary>
	private readonly Button _ButtonRemoveMember = _MySqlBaseEditors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder that holds the account, NULL if unknown.</param>
	/// <param name="isRole">Determines if the account is a role.</param>
	/// <param name="roles">Roles of the server, as they are written in SQL.</param>
	/// <param name="accounts">Users and roles of the server, as they are written in SQL, for the members of a role.</param>
	/// <param name="original">Definition of the existing account, NULL for a new account.</param>
	/// <param name="readOnly">Determines if the account is shown read-only.</param>
	internal _AccountEditor(MySqlBaseCatalog catalog, CatalogFolder? folder, bool isRole, IReadOnlyList<string> roles, IReadOnlyList<string> accounts,
							MySqlBaseAccountDefinition? original, bool readOnly = false)
	{
		_Catalog = catalog;
		_Folder = folder;
		_IsRole = isRole;
		_Original = original;
		_ReadOnly = readOnly;
		bool maria = (catalog.Features.Flavor == MySqlBaseFlavor.MARIADB);

		foreach(string i in roles.Where(m => m != original?.QualifiedName)) { _Roles[MySqlBaseAccountDefinition.GetDisplayName(i)] = i; }
		foreach(string i in accounts.Where(m => m != original?.QualifiedName)) { _Accounts[MySqlBaseAccountDefinition.GetDisplayName(i)] = i; }

		string name = ((original is null) ? string.Empty : MySqlBaseAccountDefinition.GetDisplayName(original.QualifiedName));
		Title = isRole ? ((original is null) ? "mysqlbase:account.title.newrole".LookUp("New Role") : "mysqlbase:account.title.role".LookUp("Role Properties: $name", ("name", name)))
					   : ((original is null) ? "mysqlbase:account.title.newuser".LookUp("New User") : "mysqlbase:account.title.user".LookUp("User Properties: $name", ("name", name)));

		List<Control> pages = [];
		CatalogEditorPage general = new("mysqlbase:account.page.general".LookUp("General"));
		general.AddField(isRole ? "mysqlbase:account.role".LookUp("&Name:") : "mysqlbase:account.user".LookUp("&User name:"), _TextName);
		if(!(isRole && maria)) { general.AddField("mysqlbase:account.host".LookUp("&Host:"), _TextHost); }
		pages.Add(general);

		_ComboLifetime.Items.AddRange(["mysqlbase:account.lifetime.default".LookUp("Default of the server"), "mysqlbase:account.lifetime.never".LookUp("Never"),
									   "mysqlbase:account.lifetime.after".LookUp("After a number of days")]);
		_ComboSsl.Items.AddRange(["mysqlbase:account.ssl.none".LookUp("Nothing"), "SSL", "mysqlbase:account.ssl.x509".LookUp("SSL with a valid client certificate (X509)"),
								  "mysqlbase:account.ssl.specified".LookUp("Certificate or cipher")]);

		if(!isRole)
		{
			_ComboPlugin.Items.AddRange(maria ? ["mysql_native_password", "ed25519", "unix_socket"] : ["caching_sha2_password", "mysql_native_password", "sha256_password", "auth_socket"]);
			general.AddField("mysqlbase:account.plugin".LookUp("&Authentication:"), _ComboPlugin);
			general.AddField("mysqlbase:account.password".LookUp("&Password:"), _TextPassword);
			general.AddField("mysqlbase:account.confirm".LookUp("Con&firm password:"), _TextConfirm);
			general.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(360, 0),
													   Text = ((original is null) ? "mysqlbase:account.passwordhint.new".LookUp("Leave it empty for a user without password.")
																				  : "mysqlbase:account.passwordhint".LookUp("Leave it empty to keep the password.")) });
			_CheckExpired.Text = "mysqlbase:account.expired".LookUp("Password &expired: it must be changed at the next login");
			general.AddField(string.Empty, _CheckExpired);
			general.AddField("mysqlbase:account.lifetime".LookUp("Password e&xpires:"), _ComboLifetime);
			general.AddField("mysqlbase:account.days".LookUp("&Days:"), _TextDays);
			_CheckLocked.Text = "mysqlbase:account.locked".LookUp("Account &locked: the user cannot log in");
			general.AddField(string.Empty, _CheckLocked);
			if(!maria) { general.AddField("mysqlbase:account.comment".LookUp("C&omment:"), _TextComment); }

			CatalogEditorPage limits = new("mysqlbase:account.page.limits".LookUp("Limits"));
			limits.AddField("mysqlbase:account.maxqueries".LookUp("&Queries per hour:"), _TextQueries);
			limits.AddField("mysqlbase:account.maxupdates".LookUp("&Updates per hour:"), _TextUpdates);
			limits.AddField("mysqlbase:account.maxconnections".LookUp("&Connections per hour:"), _TextConnections);
			limits.AddField("mysqlbase:account.maxuserconnections".LookUp("&Simultaneous connections:"), _TextUserConnections);
			if(maria) { limits.AddField("mysqlbase:account.maxstatementtime".LookUp("Statement &time (seconds):"), _TextStatementTime); }
			limits.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(360, 0), Text = "mysqlbase:account.limithint".LookUp("0 is no limit.") });
			limits.AddField("mysqlbase:account.ssl".LookUp("&Requires:"), _ComboSsl);
			limits.AddField("mysqlbase:account.issuer".LookUp("&Issuer:"), _TextIssuer);
			limits.AddField("mysqlbase:account.subject".LookUp("Su&bject:"), _TextSubject);
			limits.AddField("mysqlbase:account.cipher".LookUp("Ci&pher:"), _TextCipher);
			pages.Add(limits);
		}

		CatalogEditorPage memberOf = new("mysqlbase:account.page.memberof".LookUp("Member of"));
		_GridRoles.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:account.grid.role".LookUp("Role"), 200, _Roles.Keys.ToArray()));
		_GridRoles.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:account.grid.admin".LookUp("Admin option"), 70));
		if(!isRole) { _GridRoles.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:account.grid.default".LookUp("Default"), 60)); }
		_ButtonAddRole.Text = "mysqlbase:account.add".LookUp("&Add");
		_ButtonRemoveRole.Text = "mysqlbase:account.remove".LookUp("&Remove");
		memberOf.AddRow(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 0, 0, 6),
									Text = isRole ? "mysqlbase:account.memberhint.role".LookUp("The role has the privileges of these roles. With the admin option, it can grant them to others.")
												  : (maria ? "mysqlbase:account.memberhint.maria".LookUp("The user can use the privileges of these roles. With the admin option, it can grant them to others. The default role is active after login; the others are activated with SET ROLE.")
														   : "mysqlbase:account.memberhint.user".LookUp("The user can use the privileges of these roles. With the admin option, it can grant them to others. Default roles are active after login; the others are activated with SET ROLE.")) });
		memberOf.AddFill(_MySqlBaseEditors._CreateGridPanel(_GridRoles, _ButtonAddRole, _ButtonRemoveRole));
		pages.Add(memberOf);

		if(isRole)
		{
			CatalogEditorPage members = new("mysqlbase:account.page.members".LookUp("Members"));
			_GridMembers.Columns.Add(_MySqlBaseEditors._ComboColumn("mysqlbase:account.grid.account".LookUp("User or role"), 200, _Accounts.Keys.ToArray()));
			_GridMembers.Columns.Add(_MySqlBaseEditors._CheckColumn("mysqlbase:account.grid.admin".LookUp("Admin option"), 70));
			_ButtonAddMember.Text = "mysqlbase:account.add".LookUp("&Add");
			_ButtonRemoveMember.Text = "mysqlbase:account.remove".LookUp("&Remove");
			members.AddRow(new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 0, 0, 6),
									   Text = "mysqlbase:account.membershint".LookUp("The role is granted to these users and roles.") });
			members.AddFill(_MySqlBaseEditors._CreateGridPanel(_GridMembers, _ButtonAddMember, _ButtonRemoveMember));
			pages.Add(members);
		}
		Pages = pages;

		_Fill(original ?? new MySqlBaseAccountDefinition(catalog, isRole ? "new_role" : "new_user", "%", isRole));
		if(readOnly)
		{
			foreach(Control i in new Control[] { _TextName, _TextHost, _TextPassword, _TextConfirm, _TextDays, _TextComment, _TextQueries, _TextUpdates, _TextConnections,
												 _TextUserConnections, _TextStatementTime, _TextIssuer, _TextSubject, _TextCipher, _ComboPlugin, _ComboLifetime, _ComboSsl,
												 _CheckExpired, _CheckLocked, _ButtonAddRole, _ButtonRemoveRole, _ButtonAddMember, _ButtonRemoveMember })
			{
				i.Enabled = false;
			}
			_GridRoles.ReadOnly = _GridMembers.ReadOnly = true;
		}
		else if(original is not null)
		{
			_TextName.ReadOnly = _TextHost.ReadOnly = isRole;
		}

		foreach(Control i in new Control[] { _TextName, _TextHost, _ComboPlugin, _TextPassword, _TextConfirm, _TextDays, _TextComment, _TextQueries, _TextUpdates, _TextConnections,
											 _TextUserConnections, _TextStatementTime, _TextIssuer, _TextSubject, _TextCipher })
		{
			i.TextChanged += _Input_Changed;
		}
		foreach(ComboBox i in new[] { _ComboLifetime, _ComboSsl }) { i.SelectedIndexChanged += _Input_Changed; }
		foreach(CheckBox i in new[] { _CheckExpired, _CheckLocked }) { i.CheckedChanged += _Input_Changed; }
		foreach(DataGridView i in new[] { _GridRoles, _GridMembers })
		{
			i.CurrentCellDirtyStateChanged += _Grid_CurrentCellDirtyStateChanged;
			i.CellValueChanged += _Grid_CellValueChanged;
		}
		_ButtonAddRole.Click += _ButtonAddRole_Click;
		_ButtonRemoveRole.Click += (s, e) => _RemoveRow(_GridRoles);
		_ButtonAddMember.Click += _ButtonAddMember_Click;
		_ButtonRemoveMember.Click += (s, e) => _RemoveRow(_GridMembers);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new user or role.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="isRole">Determines if a role is created.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MySqlBaseCatalog catalog, bool isRole, CatalogCommandContext context)
	{
		CatalogFolder? folder = catalog.Items.OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == (isRole ? CatalogKind.Role : CatalogKind.User));
		IReadOnlyList<string> roles = await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, true, context.CancellationToken);
		IReadOnlyList<string> users = await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, false, context.CancellationToken);

		using _AccountEditor editor = new(catalog, folder, isRole, roles, [.. users, .. roles], null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a user or role.</summary>
	/// <param name="account">User or role.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the account no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MySqlBaseAccountItem account, CatalogCommandContext context)
	{
		MySqlBaseAccountDefinition original = (await account.GetAccountDefinitionAsync(context.CancellationToken)
											   ?? throw new InvalidOperationException("mysqlbase:account.missing".LookUp("The account $name no longer exists.", ("name", account.Name))));
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) account.Catalog;
		IReadOnlyList<string> roles = await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, true, context.CancellationToken);
		IReadOnlyList<string> users = await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, false, context.CancellationToken);

		using _AccountEditor editor = new(catalog, (account.Parent as CatalogFolder), account.IsRole, roles, [.. users, .. roles], original,
										  account.Flags.HasFlag(CatalogItemFlag.SYSTEM));
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a number as text.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the text.</returns>
	private static string _Text(decimal value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Reads a whole number of 0 or more.</summary>
	/// <param name="box">Field.</param>
	/// <param name="value">Receives the number.</param>
	/// <returns>Returns TRUE if the field holds a number, an empty field is 0.</returns>
	private static bool _Number(TextBox box, out long value)
	{
		string text = box.Text.Trim();
		if(text.Length == 0)
		{
			value = 0;
			return true;
		}
		return (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(MySqlBaseAccountDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.User;
			_TextHost.Text = definition.Host;
			_ComboPlugin.Text = (definition.Plugin ?? string.Empty);
			_TextPassword.Text = _TextConfirm.Text = string.Empty;
			_CheckExpired.Checked = definition.IsPasswordExpired;
			_ComboLifetime.SelectedIndex = definition.PasswordLifetime switch { null => 0, 0 => 1, _ => 2 };
			_TextDays.Text = ((definition.PasswordLifetime is long days and > 0) ? _Text(days) : string.Empty);
			_TextDays.Enabled = (definition.PasswordLifetime is > 0) && (!_ReadOnly);
			_CheckLocked.Checked = definition.IsLocked;
			_TextComment.Text = (definition.Comment ?? string.Empty);

			_TextQueries.Text = _Text(definition.MaxQueries);
			_TextUpdates.Text = _Text(definition.MaxUpdates);
			_TextConnections.Text = _Text(definition.MaxConnections);
			_TextUserConnections.Text = _Text(definition.MaxUserConnections);
			_TextStatementTime.Text = _Text(definition.MaxStatementTime);
			_ComboSsl.SelectedIndex = definition.SslType switch { MySqlBaseAccountDefinition.SSL_ANY => 1, MySqlBaseAccountDefinition.SSL_X509 => 2,
																  MySqlBaseAccountDefinition.SSL_SPECIFIED => 3, _ => 0 };
			_TextIssuer.Text = definition.X509Issuer;
			_TextSubject.Text = definition.X509Subject;
			_TextCipher.Text = definition.SslCipher;
			_UpdateSsl();

			_GridRoles.Rows.Clear();
			foreach(MySqlBaseRoleGrant i in definition.Roles)
			{
				string role = _GetDisplay(_Roles, i.Account);
				string item = _MySqlBaseEditors._GetItem(_GridRoles.Columns[_ACCOUNT], role);
				if(_IsRole) { _GridRoles.Rows.Add(item, i.WithAdmin); }
				else { _GridRoles.Rows.Add(item, i.WithAdmin, definition.DefaultRoles.Contains(i.Account)); }
			}

			_GridMembers.Rows.Clear();
			foreach(MySqlBaseRoleGrant i in definition.Members)
			{
				_GridMembers.Rows.Add(_MySqlBaseEditors._GetItem(_GridMembers.Columns[_ACCOUNT], _GetDisplay(_Accounts, i.Account)), i.WithAdmin);
			}
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the name of an account as it is shown, and adds it to the accounts if it is not there.</summary>
	/// <param name="accounts">Accounts by their names as they are shown.</param>
	/// <param name="account">Account as it is written in SQL.</param>
	/// <returns>Returns the name as it is shown.</returns>
	private static string _GetDisplay(Dictionary<string, string> accounts, string account)
	{
		string rval = MySqlBaseAccountDefinition.GetDisplayName(account);
		accounts.TryAdd(rval, account);
		return rval;
	}


	/// <summary>Gets an account as it is written in SQL from a cell.</summary>
	/// <param name="accounts">Accounts by their names as they are shown.</param>
	/// <param name="row">Row.</param>
	/// <returns>Returns the account, empty if the cell is empty.</returns>
	private static string _GetAccount(Dictionary<string, string> accounts, DataGridViewRow row)
	{
		string text = _MySqlBaseEditors._GetText(row, _ACCOUNT);
		if(text.Length == 0) { return string.Empty; }
		return (accounts.TryGetValue(text, out string? rval) ? rval : MySqlBaseAccountDefinition.QuoteAccount(text, "%"));
	}


	/// <summary>Enables the fields of the specified SSL requirement.</summary>
	private void _UpdateSsl()
	{
		bool specified = ((_ComboSsl.SelectedIndex == 3) && (!_ReadOnly));
		foreach(TextBox i in new[] { _TextIssuer, _TextSubject, _TextCipher }) { i.Enabled = specified; }
	}


	/// <summary>Gets the definition that the controls show.</summary>
	/// <param name="error">Receives the error of the fields, NULL if there is none.</param>
	/// <returns>Returns the definition.</returns>
	private MySqlBaseAccountDefinition _GetDefinition(out string? error)
	{
		error = null;
		MySqlBaseAccountDefinition rval = new(_Catalog, _TextName.Text.Trim(), _TextHost.Text.Trim(), _IsRole);

		if(!_IsRole)
		{
			rval.Plugin = _MySqlBaseEditors._NullIfEmpty(_ComboPlugin.Text.Trim());
			if(_TextPassword.Text.Length > 0)
			{
				if(_TextPassword.Text != _TextConfirm.Text) { error = "mysqlbase:account.error.confirm".LookUp("The passwords do not match."); }
				rval.Password = _TextPassword.Text;
			}
			else if(_TextConfirm.Text.Length > 0) { error = "mysqlbase:account.error.confirm".LookUp("The passwords do not match."); }

			rval.IsPasswordExpired = _CheckExpired.Checked;
			rval.IsLocked = _CheckLocked.Checked;
			rval.Comment = _MySqlBaseEditors._NullIfEmpty(_TextComment.Text.Trim());
			switch(_ComboLifetime.SelectedIndex)
			{
				case 1: rval.PasswordLifetime = 0; break;
				case 2:
					if(long.TryParse(_TextDays.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long days) && (days > 0)) { rval.PasswordLifetime = days; }
					else { error ??= "mysqlbase:account.error.days".LookUp("Enter the days after which the password expires."); }
					break;
			}

			if(_Number(_TextQueries, out long queries) && _Number(_TextUpdates, out long updates) && _Number(_TextConnections, out long connections) &&
			   _Number(_TextUserConnections, out long userConnections))
			{
				rval.MaxQueries = queries;
				rval.MaxUpdates = updates;
				rval.MaxConnections = connections;
				rval.MaxUserConnections = userConnections;
			}
			else { error ??= "mysqlbase:account.error.number".LookUp("Limits are whole numbers of 0 or more."); }

			string time = _TextStatementTime.Text.Trim();
			if(time.Length > 0)
			{
				if(decimal.TryParse(time, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal t)) { rval.MaxStatementTime = t; }
				else { error ??= "mysqlbase:account.error.time".LookUp("The statement time is a number of seconds, for example 2.5."); }
			}

			rval.SslType = _ComboSsl.SelectedIndex switch { 1 => MySqlBaseAccountDefinition.SSL_ANY, 2 => MySqlBaseAccountDefinition.SSL_X509,
															3 => MySqlBaseAccountDefinition.SSL_SPECIFIED, _ => MySqlBaseAccountDefinition.SSL_NONE };
			if(rval.SslType == MySqlBaseAccountDefinition.SSL_SPECIFIED)
			{
				rval.X509Issuer = _TextIssuer.Text.Trim();
				rval.X509Subject = _TextSubject.Text.Trim();
				rval.SslCipher = _TextCipher.Text.Trim();
			}
		}

		foreach(DataGridViewRow i in _GridRoles.Rows)
		{
			string role = _GetAccount(_Roles, i);
			if(role.Length == 0) { continue; }

			rval.Roles.Add(new MySqlBaseRoleGrant(role, (i.Cells[_ADMIN].Value is true)));
			if((!_IsRole) && (i.Cells[_DEFAULT].Value is true)) { rval.DefaultRoles.Add(role); }
		}
		foreach(DataGridViewRow i in _GridMembers.Rows)
		{
			string account = _GetAccount(_Accounts, i);
			if(account.Length > 0) { rval.Members.Add(new MySqlBaseRoleGrant(account, (i.Cells[_ADMIN].Value is true))); }
		}
		return rval;
	}


	/// <summary>Adds a row for an account that is not listed yet.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="accounts">Accounts by their names as they are shown.</param>
	private void _AddRow(DataGridView grid, Dictionary<string, string> accounts)
	{
		HashSet<string> used = new(grid.Rows.Cast<DataGridViewRow>().Select(m => _MySqlBaseEditors._GetText(m, _ACCOUNT)), StringComparer.Ordinal);
		string? account = accounts.Keys.FirstOrDefault(m => !used.Contains(m));
		if(account is null) { return; }

		DataGridViewRow row = grid.Rows[(grid.Columns.Count > 2) ? grid.Rows.Add(account, false, false) : grid.Rows.Add(account, false)];
		_MySqlBaseEditors._Edit(grid, row, _ACCOUNT);
		_OnInputChanged();
	}


	/// <summary>Removes the selected row of a grid.</summary>
	/// <param name="grid">Grid.</param>
	private void _RemoveRow(DataGridView grid)
	{
		if(grid.SelectedRows.Count == 0) { return; }

		grid.Rows.Remove(grid.SelectedRows[0]);
		_OnInputChanged();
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


	/// <summary>Gets the host field, for tests.</summary>
	internal TextBox _HostBox
	{
		get { return _TextHost; }
	}


	/// <summary>Gets the password field, for tests.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the field of the repeated password, for tests.</summary>
	internal TextBox _ConfirmBox
	{
		get { return _TextConfirm; }
	}


	/// <summary>Gets the "Account locked" check box, for tests.</summary>
	internal CheckBox _LockedBox
	{
		get { return _CheckLocked; }
	}


	/// <summary>Gets the field of the queries per hour, for tests.</summary>
	internal TextBox _QueriesBox
	{
		get { return _TextQueries; }
	}


	/// <summary>Gets the grid of the granted roles, for tests.</summary>
	internal DataGridView _RoleGrid
	{
		get { return _GridRoles; }
	}


	/// <summary>Gets the grid of the members, for tests.</summary>
	internal DataGridView _MemberGrid
	{
		get { return _GridMembers; }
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
		get { return _ReadOnly; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			if(_ReadOnly) { return null; }

			MySqlBaseAccountDefinition definition = _GetDefinition(out string? error);
			return (error ?? definition.GetError(_Original));
		}
	}


	/// <inheritdoc/>
	/// <remarks>A new password is shown as hash where the plug-in allows it.</remarks>
	public IReadOnlyList<string> GetStatements()
	{
		if(_ReadOnly) { return []; }

		MySqlBaseAccountDefinition definition = _GetDefinition(out string? error);
		return (((error is not null) || (definition.GetError(_Original) is not null)) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	/// <remarks>Then the account is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		MySqlBaseAccountDefinition definition = _GetDefinition(out _);
		await _Catalog.ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await MySqlBaseAccountDefinition.LoadAsync(_Catalog, definition.User, definition.Host, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Original.Password = null;
		_Loaded = null;
		_Fill(_Original);
		_TextName.ReadOnly = _TextHost.ReadOnly = _IsRole;
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		string? name = ((_Original is null) ? null : MySqlBaseAccountDefinition.GetDisplayName(_Original.QualifiedName));
		if((!_IsRole) && (_Original is not null)) { name = (_Original.User + "@" + _Original.Host); }
		return new(true, _Folder, (_IsRole ? CatalogKind.Role : CatalogKind.User), name);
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
		if(sender == _ComboLifetime) { _TextDays.Enabled = (_ComboLifetime.SelectedIndex == 2) && (!_ReadOnly); }
		if(sender == _ComboSsl) { _UpdateSsl(); }
		_OnInputChanged();
	}


	/// <summary>Commits check boxes and combo boxes at once.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
	{
		DataGridView grid = (DataGridView) sender!;
		if(grid.IsCurrentCellDirty && (grid.CurrentCell is DataGridViewComboBoxCell or DataGridViewCheckBoxCell)) { grid.CommitEdit(DataGridViewDataErrorContexts.Commit); }
	}


	/// <summary>Reports changes of the grids; MariaDB has one default role, so checking one unchecks the others.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling) { return; }

		if((sender == _GridRoles) && (!_IsRole) && (e.ColumnIndex == _DEFAULT) && (e.RowIndex >= 0) && (_GridRoles.Rows[e.RowIndex].Cells[_DEFAULT].Value is true) &&
		   (_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB))
		{
			_Filling = true;
			try
			{
				foreach(DataGridViewRow i in _GridRoles.Rows)
				{
					if(i.Index != e.RowIndex) { i.Cells[_DEFAULT].Value = false; }
				}
			}
			finally { _Filling = false; }
		}
		_OnInputChanged();
	}


	/// <summary>Adds a role that is not listed yet.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAddRole_Click(object? sender, EventArgs e)
	{
		_AddRow(_GridRoles, _Roles);
	}


	/// <summary>Adds a member that is not listed yet.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAddMember_Click(object? sender, EventArgs e)
	{
		_AddRow(_GridMembers, _Accounts);
	}
}
