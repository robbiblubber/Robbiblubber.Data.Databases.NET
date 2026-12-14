namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of H2 domains (New › Domain…, Properties… of a domain).</summary>
/// <remarks>Pages: "General" (name, schema, base type, default, ON UPDATE, comment) and "Constraints" (CHECK constraints on
///          <c>VALUE</c>). H2 cannot change the base type of an existing domain.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DomainEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Index of the name column of the constraints grid.</summary>
	private const int _CON_NAME = 0;

	/// <summary>Index of the condition column of the constraints grid.</summary>
	private const int _CON_CONDITION = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Base types offered; any other type can be entered.</summary>
	private static readonly string[] _Types = ["INTEGER", "BIGINT", "SMALLINT", "NUMERIC(10, 2)", "DOUBLE PRECISION", "BOOLEAN", "CHARACTER VARYING(255)", "CHARACTER(10)",
											   "DATE", "TIME", "TIMESTAMP", "TIMESTAMP WITH TIME ZONE", "UUID", "JSON"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Folder that holds the domain, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the domain in the database, NULL for a new domain.</summary>
	private H2DomainDefinition? _Original;

	/// <summary>Definition that the pages edit.</summary>
	private H2DomainDefinition _Target;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private H2DomainDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Constraints" page.</summary>
	private readonly CatalogEditorPage _PageConstraints;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Base type.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Base type of an existing domain, which cannot be changed.</summary>
	private readonly TextBox _TextType = new() { ReadOnly = true };

	/// <summary>Default.</summary>
	private readonly SqlTextField _TextDefault = new();

	/// <summary>ON UPDATE expression.</summary>
	private readonly SqlTextField _TextOnUpdate = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _H2Editors._CreateCommentBox();

	/// <summary>CHECK constraints.</summary>
	private readonly DataGridView _Grid = _H2Editors._CreateGrid();

	/// <summary>"Add CHECK" button.</summary>
	private readonly Button _ButtonAdd = _H2Editors._CreateButton();

	/// <summary>"Remove" button.</summary>
	private readonly Button _ButtonRemove = _H2Editors._CreateButton();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="folder">Folder that holds the domain, NULL if unknown.</param>
	/// <param name="usedNames">Names of the domains of the schema; a new domain gets another name.</param>
	/// <param name="original">Definition of the existing domain, NULL for a new domain.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion.</param>
	internal _DomainEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, H2DomainDefinition? original, CatalogCommandContext? context)
	{
		_Catalog = catalog;
		_Folder = folder;
		_Original = original;
		_Target = (original?.Clone() ?? new H2DomainDefinition(schema, _H2Editors._GetNewName("NEW_DOMAIN", usedNames)));

		Title = ((original is null) ? "h2:domain.title.new".LookUp("New Domain") : "h2:domain.title.properties".LookUp("Domain Properties: $name", ("name", original.Name)));

		_PageGeneral = new("h2:domain.page.general".LookUp("General"));
		_PageGeneral.AddField("h2:domain.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("h2:domain.schema".LookUp("Schema:"), _TextSchema);
		_ComboType.Items.AddRange(_Types);
		_PageGeneral.AddField("h2:domain.type".LookUp("&Base type:"), _ComboType);
		_PageGeneral.AddField("h2:domain.default".LookUp("&Default:"), _TextDefault);
		_PageGeneral.AddField("h2:domain.onupdate".LookUp("On &update:"), _TextOnUpdate);
		_PageGeneral.AddField("h2:domain.comment".LookUp("C&omment:"), _TextComment);
		if(original is not null) { _PageGeneral.AddFooter(_H2Editors._CreateFooter("h2:domain.typehint".LookUp("H2 cannot change the base type of a domain."))); }
		_H2Editors._Configure(_TextDefault, context, () => SqlCompletionPrefix.EXPRESSION);
		_H2Editors._Configure(_TextOnUpdate, context, () => SqlCompletionPrefix.EXPRESSION);

		_PageConstraints = new("h2:domain.page.constraints".LookUp("Constraints"));
		_Grid.Columns.Add(_H2Editors._TextColumn("h2:domain.constraint.name".LookUp("Name"), 30F));
		_Grid.Columns.Add(_H2Editors._SqlColumn("h2:domain.constraint.condition".LookUp("Condition"), 70F, context, m => SqlCompletionPrefix.EXPRESSION));
		_ButtonAdd.Text = "h2:domain.addcheck".LookUp("Add C&HECK");
		_ButtonRemove.Text = "h2:domain.remove".LookUp("&Remove");
		_PageConstraints.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
											Text = "h2:domain.constrainthint".LookUp("The conditions refer to the value as VALUE, for example VALUE > 0.") });
		_PageConstraints.AddFill(_H2Editors._CreateGridPanel(_Grid, _ButtonAdd, _ButtonRemove));

		Pages = [_PageGeneral, _PageConstraints];

		_Fill();

		_TextName.TextChanged += _Input_Changed;
		_ComboType.TextChanged += _Input_Changed;
		_TextDefault.TextChanged += _Input_Changed;
		_TextOnUpdate.TextChanged += _Input_Changed;
		_TextComment.TextChanged += _Input_Changed;
		_Grid.CellValueChanged += _Grid_CellValueChanged;
		_Grid.DataError += (s, e) => e.ThrowException = false;
		_Grid.SelectionChanged += (s, e) => _UpdateButtons();
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += _ButtonRemove_Click;
		_UpdateButtons();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new domain.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(H2SchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _H2Editors._GetFolderAsync(schema, CatalogKind.UserDefinedType, context.CancellationToken));

		using _DomainEditor editor = new(schema.Catalog, schema.Name, folder, await _H2Editors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a domain.</summary>
	/// <param name="domain">Domain.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the domain no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(H2ObjectItem domain, CatalogCommandContext context)
	{
		H2DomainDefinition original = (await H2DomainDefinition.LoadAsync(domain.Catalog, domain.SchemaName, domain.Name, context.CancellationToken)
									   ?? throw new InvalidOperationException("h2:domain.missing".LookUp("The domain $name no longer exists.", ("name", domain.QualifiedName))));

		using _DomainEditor editor = new(domain.Catalog, domain.SchemaName, (domain.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the definition that the pages edit.</summary>
	private void _Fill()
	{
		_Filling = true;
		try
		{
			_TextName.Text = _Target.Name;
			_TextSchema.Text = _Target.Schema;
			_ComboType.Text = _Target.BaseType;
			if(_Original is not null) { _H2Editors._Lock(_ComboType, _TextType, _Target.BaseType); }
			_TextDefault.Text = (_Target.Default ?? string.Empty);
			_TextOnUpdate.Text = (_Target.OnUpdate ?? string.Empty);
			_TextComment.Text = _H2Editors._ShowComment(_Target.Comment);

			_Grid.Rows.Clear();
			foreach(H2CheckConstraint i in _Target.Checks) { _AddRow(i); }
		}
		finally { _Filling = false; }
	}


	/// <summary>Adds a row for a constraint.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns the row.</returns>
	private DataGridViewRow _AddRow(H2CheckConstraint constraint)
	{
		bool filling = _Filling;
		_Filling = true;
		try
		{
			int n = _Grid.Rows.Add((constraint.Name ?? string.Empty), constraint.Expression);
			_Grid.Rows[n].Tag = constraint;
			return _Grid.Rows[n];
		}
		finally { _Filling = filling; }
	}


	/// <summary>Enables or disables the buttons.</summary>
	private void _UpdateButtons()
	{
		_ButtonRemove.Enabled = (_Grid.CurrentRow is not null);
	}


	/// <summary>Updates the buttons and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(_Filling) { return; }

		_UpdateButtons();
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


	/// <summary>Gets the ON UPDATE field, for tests.</summary>
	internal TextBoxBase _OnUpdateBox
	{
		get { return _TextOnUpdate; }
	}


	/// <summary>Gets the constraints grid, for tests.</summary>
	internal DataGridView _ConstraintsGrid
	{
		get { return _Grid; }
	}


	/// <summary>Gets the definition that the pages edit, for tests.</summary>
	internal H2DomainDefinition _Definition
	{
		get { return _Target; }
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
		get { return _Target.GetError(_Original); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _Target.GetStatements(_Original);
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await _H2Editors._ExecuteAsync(_Catalog, statements, cancellationToken);
		_Loaded = await H2DomainDefinition.LoadAsync(_Catalog, _Target.Schema, _Target.Name.Trim(), cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _Target.Clone());
		_Target = _Original.Clone();
		_Loaded = null;
		_Fill();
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
		_ComboType.Dispose();
		_TextType.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the fields of the "General" page.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if(_Filling) { return; }

		_Target.Name = _TextName.Text.Trim();
		_Target.BaseType = _ComboType.Text.Trim();
		_Target.Default = _H2Editors._NullIfEmpty(_TextDefault.Text.Trim());
		_Target.OnUpdate = _H2Editors._NullIfEmpty(_TextOnUpdate.Text.Trim());
		_Target.Comment = _H2Editors._GetComment(_TextComment);
		_OnInputChanged();
	}


	/// <summary>Handles the CellValueChanged event of the constraints grid.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
	{
		if(_Filling || (e.RowIndex < 0)) { return; }

		DataGridViewRow row = _Grid.Rows[e.RowIndex];
		H2CheckConstraint constraint = (H2CheckConstraint) row.Tag!;
		constraint.Name = _H2Editors._NullIfEmpty(_H2Editors._GetText(row, _CON_NAME));
		constraint.Expression = _H2Editors._GetText(row, _CON_CONDITION);
		_OnInputChanged();
	}


	/// <summary>Handles the Click event of the "Add CHECK" button: a constraint is added and its condition is edited.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		H2CheckConstraint constraint = new(string.Empty);
		_Target.Checks.Add(constraint);
		_H2Editors._Edit(_Grid, _AddRow(constraint), _CON_CONDITION);
		_OnInputChanged();
	}


	/// <summary>Handles the Click event of the "Remove" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonRemove_Click(object? sender, EventArgs e)
	{
		if(_Grid.CurrentRow is not DataGridViewRow row) { return; }

		_Grid.EndEdit();
		_Grid.Rows.Remove(row);
		_Target.Checks.Remove((H2CheckConstraint) row.Tag!);
		_OnInputChanged();
	}
}
