namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL domains (New › Domain… and Properties… of a domain).</summary>
/// <remarks><para>Pages: "General" with the name, the owner, the base type, the default, NOT NULL and the comment; "Checks" with
///          the check constraints; "Privileges".</para>
///          <para>The base type of an existing domain cannot be changed. A check constraint whose expression changes is dropped and
///          added again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DomainEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the name of a constraint.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the expression of a constraint.</summary>
	private const int _COL_EXPRESSION = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Folder that holds the domain, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the domain on the server, NULL for a new domain.</summary>
	private PostgreSqlDomainDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlDomainDefinition? _Loaded = null;

	/// <summary>"Privileges" page, NULL if it is not shown.</summary>
	private _PrivilegesPage? _Privileges = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Base type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Default.</summary>
	private readonly SqlTextField _TextDefault = new();

	/// <summary>NOT NULL.</summary>
	private readonly CheckBox _CheckNotNull = new() { AutoSize = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Check constraints.</summary>
	private readonly DataGridView _Grid = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add".</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove".</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the domain, NULL if unknown.</param>
	/// <param name="usedNames">Names of the domains of the folder; a new domain gets another name.</param>
	/// <param name="roles">Names of the roles.</param>
	/// <param name="types">Data types for the base type.</param>
	/// <param name="original">Definition of the existing domain, NULL for a new domain.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _DomainEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, IReadOnlyList<string> roles, IReadOnlyList<string> types,
						   PostgreSqlDomainDefinition? original, CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:domain.title.new".LookUp("New Domain") : "postgresql:domain.title".LookUp("Domain Properties: $name", ("name", original.Name)));

		_ComboOwner.Items.AddRange(roles.Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToArray<object>());
		_ComboType.Items.AddRange(types.ToArray<object>());

		CatalogEditorPage general = new("postgresql:domain.page.general".LookUp("General"));
		general.AddField("postgresql:domain.name".LookUp("&Name:"), _TextName);
		general.AddField("postgresql:domain.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("postgresql:domain.owner".LookUp("&Owner:"), _ComboOwner);
		general.AddField("postgresql:domain.basetype".LookUp("&Base type:"), _ComboType);
		general.AddField("postgresql:domain.default".LookUp("&Default:"), _TextDefault);
		_PostgreSqlEditors._Configure(_TextDefault, context, () => SqlCompletionPrefix.EXPRESSION);
		_CheckNotNull.Text = "postgresql:domain.notnull".LookUp("No N&ULL values (NOT NULL)");
		general.AddField(string.Empty, _CheckNotNull);
		general.AddField("postgresql:domain.comment".LookUp("C&omment:"), _TextComment);

		CatalogEditorPage checks = new("postgresql:domain.page.checks".LookUp("Checks"));
		_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:domain.column.name".LookUp("Name"), 35F));
		_Grid.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:domain.column.expression".LookUp("Expression"), 65F, context, m => SqlCompletionPrefix.EXPRESSION));
		_ButtonAdd.Text = "postgresql:domain.add".LookUp("&Add");
		_ButtonRemove.Text = "postgresql:domain.remove".LookUp("&Remove");
		checks.AddFill(_PostgreSqlEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove));
		checks.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 0), MaximumSize = new Size(440, 0),
								  Text = "postgresql:domain.checkshint".LookUp("VALUE stands for the value, for example VALUE > 0. An empty name is generated by the server.") });
		Pages = [general, checks];

		_Fill(original ?? new PostgreSqlDomainDefinition(schema, _PostgreSqlEditors._GetNewName("new_domain", usedNames)));
		if(original is not null) { _PostgreSqlEditors._Lock(_ComboType, original.BaseType); }
		_ButtonRemove.Enabled = false;

		foreach(Control i in new Control[] { _TextName, _TextComment, _TextDefault, _ComboOwner, _ComboType }) { i.TextChanged += _Input_Changed; }
		foreach(ComboBox i in new[] { _ComboOwner, _ComboType }) { i.SelectedIndexChanged += _Input_Changed; }
		_CheckNotNull.CheckedChanged += _Input_Changed;
		_Grid.CellValueChanged += _Input_Changed;
		_Grid.RowsRemoved += _Input_Changed;
		_Grid.SelectionChanged += (s, e) => _ButtonRemove.Enabled = (_Grid.CurrentRow is not null);
		_ButtonAdd.Click += (s, e) =>
		{
			string name = _PostgreSqlEditors._GetNewName(_TextName.Text.Trim() + "_check", _Grid.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _COL_NAME)));
			int n = _Grid.Rows.Add(name, "VALUE IS NOT NULL");
			_PostgreSqlEditors._Edit(_Grid, _Grid.Rows[n], _COL_EXPRESSION);
			_OnInputChanged();
		};
		_ButtonRemove.Click += (s, e) =>
		{
			if(_Grid.CurrentRow is DataGridViewRow row) { _Grid.Rows.Remove(row); }
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new domain.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, CatalogCommandContext context)
	{
		using _DomainEditor editor = await _CreateEditorAsync(schema, context.Item, context.CancellationToken, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a domain.</summary>
	/// <param name="domain">Domain.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the domain no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem domain, CatalogCommandContext context)
	{
		using _DomainEditor editor = await _LoadAsync(domain, context.CancellationToken, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Creates the editor for a domain with the page "Privileges".</summary>
	/// <param name="domain">Domain.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the domain no longer exists.</exception>
	internal static async Task<_DomainEditor> _LoadAsync(PostgreSqlObjectItem domain, CancellationToken cancellationToken, CatalogCommandContext? context = null)
	{
		PostgreSqlDomainDefinition original = (await PostgreSqlDomainDefinition.LoadAsync(domain.Catalog, domain.Oid, cancellationToken)
											   ?? throw new InvalidOperationException("postgresql:domain.missing".LookUp("The domain $name no longer exists.", ("name", domain.DisplayName))));

		_DomainEditor rval = new(domain.Catalog, original.Schema, (domain.Parent as CatalogFolder), [],
								 await PostgreSqlRoleDefinition.GetRoleNamesAsync(domain.Catalog, cancellationToken), [], original, context);
		rval._SetPrivileges(await _PrivilegesPage._CreateAsync(domain.Catalog, string.Empty, domain, cancellationToken));
		return rval;
	}


	/// <summary>Creates an editor for a new domain with the page "Privileges".</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="item">Item the command was called for, the schema or the folder of the domains.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_DomainEditor> _CreateEditorAsync(PostgreSqlSchemaItem schema, ICatalogItem? item, CancellationToken cancellationToken, CatalogCommandContext? context = null)
	{
		CatalogFolder? folder = ((item as CatalogFolder) ?? await _PostgreSqlEditors._GetFolderAsync(schema, PostgreSqlKinds.Domain, cancellationToken));
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, cancellationToken);
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(schema.Catalog, cancellationToken);
		IReadOnlyList<string> types = await PostgreSqlRoutineDefinition.GetTypeNamesAsync(schema.Catalog, cancellationToken);

		_DomainEditor rval = new(schema.Catalog, schema.Name, folder, names, roles, types, null, context);
		PostgreSqlPrivileges privileges = await PostgreSqlPrivileges.CreateAsync(schema.Catalog, "DOMAIN", cancellationToken);
		rval._SetPrivileges(new _PrivilegesPage(privileges.GetDefault(), roles, true));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlDomainDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_ComboOwner.Text = (definition.Owner ?? string.Empty);
			_ComboType.Text = definition.BaseType;
			_TextDefault.Text = (definition.Default ?? string.Empty);
			_CheckNotNull.Checked = definition.NotNull;
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Grid.Rows.Clear();
			foreach(PostgreSqlTypeMember i in definition.Checks)
			{
				int n = _Grid.Rows.Add(i.Name, i.Value);
				_Grid.Rows[n].Tag = i.Original;
			}
		}
		finally { _Filling = false; }
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlDomainDefinition _GetDefinition()
	{
		PostgreSqlDomainDefinition rval = (_Original?.Clone() ?? new PostgreSqlDomainDefinition(_Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = (_PostgreSqlEditors._NullIfEmpty(_ComboOwner.Text.Trim()) ?? _Original?.Owner);
		rval.BaseType = _ComboType.Text.Trim();
		rval.Default = _PostgreSqlEditors._NullIfEmpty(_TextDefault.Text.Trim());
		rval.NotNull = _CheckNotNull.Checked;
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.Checks.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			rval.Checks.Add(new(_PostgreSqlEditors._GetText(i, _COL_NAME).Trim(), _PostgreSqlEditors._GetText(i, _COL_EXPRESSION).Trim(), (i.Tag as string)));
		}
		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the base type box, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the default field, for tests.</summary>
	internal TextBoxBase _DefaultBox
	{
		get { return _TextDefault; }
	}


	/// <summary>Gets the NOT NULL box, for tests.</summary>
	internal CheckBox _NotNullBox
	{
		get { return _CheckNotNull; }
	}


	/// <summary>Gets the grid of the check constraints, for tests.</summary>
	internal DataGridView _CheckGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the page "Privileges".</summary>
	/// <param name="page">Page, NULL if the privileges cannot be read; then nothing is added.</param>
	internal void _SetPrivileges(_PrivilegesPage? page)
	{
		if(page is null) { return; }

		_Privileges = page;
		Pages = [.. Pages, page.Page];
		page.Changed += (s, e) => _OnInputChanged();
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
		get; private set;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return (_GetDefinition().GetError(_Original) ?? _Privileges?.Error); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlDomainDefinition definition = _GetDefinition();
		if(definition.GetError(_Original) is not null) { return []; }

		return [.. definition.GetStatements(_Original), .. (_Privileges?.GetStatements(definition.QualifiedName, (_Original is null)) ?? [])];
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the domain is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlDomainDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);

		_Loaded = await PostgreSqlDomainDefinition.LoadByNameAsync(_Catalog, definition.QualifiedName, cancellationToken);
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, definition.QualifiedName, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_PostgreSqlEditors._Lock(_ComboType, _Original.BaseType);
		_Privileges?.Applied();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, PostgreSqlKinds.Domain, _Original?.Name);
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
		_OnInputChanged();
	}
}
