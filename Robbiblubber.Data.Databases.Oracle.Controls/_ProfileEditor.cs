namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle profiles (New › Profile… and Properties… of a profile).</summary>
/// <remarks><para>Pages: "General" with the name, "Resources" with the kernel limits and "Passwords" with the password limits.
///          Each limit is <c>DEFAULT</c>, <c>UNLIMITED</c>, a number or an expression such as <c>1/24</c>; the profile
///          <c>DEFAULT</c> cannot use <c>DEFAULT</c>.</para>
///          <para>Profiles cannot be renamed. Common profiles are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ProfileEditor: _DefinitionEditor<OracleProfileDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the resource.</summary>
	private const int _COL_RESOURCE = 0;

	/// <summary>Column of the value.</summary>
	private const int _COL_VALUE = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Grid of the kernel limits.</summary>
	private readonly DataGridView _GridKernel = _OracleEditors._CreateGrid();

	/// <summary>Grid of the password limits.</summary>
	private readonly DataGridView _GridPassword = _OracleEditors._CreateGrid();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="folder">Folder "Profiles", NULL if unknown.</param>
	/// <param name="template">Definition of a new profile with all limits (<see cref="OracleProfileDefinition.CreateAsync"/>), NULL
	///                        for an existing profile.</param>
	/// <param name="original">Definition of the existing profile, NULL for a new profile.</param>
	internal _ProfileEditor(ICatalog catalog, CatalogFolder? folder, OracleProfileDefinition? template, OracleProfileDefinition? original):
							base(catalog, folder, OracleKinds.Profile, original)
	{
		Title = ((original is null) ? "oracle:profile.title.new".LookUp("New Profile") : "oracle:profile.title.properties".LookUp("Profile Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		_OracleEditors._AddHint(general, "oracle:profile.hint".LookUp("Users get the limits of their profile; DEFAULT takes the limit of the profile DEFAULT."));
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason);

		CatalogEditorPage kernel = _CreatePage(_GridKernel, "oracle:profile.page.kernel".LookUp("Resources"),
											   "oracle:profile.kernelhint".LookUp("Values are numbers, UNLIMITED or DEFAULT; PRIVATE_SGA takes a size such as 64K or 10M."));
		CatalogEditorPage password = _CreatePage(_GridPassword, "oracle:profile.page.password".LookUp("Passwords"),
												 "oracle:profile.passwordhint".LookUp("Times are days and can be expressions such as 1/24; PASSWORD_VERIFY_FUNCTION takes a function or NULL."));
		Pages = [general, kernel, password];

		_Show(original ?? template ?? new OracleProfileDefinition(string.Empty, []));
		if(IsReadOnly)
		{
			_TextName.ReadOnly = true;
			_GridKernel.ReadOnly = _GridPassword.ReadOnly = true;
		}

		_Watch(_TextName);
		_OracleEditors._WatchGrid(_GridKernel, _OnInputChanged);
		_OracleEditors._WatchGrid(_GridPassword, _OnInputChanged);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new profile.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(ICatalog catalog, CatalogCommandContext context)
	{
		CatalogFolder? folder = _SecurityLists._GetFolder(catalog, context.Item, OracleKinds.Profile);
		string name = _OracleEditors._GetNewName("NEW_PROFILE", await _OracleEditors._GetNamesAsync(folder, context.CancellationToken));
		OracleProfileDefinition template = await OracleProfileDefinition.CreateAsync(catalog, name, context.CancellationToken);

		using _ProfileEditor editor = new(catalog, folder, template, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a profile.</summary>
	/// <param name="profile">Profile.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the profile no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem profile, CatalogCommandContext context)
	{
		OracleProfileDefinition original = (await OracleProfileDefinition.LoadAsync(profile.Catalog, profile.Name, context.CancellationToken) ??
											throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", profile.Name))));

		using _ProfileEditor editor = new(profile.Catalog, (profile.Parent as CatalogFolder), null, original);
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


	/// <summary>Gets the grid of the kernel limits, for tests.</summary>
	internal DataGridView _KernelGrid
	{
		get { return _GridKernel; }
	}


	/// <summary>Gets the grid of the password limits, for tests.</summary>
	internal DataGridView _PasswordGrid
	{
		get { return _GridPassword; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a page with a grid of limits.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="text">Text of the page.</param>
	/// <param name="hint">Hint.</param>
	/// <returns>Returns the page.</returns>
	private static CatalogEditorPage _CreatePage(DataGridView grid, string text, string hint)
	{
		DataGridViewTextBoxColumn resource = _OracleEditors._TextColumn("oracle:profile.column.resource".LookUp("Resource"), 55F);
		resource.ReadOnly = true;
		grid.Columns.Add(resource);
		grid.Columns.Add(_OracleEditors._TextColumn("oracle:profile.column.value".LookUp("Limit"), 45F));
		grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = false;

		CatalogEditorPage rval = new(text);
		rval.AddFill(_OracleEditors._CreateGridPanel(grid));
		_OracleEditors._AddHint(rval, hint);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleProfileDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_GridKernel.Rows.Clear();
		_GridPassword.Rows.Clear();
		foreach(OracleProfileLimit i in definition.Limits)
		{
			(i.IsPassword ? _GridPassword : _GridKernel).Rows.Add(i.Resource, i.Value);
		}

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _TextName.ReadOnly = true; }
	}


	/// <inheritdoc/>
	protected override OracleProfileDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleProfileDefinition rval = (_Original?.Clone() ?? new OracleProfileDefinition(string.Empty, []));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);

		rval.Limits.Clear();
		foreach((DataGridView grid, bool password) in new[] { (_GridKernel, false), (_GridPassword, true) })
		{
			foreach(DataGridViewRow i in grid.Rows)
			{
				string resource = _OracleEditors._GetText(i, _COL_RESOURCE), value = _OracleEditors._GetText(i, _COL_VALUE);
				if(resource.Length == 0) { continue; }
				rval.Limits.Add(new OracleProfileLimit(resource, password, ((value.Length == 0) ? OracleProfileLimit.DEFAULT : value)));
			}
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleProfileDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleProfileDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleProfileDefinition?> _LoadAsync(OracleProfileDefinition definition, CancellationToken cancellationToken)
	{
		return OracleProfileDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleProfileDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleProfileDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
