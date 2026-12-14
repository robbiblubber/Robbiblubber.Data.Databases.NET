namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of SQL Server schemas (New › Schema… of a database and Properties… of a
///          schema).</summary>
/// <remarks><para>One page with the name, the database and the owner.</para>
///          <para>SQL Server cannot rename schemas: the name of an existing schema is read-only. The owner is changed with
///          <c>ALTER AUTHORIZATION</c>. The schemas of SQL Server, such as <c>dbo</c>, <c>sys</c> and the schemas of the fixed
///          database roles, are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SchemaEditor: _DefinitionEditor<SqlServerSchemaDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Principals that can own the schema.</summary>
	private readonly IReadOnlyList<string> _Principals;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database item.</param>
	/// <param name="usedNames">Names of the schemas of the database; a new schema gets another name.</param>
	/// <param name="original">Definition of the existing schema; for a new schema a definition without name that holds the
	///                        principals.</param>
	/// <param name="isNew">Determines if the schema is new.</param>
	internal _SchemaEditor(ICatalog catalog, SqlServerDatabaseItem database, IEnumerable<string> usedNames, SqlServerSchemaDefinition original, bool isNew):
						   base(catalog, _SqlServerEditors._Database(database), database, CatalogKind.Schema, (isNew ? null : original))
	{
		_Principals = original.Principals;
		Title = (isNew ? "sqlserver:schema.title.new".LookUp("New Schema")
					   : "sqlserver:schema.title.properties".LookUp("Schema Properties: $name", ("name", original.Name)));

		CatalogEditorPage page = new("sqlserver:editor.page.general".LookUp("General"));
		page.AddField("sqlserver:editor.name".LookUp("&Name:"), _TextName);
		page.AddField("sqlserver:editor.database".LookUp("Database:"), _TextDatabase);
		_ComboOwner.Items.AddRange(_Principals.ToArray<object>());
		page.AddField("sqlserver:schema.owner".LookUp("&Owner:"), _ComboOwner);
		if(isNew) { _SqlServerEditors._AddHint(page, "sqlserver:schema.ownerhint".LookUp("Empty for the user of the connection.")); }
		_SqlServerEditors._AddFooter(page, isNew ? null : (original.ReadOnlyReason ?? "sqlserver:schema.renamehint".LookUp("SQL Server cannot rename schemas.")));
		Pages = [page];

		_TextDatabase.Text = database.Name;
		if(isNew)
		{
			SqlServerSchemaDefinition definition = original.Clone();
			definition.Name = _SqlServerEditors._GetNewName("NewSchema", usedNames);
			_Show(definition);
		}
		else
		{
			_Show(original);
			_TextName.ReadOnly = true;
			if(IsReadOnly) { _ComboOwner.Enabled = false; }
		}

		_Watch(_TextName, _ComboOwner);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new schema.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(SqlServerDatabaseItem database, CatalogCommandContext context)
	{
		SqlServerSchemaDefinition principals = (await SqlServerSchemaDefinition.LoadAsync(database.Catalog, _SqlServerEditors._Database(database), null, context.CancellationToken))!;
		IEnumerable<string> used = (await database.GetChildrenAsync(context.CancellationToken)).OfType<SqlServerSchemaItem>().Select(m => m.Name);

		using _SchemaEditor editor = new(database.Catalog, database, used, principals, true);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the schema no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(SqlServerSchemaItem schema, CatalogCommandContext context)
	{
		SqlServerSchemaDefinition original = (await SqlServerSchemaDefinition.LoadAsync(schema.Catalog, _SqlServerEditors._Database(schema.Database), schema.Name, context.CancellationToken) ??
											  throw new InvalidOperationException("sqlserver:editor.missing".LookUp("The object $name no longer exists.", ("name", schema.QualifiedName))));

		using _SchemaEditor editor = new(schema.Catalog, schema.Database, [], original, false);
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


	/// <summary>Gets the owner field, for tests.</summary>
	internal ComboBox _OwnerBox
	{
		get { return _ComboOwner; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(SqlServerSchemaDefinition definition)
	{
		_TextName.Text = definition.Name;
		if((definition.Owner is string owner) && (!_ComboOwner.Items.Contains(owner))) { _ComboOwner.Items.Add(owner); }
		_ComboOwner.Text = (definition.Owner ?? string.Empty);
	}


	/// <inheritdoc/>
	protected override SqlServerSchemaDefinition _GetDefinition(out string? error)
	{
		error = null;
		SqlServerSchemaDefinition rval = (_Original?.Clone() ?? new SqlServerSchemaDefinition(_Database, string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = _SqlServerEditors._NullIfEmpty(_ComboOwner.Text.Trim());

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(SqlServerSchemaDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(SqlServerSchemaDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<SqlServerSchemaDefinition?> _LoadAsync(SqlServerSchemaDefinition definition, CancellationToken cancellationToken)
	{
		return SqlServerSchemaDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(SqlServerSchemaDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(SqlServerSchemaDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
