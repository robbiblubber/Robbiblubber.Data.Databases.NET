namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle materialized views (New › Materialized View… and Properties… of a
///          materialized view).</summary>
/// <remarks><para>The page "General" has the name, the schema, the refresh method and mode, the build mode, query rewrite, the
///          tablespace, the comment, the last refresh and the staleness; the page "Query" has the query.</para>
///          <para>The refresh, query rewrite and the comment are changed with ALTER MATERIALIZED VIEW and COMMENT; changes of the
///          query, the build mode or the tablespace drop the materialized view and create it again. Materialized views cannot be
///          renamed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _MaterializedViewEditor: _DefinitionEditor<OracleMaterializedViewDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema.</summary>
	private readonly string _Schema;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Schema.</summary>
	private readonly TextBox _TextSchema = new() { ReadOnly = true };

	/// <summary>Refresh method.</summary>
	private readonly ComboBox _ComboMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Refresh mode.</summary>
	private readonly ComboBox _ComboMode = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Build immediate" check box.</summary>
	private readonly CheckBox _CheckBuild = new() { AutoSize = true };

	/// <summary>"Query rewrite" check box.</summary>
	private readonly CheckBox _CheckRewrite = new() { AutoSize = true };

	/// <summary>Tablespace.</summary>
	private readonly TextBox _TextTablespace = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = _OracleEditors._CreateComment();

	/// <summary>Last refresh.</summary>
	private readonly TextBox _TextLastRefresh = new() { ReadOnly = true };

	/// <summary>Staleness.</summary>
	private readonly TextBox _TextStaleness = new() { ReadOnly = true };

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the materialized view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the materialized views of the folder; a new one gets another name.</param>
	/// <param name="original">Definition of the existing materialized view, NULL for a new one.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the query editor.</param>
	internal _MaterializedViewEditor(ICatalog catalog, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, OracleMaterializedViewDefinition? original,
									 CatalogCommandContext? context): base(catalog, folder, CatalogKind.MaterializedView, original)
	{
		_Schema = schema;
		_Query = _OracleEditors._CreateSqlEditor(context);
		Title = ((original is null) ? "oracle:mview.title.new".LookUp("New Materialized View")
									: "oracle:mview.title.properties".LookUp("Materialized View Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:editor.schema".LookUp("Schema:"), _TextSchema);
		_ComboMethod.Items.AddRange([OracleMaterializedViewDefinition.FORCE, OracleMaterializedViewDefinition.FAST, OracleMaterializedViewDefinition.COMPLETE,
									 OracleMaterializedViewDefinition.NEVER]);
		general.AddField("oracle:mview.method".LookUp("&Refresh:"), _ComboMethod);
		_ComboMode.Items.AddRange([OracleMaterializedViewDefinition.DEMAND, OracleMaterializedViewDefinition.COMMIT]);
		general.AddField("oracle:mview.mode".LookUp("R&efresh on:"), _ComboMode);
		_CheckBuild.Text = "oracle:mview.build".LookUp("&Fill with data when created (BUILD IMMEDIATE)");
		general.AddField(string.Empty, _CheckBuild);
		_CheckRewrite.Text = "oracle:mview.rewrite".LookUp("&Use for query rewrite");
		general.AddField(string.Empty, _CheckRewrite);
		general.AddField("oracle:editor.tablespace".LookUp("&Tablespace:"), _TextTablespace);
		general.AddField("oracle:editor.comment".LookUp("C&omment:"), _TextComment);
		if(original is not null)
		{
			general.AddField("oracle:mview.lastrefresh".LookUp("Last refresh:"), _TextLastRefresh);
			general.AddField("oracle:mview.staleness".LookUp("Staleness:"), _TextStaleness);
			_OracleEditors._AddFooter(general, "oracle:mview.rebuildhint".LookUp("Changes of the query, the build mode or the tablespace drop the materialized view and create it again; its indexes and privileges are lost."));
		}

		CatalogEditorPage query = new("oracle:view.page.query".LookUp("Query"));
		query.AddFill(_Query);
		Pages = [general, query];

		_Show(original ?? new OracleMaterializedViewDefinition(schema, _OracleEditors._GetNewName("NEW_MVIEW", usedNames)) { Query = "SELECT * FROM DUAL" });

		_Watch(_TextName, _ComboMethod, _ComboMode, _CheckBuild, _CheckRewrite, _TextTablespace, _TextComment, _Query);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new materialized view.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, CatalogKind.MaterializedView, context.CancellationToken);

		using _MaterializedViewEditor editor = new(schema.Catalog, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a materialized view.</summary>
	/// <param name="view">Materialized view.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the materialized view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleTableItem view, CatalogCommandContext context)
	{
		OracleMaterializedViewDefinition original = (await OracleMaterializedViewDefinition.LoadAsync(view.Catalog, view.Schema.Name, view.Name, context.CancellationToken) ??
													 throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", view.QualifiedName))));

		using _MaterializedViewEditor editor = new(view.Catalog, view.Schema.Name, (view.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the refresh method, for tests.</summary>
	internal ComboBox _MethodBox
	{
		get { return _ComboMethod; }
	}


	/// <summary>Gets the "Query rewrite" check box, for tests.</summary>
	internal CheckBox _RewriteBox
	{
		get { return _CheckRewrite; }
	}


	/// <summary>Gets the query editor, for tests.</summary>
	internal SqlEditor _QueryBox
	{
		get { return _Query; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleMaterializedViewDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_TextSchema.Text = definition.Owner;
		_ComboMethod.SelectedItem = definition.RefreshMethod;
		_ComboMode.SelectedItem = definition.RefreshMode;
		_CheckBuild.Checked = definition.BuildImmediate;
		_CheckRewrite.Checked = definition.QueryRewrite;
		_TextTablespace.Text = ((definition.Tablespace is null) ? string.Empty : _OracleEditors._GetTypedName(definition.Tablespace));
		_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
		_TextLastRefresh.Text = (definition.LastRefresh?.ToString("g", CultureInfo.CurrentCulture) ?? string.Empty);
		_TextStaleness.Text = (definition.Staleness ?? string.Empty);
		_Query.Text = definition.Query.ReplaceLineEndings(Environment.NewLine);

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _TextName.ReadOnly = true; }
	}


	/// <inheritdoc/>
	protected override OracleMaterializedViewDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleMaterializedViewDefinition rval = (_Original?.Clone() ?? new OracleMaterializedViewDefinition(_Schema, string.Empty));
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.RefreshMethod = (Convert.ToString(_ComboMethod.SelectedItem, CultureInfo.InvariantCulture) ?? OracleMaterializedViewDefinition.FORCE);
		rval.RefreshMode = (Convert.ToString(_ComboMode.SelectedItem, CultureInfo.InvariantCulture) ?? OracleMaterializedViewDefinition.DEMAND);
		rval.BuildImmediate = _CheckBuild.Checked;
		rval.QueryRewrite = _CheckRewrite.Checked;
		rval.Tablespace = _OracleEditors._NullIfEmpty(_OracleEditors._GetStoredName(_TextTablespace.Text));
		rval.Comment = _OracleEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.Query = _Query.Text.ReplaceLineEndings("\n").Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleMaterializedViewDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleMaterializedViewDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleMaterializedViewDefinition?> _LoadAsync(OracleMaterializedViewDefinition definition, CancellationToken cancellationToken)
	{
		return OracleMaterializedViewDefinition.LoadAsync(_Catalog, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleMaterializedViewDefinition definition)
	{
		return definition.Name;
	}
}
