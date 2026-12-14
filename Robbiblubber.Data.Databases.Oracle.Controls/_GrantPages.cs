namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the pages "Roles" and "System Privileges" of the user and role editors: the roles and system
///          privileges granted to the user or role, each with the admin option, roles of users also as default role.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _GrantPages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the role.</summary>
	private const int _COL_ROLE = 0;

	/// <summary>Column of the admin option.</summary>
	private const int _COL_ADMIN = 1;

	/// <summary>Column of the default role.</summary>
	private const int _COL_DEFAULT = 2;

	/// <summary>Column of the privilege.</summary>
	private const int _COL_PRIVILEGE = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Grid of the roles.</summary>
	private readonly DataGridView _GridRoles = _OracleEditors._CreateGrid();

	/// <summary>Grid of the system privileges.</summary>
	private readonly DataGridView _GridPrivileges = _OracleEditors._CreateGrid();

	/// <summary>Column of the roles.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnRole;

	/// <summary>Column of the privileges.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnPrivilege;

	/// <summary>"Add" button of the roles.</summary>
	private readonly Button _ButtonAddRole = _OracleEditors._CreateButton("oracle:grants.add".LookUp("&Add"));

	/// <summary>"Remove" button of the roles.</summary>
	private readonly Button _ButtonRemoveRole = _OracleEditors._CreateButton("oracle:grants.remove".LookUp("&Remove"));

	/// <summary>"Add" button of the privileges.</summary>
	private readonly Button _ButtonAddPrivilege = _OracleEditors._CreateButton("oracle:grants.add".LookUp("&Add"));

	/// <summary>"Remove" button of the privileges.</summary>
	private readonly Button _ButtonRemovePrivilege = _OracleEditors._CreateButton("oracle:grants.remove".LookUp("&Remove"));

	/// <summary>Determines if the rows are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="roles">Names of the roles that can be granted.</param>
	/// <param name="privileges">Names of the system privileges.</param>
	/// <param name="user">Determines if the grantee is a user; then roles can be default roles.</param>
	internal _GrantPages(IReadOnlyList<string> roles, IReadOnlyList<string> privileges, bool user)
	{
		_ColumnRole = _OracleEditors._ComboColumn("oracle:grants.column.role".LookUp("Role"), 60F, roles);
		_GridRoles.Columns.Add(_ColumnRole);
		_GridRoles.Columns.Add(_OracleEditors._CheckColumn("oracle:grants.column.admin".LookUp("Admin Option"), 20F));
		if(user) { _GridRoles.Columns.Add(_OracleEditors._CheckColumn("oracle:grants.column.default".LookUp("Default Role"), 20F)); }

		_ColumnPrivilege = _OracleEditors._ComboColumn("oracle:grants.column.privilege".LookUp("Privilege"), 75F, privileges);
		_GridPrivileges.Columns.Add(_ColumnPrivilege);
		_GridPrivileges.Columns.Add(_OracleEditors._CheckColumn("oracle:grants.column.admin".LookUp("Admin Option"), 25F));

		RolesPage = new("oracle:grants.page.roles".LookUp("Roles"));
		RolesPage.AddFill(_OracleEditors._CreateGridPanel(_GridRoles, _ButtonAddRole, _ButtonRemoveRole));
		_OracleEditors._AddHint(RolesPage, user ? "oracle:grants.roleshint.user".LookUp("Default roles are enabled when the user signs in; roles with a password or a package are not.")
												: "oracle:grants.roleshint.role".LookUp("The roles are enabled with the role."));

		PrivilegesPage = new("oracle:grants.page.privileges".LookUp("System Privileges"));
		PrivilegesPage.AddFill(_OracleEditors._CreateGridPanel(_GridPrivileges, _ButtonAddPrivilege, _ButtonRemovePrivilege));
		_OracleEditors._AddHint(PrivilegesPage, "oracle:grants.privilegeshint".LookUp("The admin option allows granting the role or privilege to others."));

		_OracleEditors._WatchGrid(_GridRoles, _OnChanged);
		_OracleEditors._WatchGrid(_GridPrivileges, _OnChanged);
		_ButtonAddRole.Click += (s, e) => _Add(_GridRoles, _ColumnRole, _COL_ROLE, true);
		_ButtonAddPrivilege.Click += (s, e) => _Add(_GridPrivileges, _ColumnPrivilege, _COL_PRIVILEGE, false);
		_ButtonRemoveRole.Click += (s, e) => _Remove(_GridRoles);
		_ButtonRemovePrivilege.Click += (s, e) => _Remove(_GridPrivileges);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a grant has been added, removed or changed.</summary>
	internal event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the page "Roles".</summary>
	internal CatalogEditorPage RolesPage
	{
		get;
	}


	/// <summary>Gets the page "System Privileges".</summary>
	internal CatalogEditorPage PrivilegesPage
	{
		get;
	}


	/// <summary>Gets the grid of the roles, for tests.</summary>
	internal DataGridView _RolesGrid
	{
		get { return _GridRoles; }
	}


	/// <summary>Gets the grid of the system privileges, for tests.</summary>
	internal DataGridView _PrivilegesGrid
	{
		get { return _GridPrivileges; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows grants.</summary>
	/// <param name="roles">Granted roles.</param>
	/// <param name="privileges">Granted system privileges.</param>
	internal void _Fill(IEnumerable<OracleRoleGrant> roles, IEnumerable<OraclePrivilegeGrant> privileges)
	{
		_Filling = true;
		try
		{
			_GridRoles.Rows.Clear();
			foreach(OracleRoleGrant i in roles)
			{
				_OracleEditors._AddItem(_ColumnRole, i.Role);
				int n = _GridRoles.Rows.Add();
				_GridRoles.Rows[n].Cells[_COL_ROLE].Value = i.Role;
				_GridRoles.Rows[n].Cells[_COL_ADMIN].Value = i.AdminOption;
				if(_GridRoles.Columns.Count > _COL_DEFAULT) { _GridRoles.Rows[n].Cells[_COL_DEFAULT].Value = i.IsDefault; }
			}
			_GridPrivileges.Rows.Clear();
			foreach(OraclePrivilegeGrant i in privileges)
			{
				_OracleEditors._AddItem(_ColumnPrivilege, i.Privilege);
				int n = _GridPrivileges.Rows.Add();
				_GridPrivileges.Rows[n].Cells[_COL_PRIVILEGE].Value = i.Privilege;
				_GridPrivileges.Rows[n].Cells[_COL_ADMIN].Value = i.AdminOption;
			}
		}
		finally { _Filling = false; }
	}


	/// <summary>Reads the grants.</summary>
	/// <param name="roles">List that receives the roles.</param>
	/// <param name="privileges">List that receives the system privileges.</param>
	internal void _Read(List<OracleRoleGrant> roles, List<OraclePrivilegeGrant> privileges)
	{
		roles.Clear();
		privileges.Clear();
		foreach(DataGridViewRow i in _GridRoles.Rows)
		{
			string role = _OracleEditors._GetText(i, _COL_ROLE);
			if(role.Length == 0) { continue; }
			roles.Add(new OracleRoleGrant(role, (i.Cells[_COL_ADMIN].Value is true), ((_GridRoles.Columns.Count <= _COL_DEFAULT) || (i.Cells[_COL_DEFAULT].Value is true))));
		}
		foreach(DataGridViewRow i in _GridPrivileges.Rows)
		{
			string privilege = _OracleEditors._GetText(i, _COL_PRIVILEGE);
			if(privilege.Length > 0) { privileges.Add(new OraclePrivilegeGrant(privilege, (i.Cells[_COL_ADMIN].Value is true))); }
		}
	}


	/// <summary>Makes the pages read-only.</summary>
	internal void _SetReadOnly()
	{
		_GridRoles.ReadOnly = _GridPrivileges.ReadOnly = true;
		_ButtonAddRole.Enabled = _ButtonRemoveRole.Enabled = _ButtonAddPrivilege.Enabled = _ButtonRemovePrivilege.Enabled = false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the selected row.</summary>
	/// <param name="grid">Grid.</param>
	private static void _Remove(DataGridView grid)
	{
		if(grid.SelectedRows.Count > 0) { grid.Rows.Remove(grid.SelectedRows[0]); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reports a change, unless the rows are being filled.</summary>
	private void _OnChanged()
	{
		if(!_Filling) { Changed?.Invoke(this, EventArgs.Empty); }
	}


	/// <summary>Adds a row with the first item that is not used yet.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="column">Combo box column.</param>
	/// <param name="index">Index of the combo box column.</param>
	/// <param name="isDefault">Determines if a new role is a default role.</param>
	private void _Add(DataGridView grid, DataGridViewComboBoxColumn column, int index, bool isDefault)
	{
		HashSet<string> used = grid.Rows.Cast<DataGridViewRow>().Select(m => _OracleEditors._GetText(m, index)).ToHashSet(StringComparer.Ordinal);
		string? value = column.Items.Cast<string>().FirstOrDefault(m => !used.Contains(m));
		if(value is null) { return; }

		int n = grid.Rows.Add();
		grid.Rows[n].Cells[index].Value = value;
		grid.Rows[n].Cells[_COL_ADMIN].Value = false;
		if(grid.Columns.Count > _COL_DEFAULT) { grid.Rows[n].Cells[_COL_DEFAULT].Value = isDefault; }
		_OracleEditors._Edit(grid, grid.Rows[n], index);
	}
}
