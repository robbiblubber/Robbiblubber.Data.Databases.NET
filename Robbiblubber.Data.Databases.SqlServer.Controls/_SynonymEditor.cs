namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server synonyms (New › Synonym… and Properties… of a synonym).</summary>
/// <remarks><para>One page with the name, the schema and the four parts of the target: linked server, database, schema and
///          object.</para>
///          <para>SQL Server cannot change a synonym: a changed synonym is dropped and created again, a renamed one is created
///          under the new name before the old one is dropped.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SynonymEditor: _DefinitionEditor<SqlServerSynonymDefinition>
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

	/// <summary>Linked server of the target.</summary>
	private readonly TextBox _TextServer = new();

	/// <summary>Database of the target.</summary>
	private readonly TextBox _TextDatabase = new();

	/// <summary>Schema of the target.</summary>
	private readonly SqlTextField _TextTargetSchema;

	/// <summary>Name of the target.</summary>
	private readonly SqlTextField _TextTarget;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the synonym, NULL if unknown.</param>
	/// <param name="usedNames">Names of the synonyms of the folder; a new synonym gets another name.</param>
	/// <param name="original">Definition of the existing synonym, NULL for a new synonym.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the auto completion of the target.</param>
	internal _SynonymEditor(ICatalog catalog, string? database, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, SqlServerSynonymDefinition? original,
							CatalogCommandContext? context = null): base(catalog, database, folder, CatalogKind.Synonym, original)
	{
		_Schema = schema;
		_TextTargetSchema = _SqlServerEditors._CreateSqlField(context, () => SqlCompletionPrefix.TABLE);
		_TextTarget = _SqlServerEditors._CreateSqlField(context, () => (SqlCompletionPrefix.TABLE + ((_TextTargetSchema.Text.Trim().Length == 0) ? string.Empty : (_TextTargetSchema.Text.Trim() + "."))));
		Title = ((original is null) ? "sqlserver:synonym.title.new".LookUp("New Synonym")
									: "sqlserver:synonym.title.properties".LookUp("Synonym Properties: $name", ("name", original.Name)));

		CatalogEditorPage page = new("sqlserver:editor.page.general".LookUp("General"));
		page.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		page.AddField("sqlserver:editor.schema".LookUp("Schema:"), _TextSchema);
		page.AddField("sqlserver:synonym.server".LookUp("Linked &server:"), _TextServer);
		page.AddField("sqlserver:synonym.database".LookUp("Target &database:"), _TextDatabase);
		page.AddField("sqlserver:synonym.targetschema".LookUp("&Target schema:"), _TextTargetSchema);
		page.AddField("sqlserver:synonym.target".LookUp("Target &object:"), _TextTarget);
		_SqlServerEditors._AddHint(page, "sqlserver:synonym.hint".LookUp("Names are written without brackets. An empty server stands for this server, an empty database for the database of the synonym, an empty schema for the default schema."));
		if(original is not null)
		{
			_SqlServerEditors._AddFooter(page, "sqlserver:synonym.recreatehint".LookUp("A changed synonym is dropped and created again; privileges on it are lost."));
		}
		Pages = [page];

		_Show(original ?? new SqlServerSynonymDefinition(database, schema, _SqlServerEditors._GetNewName("NewSynonym", usedNames)));
		_Watch(_TextName, _TextServer, _TextDatabase, _TextTargetSchema, _TextTarget);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new synonym.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerSchemaItem schema, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _SqlServerEditors._GetFolderAsync(context.Item, CatalogKind.Synonym, context.CancellationToken);

		using _SynonymEditor editor = new(schema.Catalog, _SqlServerEditors._Database(schema.Database), schema.Name, folder,
										  await _SqlServerEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a synonym.</summary>
	/// <param name="synonym">Synonym.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the synonym no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerSynonymItem synonym, CatalogCommandContext context)
	{
		string? database = _SqlServerEditors._Database(synonym.Database);
		SqlServerSynonymDefinition original = (await SqlServerSynonymDefinition.LoadAsync(synonym.Catalog, database, synonym.Schema.Name, synonym.Name, context.CancellationToken) ??
											   throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", synonym.QualifiedName))));

		using _SynonymEditor editor = new(synonym.Catalog, database, synonym.Schema.Name, (synonym.Parent as CatalogFolder), [], original, context);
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


	/// <summary>Gets the target database field, for tests.</summary>
	internal TextBox _DatabaseBox
	{
		get { return _TextDatabase; }
	}


	/// <summary>Gets the target schema field, for tests.</summary>
	internal SqlTextField _TargetSchemaBox
	{
		get { return _TextTargetSchema; }
	}


	/// <summary>Gets the target object field, for tests.</summary>
	internal SqlTextField _TargetBox
	{
		get { return _TextTarget; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerSynonymDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextSchema.Text = definition.Schema;
		_TextServer.Text = (definition.TargetServer ?? string.Empty);
		_TextDatabase.Text = (definition.TargetDatabase ?? string.Empty);
		_TextTargetSchema.Text = (definition.TargetSchema ?? string.Empty);
		_TextTarget.Text = definition.TargetObject;
	}


	/// <inheritdoc/>
	protected override SqlServerSynonymDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerSynonymDefinition rval = (_Original?.Clone() ?? new SqlServerSynonymDefinition(_Database, _Schema, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.TargetServer = _SqlServerEditors._NullIfEmpty(_TextServer.Text.Trim());
		rval.TargetDatabase = _SqlServerEditors._NullIfEmpty(_TextDatabase.Text.Trim());
		rval.TargetSchema = _SqlServerEditors._NullIfEmpty(_TextTargetSchema.Text.Trim());
		rval.TargetObject = _TextTarget.Text.Trim();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerSynonymDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerSynonymDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerSynonymDefinition?> _LoadAsync(SqlServerSynonymDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerSynonymDefinition.LoadAsync(_Catalog, definition.Database, definition.Schema, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerSynonymDefinition definition)
	{
		return definition.Name;
	}
}
