namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server views (New › View… and Properties… of a view).</summary>
/// <remarks><para>The page "General" has the name, the schema, the column names, SCHEMABINDING, VIEW_METADATA and WITH CHECK
///          OPTION; the page "Query" has the query.</para>
///          <para>Changes are written with CREATE OR ALTER VIEW, so privileges and triggers stay. A renamed view is created
///          under the new name and the old one is dropped. Encrypted views and views of SQL Server are shown
///          read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ViewEditor: _DefinitionEditor<SqlServerViewDefinition>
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

	/// <summary>Column names.</summary>
	private readonly TextBox _TextColumns = new();

	/// <summary>"Schema binding" check box.</summary>
	private readonly CheckBox _CheckSchemaBinding = new() { AutoSize = true };

	/// <summary>"View metadata" check box.</summary>
	private readonly CheckBox _CheckMetadata = new() { AutoSize = true };

	/// <summary>"Check option" check box.</summary>
	private readonly CheckBox _CheckOption = new() { AutoSize = true };

	/// <summary>Query.</summary>
	private readonly SqlEditor _Query;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the view, NULL if unknown.</param>
	/// <param name="usedNames">Names of the views of the folder; a new view gets another name.</param>
	/// <param name="original">Definition of the existing view, NULL for a new view.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the query editor.</param>
	internal _ViewEditor(ICatalog catalog, string? database, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, SqlServerViewDefinition? original,
						 CatalogCommandContext? context): base(catalog, database, folder, CatalogKind.View, original)
	{
		_Schema = schema;
		_Query = _SqlServerEditors._CreateSqlEditor(context);
		Title = ((original is null) ? "sqlserver:view.title.new".LookUp("New View")
									: "sqlserver:view.title.properties".LookUp("View Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("sqlserver:editor.page.general".LookUp("General"));
		general.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		general.AddField("sqlserver:view.columns".LookUp("&Column names:"), _TextColumns);
		_SqlServerEditors._AddHint(general, "sqlserver:view.columnshint".LookUp("Names separated by commas, as in SQL; empty to use the names of the query."));
		_CheckSchemaBinding.Text = "sqlserver:view.schemabinding".LookUp("&Bind to the schema of the tables (SCHEMABINDING)");
		general.AddField(string.Empty, _CheckSchemaBinding);
		_CheckMetadata.Text = "sqlserver:view.metadata".LookUp("Clients get the &metadata of the view (VIEW_METADATA)");
		general.AddField(string.Empty, _CheckMetadata);
		_CheckOption.Text = "sqlserver:view.checkoption".LookUp("Chec&k inserted and updated rows (WITH CHECK OPTION)");
		general.AddField(string.Empty, _CheckOption);
		_SqlServerEditors._AddFooter(general, original?.ReadOnlyReason ??
											  ((original is null) ? null : "sqlserver:view.alterhint".LookUp("Changes are written with CREATE OR ALTER, so privileges and triggers stay. A renamed view is created again under the new name.")));

		CatalogEditorPage query = new("sqlserver:view.page.query".LookUp("Query"));
		query.AddFill(_Query);
		Pages = [general, query];

		_Show(original ?? new SqlServerViewDefinition(database, schema, _SqlServerEditors._GetNewName("NewView", usedNames)) { Query = "SELECT 1 AS [Value]" });
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextColumns.ReadOnly = _Query.ReadOnly = true;
			_CheckSchemaBinding.Enabled = _CheckMetadata.Enabled = _CheckOption.Enabled = false;
		}

		_Watch(_TextName, _TextColumns, _CheckSchemaBinding, _CheckMetadata, _CheckOption, _Query);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new view.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.View, context.CancellationToken);

		using _ViewEditor editor = new(schema.Catalog, _SqlServerEditors._Database(schema.Database), schema.Name, folder,
									   await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a view.</summary>
	/// <param name="view">View.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the view no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerTableItem view, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(view.Database);
		SqlServerViewDefinition original = (await SqlServerViewDefinition.LoadAsync(view.Catalog, database, view.Schema.Name, view.Name, context.CancellationToken) ??
											throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", view.QualifiedName))));

		using _ViewEditor editor = new(view.Catalog, database, view.Schema.Name, (view.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the column names field, for tests.</summary>
	internal TextBox _ColumnsBox
	{
		get { return _TextColumns; }
	}


	/// <summary>Gets the "Check option" check box, for tests.</summary>
	internal CheckBox _CheckOptionBox
	{
		get { return _CheckOption; }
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
	protected override void _Fill(SqlServerViewDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_TextColumns.Text = (definition.Columns ?? string.Empty);
		_CheckSchemaBinding.Checked = definition.SchemaBinding;
		_CheckMetadata.Checked = definition.ViewMetadata;
		_CheckOption.Checked = definition.CheckOption;
		_Query.Text = definition.Query.ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override SqlServerViewDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerViewDefinition rval = (_Original?.Clone() ?? new SqlServerViewDefinition(_Database, _Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Columns = _SqlServerEditors._NullIfEmpty(_TextColumns.Text.Trim());
		rval.SchemaBinding = _CheckSchemaBinding.Checked;
		rval.ViewMetadata = _CheckMetadata.Checked;
		rval.CheckOption = _CheckOption.Checked;
		rval.Query = _Query.Text.ReplaceLineEndings("\n").Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerViewDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerViewDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerViewDefinition?> _LoadAsync(SqlServerViewDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerViewDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerViewDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerViewDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
