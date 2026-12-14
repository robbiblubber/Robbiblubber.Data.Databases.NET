namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL composite types and enums (New › Composite Type…, Enum… and
///          Properties… of a type).</summary>
/// <remarks><para>Pages: "General" with the name, the owner and the comment; "Attributes" of a composite type or "Values" of an
///          enum; "Privileges".</para>
///          <para>New attributes are added after the existing ones; values of an enum can be added and renamed, but not removed
///          or reordered. Base, range and multirange types are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TypeEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the name or the value.</summary>
	private const int _COL_NAME = 0;

	/// <summary>Column of the type of an attribute.</summary>
	private const int _COL_TYPE = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema, unquoted.</summary>
	private readonly string _Schema;

	/// <summary>Category: <see cref="PostgreSqlTypeDefinition.COMPOSITE"/> or <see cref="PostgreSqlTypeDefinition.ENUM"/>.</summary>
	private readonly string _Category;

	/// <summary>Folder that holds the type, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the type on the server, NULL for a new type.</summary>
	private PostgreSqlTypeDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlTypeDefinition? _Loaded = null;

	/// <summary>"Privileges" page, NULL if it is not shown.</summary>
	private _PrivilegesPage? _Privileges = null;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Kind of the type.</summary>
	private readonly TextBox _TextKind = new() { ReadOnly = true };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Attributes or values.</summary>
	private readonly DataGridView _Grid = _PostgreSqlEditors._CreateGrid();

	/// <summary>"Add".</summary>
	private readonly Button _ButtonAdd = _PostgreSqlEditors._CreateButton();

	/// <summary>"Remove".</summary>
	private readonly Button _ButtonRemove = _PostgreSqlEditors._CreateButton();

	/// <summary>"Up".</summary>
	private readonly Button _ButtonUp = _PostgreSqlEditors._CreateButton();

	/// <summary>"Down".</summary>
	private readonly Button _ButtonDown = _PostgreSqlEditors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="category">Category of a new type: <see cref="PostgreSqlTypeDefinition.COMPOSITE"/> or
	///                        <see cref="PostgreSqlTypeDefinition.ENUM"/>; not used for an existing type.</param>
	/// <param name="folder">Folder that holds the type, NULL if unknown.</param>
	/// <param name="usedNames">Names of the types of the folder; a new type gets another name.</param>
	/// <param name="roles">Names of the roles.</param>
	/// <param name="original">Definition of the existing type, NULL for a new type.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _TypeEditor(ICatalog catalog, string schema, string category, CatalogFolder? folder, IEnumerable<string> usedNames, IReadOnlyList<string> roles,
						 PostgreSqlTypeDefinition? original, CatalogCommandContext? context = null)
	{
		_Catalog = catalog;
		_Schema = schema;
		_Category = (original?.Category ?? category);
		_Folder = folder;
		_Original = original;
		bool isEnum = (_Category == PostgreSqlTypeDefinition.ENUM);

		if(original is null)
		{
			Title = (isEnum ? "postgresql:type.title.newenum".LookUp("New Enum") : "postgresql:type.title.newcomposite".LookUp("New Composite Type"));
		}
		else { Title = "postgresql:type.title".LookUp("Type Properties: $name", ("name", original.Name)); }

		_ComboOwner.Items.AddRange(roles.Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToArray<object>());
		_TextKind.Text = _Category switch
		{
			PostgreSqlTypeDefinition.ENUM => "postgresql:type.kind.enum".LookUp("Enum"),
			PostgreSqlTypeDefinition.COMPOSITE => "postgresql:type.kind.composite".LookUp("Composite type"),
			_ => "postgresql:type.kind.other".LookUp("Base, range or multirange type")
		};

		CatalogEditorPage general = new("postgresql:type.page.general".LookUp("General"));
		general.AddField("postgresql:type.name".LookUp("&Name:"), _TextName);
		general.AddField("postgresql:type.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("postgresql:type.kind".LookUp("Kind:"), _TextKind);
		general.AddField("postgresql:type.owner".LookUp("&Owner:"), _ComboOwner);
		general.AddField("postgresql:type.comment".LookUp("C&omment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { general.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }
		Pages = [general];

		if(_Category is PostgreSqlTypeDefinition.COMPOSITE or PostgreSqlTypeDefinition.ENUM)
		{
			CatalogEditorPage members = new(isEnum ? "postgresql:type.page.values".LookUp("Values") : "postgresql:type.page.attributes".LookUp("Attributes"));
			if(isEnum) { _Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:type.column.value".LookUp("Value"), 100F)); }
			else
			{
				_Grid.Columns.Add(_PostgreSqlEditors._TextColumn("postgresql:type.column.name".LookUp("Name"), 45F));
				_Grid.Columns.Add(_PostgreSqlEditors._SqlColumn("postgresql:type.column.type".LookUp("Type"), 55F, context, m => SqlCompletionPrefix.DATA_TYPE));
			}
			_ButtonAdd.Text = "postgresql:type.add".LookUp("&Add");
			_ButtonRemove.Text = "postgresql:type.remove".LookUp("&Remove");
			_ButtonUp.Text = "postgresql:type.up".LookUp("&Up");
			_ButtonDown.Text = "postgresql:type.down".LookUp("&Down");
			members.AddFill(_PostgreSqlEditors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove, _ButtonUp, _ButtonDown));
			if(original is not null)
			{
				members.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 0), MaximumSize = new Size(440, 0),
										   Text = (isEnum ? "postgresql:type.valueshint".LookUp("Values can be added and renamed, but not removed or reordered.")
														  : "postgresql:type.attributeshint".LookUp("New attributes are added after the existing ones; their order cannot change.")) });
			}
			Pages = [general, members];
		}

		_Fill(original ?? _CreateNew(schema, _Category, usedNames));
		_SetReadOnly();
		_UpdateButtons();

		foreach(Control i in new Control[] { _TextName, _TextComment, _ComboOwner }) { i.TextChanged += _Input_Changed; }
		_ComboOwner.SelectedIndexChanged += _Input_Changed;
		_Grid.CellValueChanged += _Input_Changed;
		_Grid.RowsRemoved += _Input_Changed;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += (s, e) =>
		{
			int n = _Grid.CurrentRow?.Index ?? -1;
			string name = _PostgreSqlEditors._GetNewName(isEnum ? "value" : "attribute", _Grid.Rows.Cast<DataGridViewRow>().Select(m => _PostgreSqlEditors._GetText(m, _COL_NAME)));
			if(isEnum && (n >= 0)) { _Grid.Rows.Insert(n + 1, name); n++; }
			else { n = (isEnum ? _Grid.Rows.Add(name) : _Grid.Rows.Add(name, "text")); }
			_PostgreSqlEditors._Edit(_Grid, _Grid.Rows[n], _COL_NAME);
			_OnInputChanged();
		};
		_ButtonRemove.Click += (s, e) =>
		{
			if(_Grid.CurrentRow is DataGridViewRow row) { _Grid.Rows.Remove(row); }
		};
		_ButtonUp.Click += (s, e) => _Move(-1);
		_ButtonDown.Click += (s, e) => _Move(1);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new type.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="category">Category: <see cref="PostgreSqlTypeDefinition.COMPOSITE"/> or <see cref="PostgreSqlTypeDefinition.ENUM"/>.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlSchemaItem schema, string category, CatalogCommandContext context)
	{
		using _TypeEditor editor = await _CreateEditorAsync(schema, category, context.Item, null, context.CancellationToken, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a type.</summary>
	/// <param name="type">Type.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the type no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem type, CatalogCommandContext context)
	{
		using _TypeEditor editor = await _LoadAsync(type, context.CancellationToken, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Creates the editor for a type with the page "Privileges".</summary>
	/// <param name="type">Type.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the type no longer exists.</exception>
	internal static async Task<_TypeEditor> _LoadAsync(PostgreSqlObjectItem type, CancellationToken cancellationToken, CatalogCommandContext? context = null)
	{
		PostgreSqlTypeDefinition original = (await PostgreSqlTypeDefinition.LoadAsync(type.Catalog, type.Oid, cancellationToken)
											 ?? throw new InvalidOperationException("postgresql:type.missing".LookUp("The type $name no longer exists.", ("name", type.DisplayName))));

		_TypeEditor rval = new(type.Catalog, original.Schema, original.Category, (type.Parent as CatalogFolder), [],
							   await PostgreSqlRoleDefinition.GetRoleNamesAsync(type.Catalog, cancellationToken), original, context);
		rval._SetPrivileges(await _PrivilegesPage._CreateAsync(type.Catalog, string.Empty, type, cancellationToken));
		return rval;
	}


	/// <summary>Creates an editor for a new type with the page "Privileges".</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="category">Category.</param>
	/// <param name="item">Item the command was called for, the schema or the folder of the types.</param>
	/// <param name="roles">Names of the roles, NULL to read them.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_TypeEditor> _CreateEditorAsync(PostgreSqlSchemaItem schema, string category, ICatalogItem? item, IReadOnlyList<string>? roles,
															   CancellationToken cancellationToken, CatalogCommandContext? context = null)
	{
		CatalogFolder? folder = ((item as CatalogFolder) ?? await _PostgreSqlEditors._GetFolderAsync(schema, CatalogKind.UserDefinedType, cancellationToken));
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, cancellationToken);
		roles ??= await PostgreSqlRoleDefinition.GetRoleNamesAsync(schema.Catalog, cancellationToken);

		_TypeEditor rval = new(schema.Catalog, schema.Name, category, folder, names, roles, null, context);
		PostgreSqlPrivileges privileges = await PostgreSqlPrivileges.CreateAsync(schema.Catalog, "TYPE", cancellationToken);
		rval._SetPrivileges(new _PrivilegesPage(privileges.GetDefault(), roles, true));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new type to start from: a name that is not used yet, and no attributes or values.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="category">Category.</param>
	/// <param name="usedNames">Names of the types of the folder.</param>
	/// <returns>Returns the definition.</returns>
	private static PostgreSqlTypeDefinition _CreateNew(string schema, string category, IEnumerable<string> usedNames)
	{
		return new(schema, _PostgreSqlEditors._GetNewName(((category == PostgreSqlTypeDefinition.ENUM) ? "new_enum" : "new_type"), usedNames), category);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlTypeDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextSchema.Text = definition.Schema;
			_ComboOwner.Text = (definition.Owner ?? string.Empty);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Grid.Rows.Clear();
			foreach(PostgreSqlTypeMember i in definition.Members)
			{
				int n = ((_Grid.Columns.Count == 1) ? _Grid.Rows.Add(i.Name) : _Grid.Rows.Add(i.Name, i.Value));
				_Grid.Rows[n].Tag = i.Original;
			}
		}
		finally { _Filling = false; }
	}


	/// <summary>Makes the controls read-only if the type cannot be changed with the editor.</summary>
	private void _SetReadOnly()
	{
		if(!IsReadOnly) { return; }

		_TextName.ReadOnly = _TextComment.ReadOnly = _Grid.ReadOnly = true;
		_PostgreSqlEditors._Lock(_ComboOwner, _ComboOwner.Text);
	}


	/// <summary>Enables the buttons.</summary>
	private void _UpdateButtons()
	{
		int n = (_Grid.CurrentRow?.Index ?? -1);
		_ButtonAdd.Enabled = (!IsReadOnly);
		_ButtonRemove.Enabled = ((!IsReadOnly) && (n >= 0));
		_ButtonUp.Enabled = ((!IsReadOnly) && (n > 0));
		_ButtonDown.Enabled = ((!IsReadOnly) && (n >= 0) && (n < (_Grid.Rows.Count - 1)));
	}


	/// <summary>Moves the current row.</summary>
	/// <param name="offset">-1 to move it up, 1 to move it down.</param>
	private void _Move(int offset)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		int n = (row.Index + offset);
		if((n < 0) || (n >= _Grid.Rows.Count)) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Grid.Rows.Insert(n, row);
		_PostgreSqlEditors._Edit(_Grid, row, -1);
		_OnInputChanged();
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlTypeDefinition _GetDefinition()
	{
		PostgreSqlTypeDefinition rval = (_Original?.Clone() ?? new PostgreSqlTypeDefinition(_Schema, string.Empty, _Category));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = (_PostgreSqlEditors._NullIfEmpty(_ComboOwner.Text.Trim()) ?? _Original?.Owner);
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		if(_Grid.Columns.Count == 0) { return rval; }

		rval.Members.Clear();
		foreach(DataGridViewRow i in _Grid.Rows)
		{
			string name = _PostgreSqlEditors._GetText(i, _COL_NAME);
			rval.Members.Add(new((_Category == PostgreSqlTypeDefinition.ENUM) ? name : name.Trim(),
								 ((_Grid.Columns.Count > 1) ? _PostgreSqlEditors._GetText(i, _COL_TYPE).Trim() : string.Empty), (i.Tag as string)));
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


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the grid of the attributes or values, for tests.</summary>
	internal DataGridView _MemberGrid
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
		page.ReadOnly = IsReadOnly;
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return (IsReadOnly ? null : (_GetDefinition().GetError(_Original) ?? _Privileges?.Error)); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlTypeDefinition definition = _GetDefinition();
		if(IsReadOnly || (definition.GetError(_Original) is not null)) { return []; }

		return [.. definition.GetStatements(_Original), .. (_Privileges?.GetStatements(definition.QualifiedName, (_Original is null)) ?? [])];
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the type is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlTypeDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);

		_Loaded = await PostgreSqlTypeDefinition.LoadByNameAsync(_Catalog, definition.QualifiedName, cancellationToken);
		if(_Privileges is not null) { await _Privileges.ReloadAsync(_Catalog, definition.QualifiedName, cancellationToken); }
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_Privileges?.Applied();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, CatalogKind.UserDefinedType, _Original?.Name);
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
