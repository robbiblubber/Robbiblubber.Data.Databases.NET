namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the permissions editor of SQL Server (Permissions…): the permissions of users and roles on a
///          table, view, procedure, function, sequence, synonym, schema or database, or of logins and server roles on the
///          server.</summary>
/// <remarks><para>One page with a grid: user or role, permission and state (granted, granted with grant option, denied). A
///          removed row revokes the permission.</para>
///          <para>The explorer does not change.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PermissionsEditor: _DefinitionEditor<SqlServerPermissionSet>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the principals.</summary>
	private const int _COL_PRINCIPAL = 0;

	/// <summary>Column of the permissions.</summary>
	private const int _COL_PERMISSION = 1;

	/// <summary>Column of the states.</summary>
	private const int _COL_STATE = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Grid of the permissions.</summary>
	private readonly DataGridView _Grid = _SqlServerEditors._CreateGrid();

	/// <summary>Column of the principals.</summary>
	private readonly DataGridViewComboBoxColumn _PrincipalColumn;

	/// <summary>Column of the permissions.</summary>
	private readonly DataGridViewComboBoxColumn _PermissionColumn;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="name">Name of the securable for the title.</param>
	/// <param name="original">Permissions in the database.</param>
	internal _PermissionsEditor(ICatalog catalog, string name, SqlServerPermissionSet original): base(catalog, original.Database, null, original.Kind, original)
	{
		bool server = (original.SecurableClass == SqlServerPermissionSet.SERVER);
		Title = "sqlserver:permissions.title".LookUp("Permissions: $name", ("name", name));

		CatalogEditorPage page = new("sqlserver:permissions.page".LookUp("Permissions"));
		_PrincipalColumn = _SqlServerEditors._ComboColumn(server ? "sqlserver:permissions.login".LookUp("Login or server role") : "sqlserver:permissions.principal".LookUp("User or role"),
														  40F, original.Principals);
		_PermissionColumn = _SqlServerEditors._ComboColumn("sqlserver:permissions.permission".LookUp("Permission"), 35F, original.AvailablePermissions);
		_Grid.Columns.Add(_PrincipalColumn);
		_Grid.Columns.Add(_PermissionColumn);
		_Grid.Columns.Add(_SqlServerEditors._ComboColumn("sqlserver:permissions.state".LookUp("State"), 30F, SqlServerPermission.States));

		Button add = _SqlServerEditors._CreateButton("sqlserver:editor.add".LookUp("&Add")), remove = _SqlServerEditors._CreateButton("sqlserver:editor.remove".LookUp("&Remove"));
		page.AddFill(_SqlServerEditors._CreateGridPanel(_Grid, add, remove));
		_SqlServerEditors._AddHint(page, server ? "sqlserver:permissions.serverhint".LookUp("Members of sysadmin have all permissions without them. Permissions on the server are granted in master.")
												: "sqlserver:permissions.hint".LookUp("The owner and members of db_owner have all permissions without them. A removed row revokes the permission."));
		Pages = [page];

		_Show(original);
		_SqlServerEditors._WatchGrid(_Grid, _OnInputChanged);
		add.Click += (s, e) => _AddPermission();
		remove.Click += (s, e) => _RemovePermission();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for the permissions on a securable.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="name">Name of the securable for the title.</param>
	/// <param name="securable">Securable.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the object no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalog catalog, string name, SqlServerPermissionSet securable, CatalogCommandContext context)
	{
		SqlServerPermissionSet original = (await SqlServerPermissionSet.LoadAsync(catalog, securable, context.CancellationToken) ??
										   throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", name))));

		using _PermissionsEditor editor = new(catalog, name, original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the permissions, for tests.</summary>
	internal DataGridView _PermissionGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a permission: the first user or role and the first permission, granted.</summary>
	internal void _AddPermission()
	{
		string principal = (_PrincipalColumn.Items.Cast<string>().FirstOrDefault() ?? "public");
		int n = _Grid.Rows.Add(principal, _Original!.AvailablePermissions[0], SqlServerPermission.GRANT);
		_SqlServerEditors._Edit(_Grid, _Grid.Rows[n], _COL_PRINCIPAL);
		_OnInputChanged();
	}


	/// <summary>Removes the selected permission.</summary>
	internal void _RemovePermission()
	{
		if(_Grid.SelectedRows.Count == 0) { return; }

		_Grid.Rows.Remove(_Grid.SelectedRows[0]);
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerPermissionSet definition)
	{
		_Grid.Rows.Clear();
		foreach(SqlServerPermission i in definition.Permissions)
		{
			_SqlServerEditors._AddItem(_PrincipalColumn, i.Principal);
			_SqlServerEditors._AddItem(_PermissionColumn, i.Permission);
			_Grid.Rows.Add(i.Principal, i.Permission, i.State);
		}
	}


	/// <inheritdoc/>
	protected override SqlServerPermissionSet _GetDefinition(out string? error)
	{
		error = null;
		SqlServerPermissionSet rval = _Original!.Clone();
		rval.Permissions = _Grid.Rows.Cast<DataGridViewRow>()
									 .Select(m => new SqlServerPermission(_SqlServerEditors._GetText(m, _COL_PRINCIPAL), _SqlServerEditors._GetText(m, _COL_PERMISSION).ToUpperInvariant(),
																		  _SqlServerEditors._GetText(m, _COL_STATE)))
									 .ToList();
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerPermissionSet definition)
	{
		return definition.GetError();
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerPermissionSet definition)
	{
		return definition.GetStatements(_Original!);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerPermissionSet?> _LoadAsync(SqlServerPermissionSet definition, CancellationToken cancellationToken)
	{
		return SqlServerPermissionSet.LoadAsync(_Catalog, definition, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerPermissionSet definition)
	{
		return definition.DisplayName;
	}


	/// <inheritdoc/>
	/// <remarks>The explorer does not change.</remarks>
	public override CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}
}
