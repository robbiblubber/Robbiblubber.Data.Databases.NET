namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the window "Default Privileges…" of the PostgreSQL database and of schemas: the privileges that
///          new objects of a role get (<c>ALTER DEFAULT PRIVILEGES</c>).</summary>
/// <remarks><para>The page "General" selects the role whose new objects get the privileges and lists the roles and object types that
///          have default privileges. There is a page per object type with the grid of <see cref="_PrivilegesPage"/>; changes are
///          kept when another role is selected, and OK applies the changes of all roles.</para>
///          <para>Only superusers and members of a role may change its default privileges; the server reports the error
///          otherwise.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DefaultPrivilegesEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Default privileges in the database.</summary>
	private PostgreSqlDefaultPrivileges _Defaults;

	/// <summary>Default privileges read again after the changes, NULL before.</summary>
	private PostgreSqlDefaultPrivileges? _Loaded = null;

	/// <summary>Object types, keywords of ALTER DEFAULT PRIVILEGES.</summary>
	private readonly IReadOnlyList<string> _Types;

	/// <summary>Names of the roles for the grids.</summary>
	private readonly IReadOnlyList<string> _AllRoles;

	/// <summary>Pages with the grids that have been shown, per role and object type.</summary>
	private readonly Dictionary<(string Role, string ObjectType), _PrivilegesPage> _Grids = new();

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>Pages of the object types, in the order of <see cref="_Types"/>.</summary>
	private readonly CatalogEditorPage[] _PageTypes;

	/// <summary>Panels that hold the grid of the selected role, in the order of <see cref="_Types"/>.</summary>
	private readonly Panel[] _Hosts;

	/// <summary>Role whose new objects get the privileges.</summary>
	private readonly ComboBox _ComboRole = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>List of the default privileges that exist.</summary>
	private readonly Label _LabelDefined = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="name">Name of the database or schema, for the title.</param>
	/// <param name="defaults">Default privileges in the database.</param>
	/// <param name="roles">Names of the roles of the server, for the grids.</param>
	internal _DefaultPrivilegesEditor(ICatalog catalog, string name, PostgreSqlDefaultPrivileges defaults, IReadOnlyList<string> roles)
	{
		_Catalog = catalog;
		_Defaults = defaults;
		_AllRoles = roles;
		_Types = PostgreSqlDefaultPrivileges.GetObjectTypes(defaults.Schema is not null);

		Title = "postgresql:defaultprivileges.title".LookUp("Default Privileges: $name", ("name", name));

		_ComboRole.Items.AddRange(defaults.Roles.ToArray());
		if(!defaults.Roles.Contains(defaults.CurrentUser)) { _ComboRole.Items.Insert(0, defaults.CurrentUser); }

		_PageGeneral = new("postgresql:defaultprivileges.page.general".LookUp("General"));
		_PageGeneral.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 8),
										Text = ((defaults.Schema is null)
												? "postgresql:defaultprivileges.hint.database".LookUp("The privileges that new objects of the role get in this database. They replace the built-in privileges of PostgreSQL, which are shown while there are none.")
												: "postgresql:defaultprivileges.hint.schema".LookUp("The privileges that new objects of the role get in the schema $schema, in addition to the default privileges of the database.",
																									("schema", defaults.Schema))) });
		_PageGeneral.AddField("postgresql:defaultprivileges.role".LookUp("For &role:"), _ComboRole);
		_PageGeneral.AddField("postgresql:defaultprivileges.defined".LookUp("Defined:"), _LabelDefined);
		_PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4),
										   Text = "postgresql:defaultprivileges.note".LookUp("Existing objects keep their privileges. Only superusers and members of the role can change its default privileges.") });

		_PageTypes = new CatalogEditorPage[_Types.Count];
		_Hosts = new Panel[_Types.Count];
		for(int i = 0; i < _Types.Count; i++)
		{
			_PageTypes[i] = new(_GetTypeText(_Types[i]));
			_Hosts[i] = _PageTypes[i].AddFill(new Panel { Margin = new Padding(0) });
		}
		Pages = [_PageGeneral, .. _PageTypes];

		_FillDefined();
		_ComboRole.SelectedIndex = Math.Max(0, _ComboRole.Items.IndexOf(defaults.CurrentUser));
		_ShowRole();
		_ComboRole.SelectedIndexChanged += _ComboRole_SelectedIndexChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the default privileges of the database or a schema.</summary>
	/// <param name="item">Database or schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the schema no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem item, CatalogCommandContext context)
	{
		string? schema = ((item is PostgreSqlSchemaItem) ? item.Name : null);
		PostgreSqlDefaultPrivileges defaults = (await PostgreSqlDefaultPrivileges.LoadAsync(item.Catalog, schema, context.CancellationToken)
												?? throw new InvalidOperationException("postgresql:privileges.missing".LookUp("$name no longer exists.", ("name", item.QualifiedName))));
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(item.Catalog, context.CancellationToken);

		using _DefaultPrivilegesEditor editor = new(item.Catalog, item.DisplayName, defaults, roles);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of an object type.</summary>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetTypeText(string objectType)
	{
		return objectType switch
		{
			"TABLES" => "postgresql:defaultprivileges.tables".LookUp("Tables"),
			"SEQUENCES" => "postgresql:defaultprivileges.sequences".LookUp("Sequences"),
			"FUNCTIONS" => "postgresql:defaultprivileges.functions".LookUp("Functions"),
			"TYPES" => "postgresql:defaultprivileges.types".LookUp("Types"),
			_ => "postgresql:defaultprivileges.schemas".LookUp("Schemas")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the roles and object types that have default privileges.</summary>
	private void _FillDefined()
	{
		_LabelDefined.Text = ((_Defaults.Defined.Count == 0) ? "postgresql:defaultprivileges.none".LookUp("none")
							  : string.Join(Environment.NewLine, _Defaults.Defined.GroupBy(m => m.Role).Select(m => m.Key + ": " + string.Join(", ", m.Select(n => _GetTypeText(n.ObjectType))))));
	}


	/// <summary>Shows the grids of the selected role; grids that have been shown before keep their changes.</summary>
	private void _ShowRole()
	{
		string role = _Role;
		for(int i = 0; i < _Types.Count; i++)
		{
			_PrivilegesPage page = _GetGrid(role, _Types[i]);
			_Hosts[i].Controls.Clear();
			page.Page.Dock = DockStyle.Fill;
			_Hosts[i].Controls.Add(page.Page);
		}
	}


	/// <summary>Gets the grid of a role and an object type, and creates it if it has not been shown yet.</summary>
	/// <param name="role">Role.</param>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES.</param>
	/// <returns>Returns the page with the grid.</returns>
	private _PrivilegesPage _GetGrid(string role, string objectType)
	{
		if(!_Grids.TryGetValue((role, objectType), out _PrivilegesPage? rval))
		{
			rval = new(_Defaults.Get(role, objectType), _AllRoles, false,
					   "postgresql:defaultprivileges.grid".LookUp("Privileges that new $type of $role get:", ("type", _GetTypeText(objectType)), ("role", role)), false);
			rval.Changed += _Page_Changed;
			_Grids[(role, objectType)] = rval;
		}
		return rval;
	}


	/// <summary>Removes the grids, so they are created again from the default privileges.</summary>
	private void _ClearGrids()
	{
		foreach(Panel i in _Hosts) { i.Controls.Clear(); }
		foreach(_PrivilegesPage i in _Grids.Values)
		{
			i.Changed -= _Page_Changed;
			i.Page.Dispose();
		}
		_Grids.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected role.</summary>
	private string _Role
	{
		get { return ((_ComboRole.SelectedItem as string) ?? _Defaults.CurrentUser); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the role field, for tests.</summary>
	internal ComboBox _RoleBox
	{
		get { return _ComboRole; }
	}


	/// <summary>Gets the list of the default privileges that exist, for tests.</summary>
	internal Label _DefinedLabel
	{
		get { return _LabelDefined; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the grid of the selected role and an object type, for tests.</summary>
	/// <param name="objectType">Keyword of ALTER DEFAULT PRIVILEGES, for example <c>TABLES</c>.</param>
	/// <returns>Returns the page with the grid.</returns>
	internal _PrivilegesPage _GetGrid(string objectType)
	{
		return _GetGrid(_Role, objectType);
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
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _Grids.Values.Select(m => m.Error).FirstOrDefault(m => m is not null); }
	}


	/// <inheritdoc/>
	/// <remarks>The statements of the roles in the order they were selected, per role in the order of the object types.</remarks>
	public IReadOnlyList<string> GetStatements()
	{
		if(Error is not null) { return []; }

		List<string> rval = [];
		foreach(string role in _Grids.Keys.Select(m => m.Role).Distinct())
		{
			foreach(string type in _Types)
			{
				if(_Grids.TryGetValue((role, type), out _PrivilegesPage? page)) { rval.AddRange(_Defaults.GetStatements(role, type, page.GetPrivileges())); }
			}
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the default privileges are read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlDefaultPrivileges.LoadAsync(_Catalog, _Defaults.Schema, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		if(_Loaded is not null) { _Defaults = _Loaded; }
		_Loaded = null;

		_ClearGrids();
		_FillDefined();
		_ShowRole();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>The explorer does not change.</remarks>
	public CatalogCommandResult GetResult()
	{
		return new(false);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		_ClearGrids();
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the grids of the selected role.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboRole_SelectedIndexChanged(object? sender, EventArgs e)
	{
		_ShowRole();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Changed event of a grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Page_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
