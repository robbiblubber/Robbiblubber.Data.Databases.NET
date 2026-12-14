namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of row level security policies (New › Policy… and Properties… of a policy).</summary>
/// <remarks><para>Pages: "General" (name, table, command, type, roles, comment), "Using" (the rows a role sees, changes and
///          deletes) and "With Check" (the rows a role may write).</para>
///          <para>The name, the roles, the expressions and the comment are changed with ALTER POLICY and COMMENT; a change of the
///          command or the type, or removing an expression, drops the policy and creates it again. An expression the command does
///          not use is disabled and ignored.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PolicyEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Qualified name of the table.</summary>
	private readonly string _Table;

	/// <summary>Folder that holds the policy, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the policy in the database, NULL for a new policy.</summary>
	private PostgreSqlPolicyDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlPolicyDefinition? _Loaded = null;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Using" page.</summary>
	private readonly CatalogEditorPage _PageUsing;

	/// <summary>"With Check" page.</summary>
	private readonly CatalogEditorPage _PageCheck;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Table.</summary>
	private readonly TextBox _TextTable = new() { ReadOnly = true };

	/// <summary>Command.</summary>
	private readonly ComboBox _ComboCommand = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Type: permissive or restrictive.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Roles.</summary>
	private readonly CheckedListBox _ListRoles = new() { CheckOnClick = true, IntegralHeight = false, Height = 120 };

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>Note on the "General" page.</summary>
	private readonly Label _LabelNote = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Note on the "General" page if row level security is off for the table.</summary>
	private readonly Label _LabelRowSecurity = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };

	/// <summary>Expression of USING.</summary>
	private readonly SqlEditor _Using = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Expression of WITH CHECK.</summary>
	private readonly SqlEditor _Check = new() { Multiline = true, WordWrap = true, BorderStyle = BorderStyle.FixedSingle };

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="roles">Names of the roles of the server.</param>
	/// <param name="rowSecurity">Determines if row level security is enabled for the table.</param>
	/// <param name="folder">Folder that holds the policy, NULL if unknown.</param>
	/// <param name="usedNames">Names of the policies of the table; a new policy gets another name.</param>
	/// <param name="original">Definition of the existing policy, NULL for a new policy.</param>
	/// <param name="context">Context of the command, NULL for none.</param>
	internal _PolicyEditor(ICatalog catalog, string table, IReadOnlyList<string> roles, bool rowSecurity, CatalogFolder? folder, IEnumerable<string> usedNames,
						   PostgreSqlPolicyDefinition? original, CatalogCommandContext? context)
	{
		ListCommands.Attach(_ListRoles);
		_Catalog = catalog;
		_Table = table;
		_Folder = folder;
		_Original = original;

		Title = ((original is null) ? "postgresql:policy.title.new".LookUp("New Policy on $table", ("table", table))
									: "postgresql:policy.title.properties".LookUp("Policy Properties: $name", ("name", original.Name)));

		_ComboCommand.Items.AddRange(PostgreSqlPolicyDefinition.Commands.ToArray());
		_ComboType.Items.AddRange(["postgresql:policy.permissive".LookUp("Permissive (any permissive policy allows a row)"),
								   "postgresql:policy.restrictive".LookUp("Restrictive (every restrictive policy must allow a row)")]);
		_ListRoles.Items.AddRange(roles.ToArray());
		foreach(string i in (original?.Roles ?? []).Where(m => !roles.Contains(m))) { _ListRoles.Items.Add(i); }

		_PageGeneral = new("postgresql:policy.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:policy.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:policy.table".LookUp("Table:"), _TextTable);
		_PageGeneral.AddField("postgresql:policy.command".LookUp("Co&mmand:"), _ComboCommand);
		_PageGeneral.AddField("postgresql:policy.type".LookUp("&Type:"), _ComboType);
		_PageGeneral.AddField("postgresql:policy.roles".LookUp("&Roles:"), _ListRoles);
		_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:policy.roleshint".LookUp("If no role is checked, the policy applies to all roles (PUBLIC).") });
		_PageGeneral.AddField("postgresql:policy.comment".LookUp("C&omment:"), _TextComment);
		_PageGeneral.AddFooter(_LabelRowSecurity);
		_PageGeneral.AddFooter(_LabelNote);
		_LabelRowSecurity.Text = (rowSecurity ? string.Empty
								  : "postgresql:policy.rowsecurityoff".LookUp("Row level security is off for the table, so the policy has no effect yet; turn it on in the table properties."));

		_PageUsing = new("postgresql:policy.page.using".LookUp("Using"));
		_PageUsing.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									  Text = "postgresql:policy.usinghint".LookUp("Existing rows for which this condition is true can be seen, updated and deleted (SELECT, UPDATE, DELETE). If it is empty, the policy allows no rows; enter true for all rows.") });
		_PageUsing.AddFill(_Using);

		_PageCheck = new("postgresql:policy.page.check".LookUp("With Check"));
		_PageCheck.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6),
									  Text = "postgresql:policy.checkhint".LookUp("New and changed rows must meet this condition (INSERT, UPDATE). If it is empty, the condition of Using applies.") });
		_PageCheck.AddFill(_Check);

		context?.Configure(_Using);
		context?.Configure(_Check);
		_Using.CompletionPrefix = _Check.CompletionPrefix = ("SELECT * FROM " + table + " WHERE ");

		Pages = [_PageGeneral, _PageUsing, _PageCheck];

		_Fill(original ?? new PostgreSqlPolicyDefinition(table, _PostgreSqlEditors._GetNewName("policy", usedNames)));

		foreach(Control i in new Control[] { _TextName, _TextComment, _Using, _Check }) { i.TextChanged += _Input_Changed; }
		_ComboCommand.SelectedIndexChanged += _Input_Changed;
		_ComboType.SelectedIndexChanged += _Input_Changed;
		_ListRoles.ItemCheck += _ListRoles_ItemCheck;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new policy of a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(PostgreSqlTableItem table, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _PostgreSqlEditors._GetFolderAsync(table, PostgreSqlKinds.Policy, context.CancellationToken);
		IReadOnlyList<string> names = await _PostgreSqlEditors._GetNamesAsync(folder, context.CancellationToken);
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(table.Catalog, context.CancellationToken);
		bool rowSecurity = await _GetRowSecurityAsync(table, context.CancellationToken);

		using _PolicyEditor editor = new(table.Catalog, table.QualifiedName, roles, rowSecurity, folder, names, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a policy.</summary>
	/// <param name="policy">Policy.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the policy no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlObjectItem policy, CatalogCommandContext context)
	{
		PostgreSqlTableItem table = (_PostgreSqlEditors._GetOwner(policy) ?? throw new InvalidOperationException("The policy has no table."));
		PostgreSqlPolicyDefinition original = (await PostgreSqlPolicyDefinition.LoadAsync(policy.Catalog, table.QualifiedName, policy.Name, context.CancellationToken)
											   ?? throw new InvalidOperationException("postgresql:policy.missing".LookUp("The policy $name no longer exists.", ("name", policy.QualifiedName))));
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(table.Catalog, context.CancellationToken);
		bool rowSecurity = await _GetRowSecurityAsync(table, context.CancellationToken);

		using _PolicyEditor editor = new(table.Catalog, table.QualifiedName, roles, rowSecurity, (policy.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if row level security is enabled for a table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if it is enabled.</returns>
	private static async Task<bool> _GetRowSecurityAsync(PostgreSqlTableItem table, CancellationToken cancellationToken)
	{
		return ((await table.GetPropertiesAsync(cancellationToken)).FirstOrDefault(m => m.Key == "rowsecurity")?.Value is true);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlPolicyDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_TextTable.Text = definition.Table;
			_ComboCommand.SelectedIndex = Math.Max(0, _ComboCommand.Items.IndexOf(definition.Command));
			_ComboType.SelectedIndex = (definition.Permissive ? 0 : 1);
			for(int i = 0; i < _ListRoles.Items.Count; i++)
			{
				_ListRoles.SetItemChecked(i, definition.Roles.Contains((string) _ListRoles.Items[i], StringComparer.Ordinal));
			}
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_Using.Text = (definition.Using ?? string.Empty);
			_Check.Text = (definition.WithCheck ?? string.Empty);

			_LabelNote.Text = ((_Original is null) ? string.Empty
							   : "postgresql:policy.rebuildhint".LookUp("Changing the command or the type, or removing a condition, drops the policy and creates it again."));
		}
		finally { _Filling = false; }
		_UpdateExpressions();
	}


	/// <summary>Enables the expressions the command uses: no USING for INSERT, no WITH CHECK for SELECT and DELETE.</summary>
	private void _UpdateExpressions()
	{
		string command = _Command;
		_Using.ReadOnly = (command == "INSERT");
		_Check.ReadOnly = (command is "SELECT" or "DELETE");
		_Using.Enabled = (!_Using.ReadOnly);
		_Check.Enabled = (!_Check.ReadOnly);
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <returns>Returns the definition.</returns>
	private PostgreSqlPolicyDefinition _GetDefinition()
	{
		PostgreSqlPolicyDefinition rval = (_Original?.Clone() ?? new PostgreSqlPolicyDefinition(_Table, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Command = _Command;
		rval.Permissive = (_ComboType.SelectedIndex != 1);
		rval.Roles.Clear();
		rval.Roles.AddRange(_ListRoles.CheckedItems.Cast<string>());
		rval.Using = ((rval.Command == "INSERT") ? null : _PostgreSqlEditors._NullIfEmpty(_Using.Text.ReplaceLineEndings("\n").Trim()));
		rval.WithCheck = ((rval.Command is "SELECT" or "DELETE") ? null : _PostgreSqlEditors._NullIfEmpty(_Check.Text.ReplaceLineEndings("\n").Trim()));
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		return rval;
	}


	/// <summary>Updates the expressions and raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		_UpdateExpressions();
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected command.</summary>
	private string _Command
	{
		get { return ((_ComboCommand.SelectedItem as string) ?? "ALL"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the command field, for tests.</summary>
	internal ComboBox _CommandBox
	{
		get { return _ComboCommand; }
	}


	/// <summary>Gets the type field, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the roles, for tests.</summary>
	internal CheckedListBox _RolesBox
	{
		get { return _ListRoles; }
	}


	/// <summary>Gets the expression of USING, for tests.</summary>
	internal SqlEditor _UsingBox
	{
		get { return _Using; }
	}


	/// <summary>Gets the expression of WITH CHECK, for tests.</summary>
	internal SqlEditor _WithCheckBox
	{
		get { return _Check; }
	}


	/// <summary>Gets the note about row level security, for tests.</summary>
	internal Label _RowSecurityLabel
	{
		get { return _LabelRowSecurity; }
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
		get { return _GetDefinition().GetError(); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlPolicyDefinition definition = _GetDefinition();
		return ((definition.GetError() is null) ? definition.GetStatements(_Original) : []);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the policy is read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlPolicyDefinition definition = _GetDefinition();
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlPolicyDefinition.LoadAsync(_Catalog, _Table, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition());
		_Loaded = null;
		_Fill(_Original);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, PostgreSqlKinds.Policy, _Original?.Name);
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


	/// <summary>Handles the ItemCheck event of the roles.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The checked items change after the event, so the change is reported afterwards.</remarks>
	private void _ListRoles_ItemCheck(object? sender, ItemCheckEventArgs e)
	{
		if(_Filling) { return; }

		if(_ListRoles.IsHandleCreated) { _ListRoles.BeginInvoke(_OnInputChanged); } else { _OnInputChanged(); }
	}
}
