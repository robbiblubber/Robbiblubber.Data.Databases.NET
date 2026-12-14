namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the roles of SQL Server databases and of server roles (New › Role…,
///          New › Server Role… and Properties… of a role).</summary>
/// <remarks><para>The page "General" has the name, the database and the owner; "Members" the users and roles, or logins and
///          server roles, that are members of the role.</para>
///          <para>Of fixed roles only the members can be changed; <c>public</c> is shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RoleEditor: _DefinitionEditor<SqlServerRoleDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition with the lists.</summary>
	private readonly SqlServerRoleDefinition _Lists;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database, or "Server" for server roles.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Members.</summary>
	private readonly CheckedListBox _ListMembers;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database item, NULL for server roles.</param>
	/// <param name="folder">Folder of the roles, NULL if unknown.</param>
	/// <param name="usedNames">Names of the roles; a new role gets another name.</param>
	/// <param name="original">Definition of the existing role; for a new role a definition without name that holds the
	///                        lists.</param>
	/// <param name="isNew">Determines if the role is new.</param>
	internal _RoleEditor(ICatalog catalog, SqlServerDatabaseItem? database, ICatalogItem? folder, IEnumerable<string> usedNames, SqlServerRoleDefinition original, bool isNew):
						 base(catalog, original.Database, folder, (original.IsServerRole ? SqlServerKinds.ServerRole : CatalogKind.Role), (isNew ? null : original))
	{
		_Lists = original;
		bool server = original.IsServerRole;
		Title = (server ? (isNew ? "sqlserver:role.title.newserver".LookUp("New Server Role")
								 : "sqlserver:role.title.serverproperties".LookUp("Server Role Properties: $name", ("name", original.Name)))
						: (isNew ? "sqlserver:role.title.new".LookUp("New Role") : "sqlserver:role.title.properties".LookUp("Role Properties: $name", ("name", original.Name))));

		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		if(!server) { general.AddField("sqlserver:editor.database".LookUp("Database:"), _TextDatabase); }
		_ComboOwner.Items.AddRange(original.Owners.ToArray<object>());
		general.AddField("sqlserver:role.owner".LookUp("&Owner:"), _ComboOwner);
		if(isNew) { _SqlServerEditors._AddHint(general, server ? "sqlserver:role.ownerhint.server".LookUp("Empty for the login of the connection.")
															   : "sqlserver:role.ownerhint".LookUp("Empty for the user of the connection.")); }
		_SqlServerEditors._AddFooter(general, original.ReadOnlyReason ?? ((!isNew && original.IsFixed) ? "sqlserver:role.fixed".LookUp("Of fixed roles only the members can be changed.") : null));

		CatalogEditorPage members = new("sqlserver:role.page.members".LookUp("Members"));
		_ListMembers = _SqlServerEditors._CreateCheckedList(original.AvailableMembers);
		members.AddFill(_ListMembers);
		_SqlServerEditors._AddHint(members, server ? "sqlserver:role.membershint.server".LookUp("Fixed server roles cannot be members of other roles.")
												   : "sqlserver:role.membershint".LookUp("Fixed roles and dbo cannot be members of other roles."));
		Pages = [general, members];

		_TextDatabase.Text = (database?.Name ?? string.Empty);
		if(isNew)
		{
			SqlServerRoleDefinition definition = original.Clone();
			definition.Name = _SqlServerEditors._GetNewName(server ? "NewServerRole" : "NewRole", usedNames);
			_Show(definition);
		}
		else
		{
			_Show(original);
			if(original.IsFixed) { _TextName.ReadOnly = true; _ComboOwner.Enabled = false; }
			if(IsReadOnly) { _ListMembers.Enabled = false; }
		}

		_Watch(_TextName, _ComboOwner);
		_SqlServerEditors._WatchList(_ListMembers, _OnInputChanged);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new role of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="item">Database or folder of the roles.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerDatabaseItem database, ICatalogItem item, CatalogCommandContext context)
	{
		SqlServerRoleDefinition lists = (await SqlServerRoleDefinition.LoadAsync(database.Catalog, _SqlServerEditors._Database(database), null, false, context.CancellationToken))!;
		CatalogFolder? folder = await _SqlServerEditors._FindFolderAsync(item, CatalogKind.Role, context.CancellationToken);

		using _RoleEditor editor = new(database.Catalog, database, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), lists, true);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a new server role.</summary>
	/// <param name="item">Server or folder of the server roles.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateServerRoleAsync(ICatalogItem item, CatalogCommandContext context)
	{
		SqlServerRoleDefinition lists = (await SqlServerRoleDefinition.LoadAsync(item.Catalog, null, null, true, context.CancellationToken))!;
		CatalogFolder? folder = await _SqlServerEditors._FindFolderAsync(item, SqlServerKinds.ServerRole, context.CancellationToken);

		using _RoleEditor editor = new(item.Catalog, null, folder, await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), lists, true);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a role of a database or a server role.</summary>
	/// <param name="role">Role.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the role no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerObjectItem role, CatalogCommandContext context)
	{
		bool server = (role.Kind == SqlServerKinds.ServerRole);
		SqlServerRoleDefinition original = (await SqlServerRoleDefinition.LoadAsync(role.Catalog, _SqlServerEditors._Database(role.Database), role.Name, server, context.CancellationToken) ??
											throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", role.Name))));

		using _RoleEditor editor = new(role.Catalog, role.Database, role.Parent, [], original, false);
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


	/// <summary>Gets the owner box, for tests.</summary>
	internal ComboBox _OwnerBox
	{
		get { return _ComboOwner; }
	}


	/// <summary>Gets the list of the members, for tests.</summary>
	internal CheckedListBox _MembersList
	{
		get { return _ListMembers; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerRoleDefinition definition)
	{
		_TextName.Text = definition.Name;
		if((definition.Owner is string owner) && (!_ComboOwner.Items.Contains(owner))) { _ComboOwner.Items.Add(owner); }
		_ComboOwner.Text = (definition.Owner ?? string.Empty);
		_SqlServerEditors._SetChecked(_ListMembers, definition.Members);
	}


	/// <inheritdoc/>
	protected override SqlServerRoleDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerRoleDefinition rval = (_Original?.Clone() ?? _Lists.Clone());
		rval.Name = _TextName.Text.Trim();
		rval.Owner = _SqlServerEditors._NullIfEmpty(_ComboOwner.Text.Trim());
		rval.Members = _SqlServerEditors._GetChecked(_ListMembers);
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerRoleDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerRoleDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerRoleDefinition?> _LoadAsync(SqlServerRoleDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerRoleDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, definition.IsServerRole, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerRoleDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerRoleDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
