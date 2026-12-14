namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the source editor of Oracle functions, procedures, packages and types (New › Function…,
///          Procedure…, Package… and Type…, and Properties… of these objects).</summary>
/// <remarks><para>The page "Source" (for packages and types "Specification") has the CREATE OR REPLACE statement; packages and
///          types have a page "Body" with the statement of the body, empty for none.</para>
///          <para>Oracle stores units with compilation errors; the errors are shown, the unit is then read again and the next
///          change starts from it. Wrapped units are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SourceEditor: _DefinitionEditor<OracleSourceDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</summary>
	private readonly string _ObjectType;

	/// <summary>Schema.</summary>
	private readonly string _Schema;

	/// <summary>Name of a new unit.</summary>
	private readonly string _NewName;

	/// <summary>Statement of the unit or the specification.</summary>
	private readonly SqlEditor _Source;

	/// <summary>Statement of the body, NULL for functions and procedures.</summary>
	private readonly SqlEditor? _Body = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="objectType">Object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="folder">Folder that holds the unit, NULL if unknown.</param>
	/// <param name="usedNames">Names of the units of the folder; a new unit gets another name.</param>
	/// <param name="original">Definition of the existing unit, NULL for a new unit.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editors.</param>
	internal _SourceEditor(ICatalog catalog, string objectType, string schema, CatalogFolder? folder, IEnumerable<string> usedNames, OracleSourceDefinition? original,
						   CatalogCommandContext? context): base(catalog, folder, _GetKind(objectType), original)
	{
		_ObjectType = objectType;
		_Schema = schema;
		_NewName = _OracleEditors._GetNewName("NEW_" + objectType, usedNames);
		_Source = _OracleEditors._CreateSqlEditor(context);

		string type = objectType switch
		{
			"FUNCTION" => "oracle:source.type.function".LookUp("Function"),
			"PROCEDURE" => "oracle:source.type.procedure".LookUp("Procedure"),
			"PACKAGE" => "oracle:source.type.package".LookUp("Package"),
			_ => "oracle:source.type.type".LookUp("Type")
		};
		Title = ((original is null) ? "oracle:source.title.new".LookUp("New $type", ("type", type))
									: "oracle:source.title.properties".LookUp("$type Properties: $name", ("type", type), ("name", original.Name)));

		bool body = (objectType is "PACKAGE" or "TYPE");
		CatalogEditorPage source = new(body ? "oracle:source.page.specification".LookUp("Specification") : "oracle:source.page.source".LookUp("Source"));
		source.AddFill(_Source);
		_OracleEditors._AddFooter(source, original?.ReadOnlyReason);
		Pages = [source];
		if(body)
		{
			_Body = _OracleEditors._CreateSqlEditor(context);
			CatalogEditorPage page = new("oracle:source.page.body".LookUp("Body"));
			page.AddFill(_Body);
			_OracleEditors._AddFooter(page, "oracle:source.bodyhint".LookUp("Leave the body empty for none; an empty body drops the body."));
			Pages = [source, page];
		}

		_Show(original ?? new OracleSourceDefinition(objectType, schema, _NewName));
		if(IsReadOnly) { _Source.ReadOnly = true; if(_Body is not null) { _Body.ReadOnly = true; } }

		_Watch(_Source);
		if(_Body is not null) { _Watch(_Body); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new unit.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="objectType">Object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(OracleSchemaItem schema, string objectType, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _OracleEditors._GetFolderAsync(context.Item, _GetKind(objectType), context.CancellationToken);

		using _SourceEditor editor = new(schema.Catalog, objectType, schema.Name, folder, await _OracleEditors._GetNamesAsync(folder, context.CancellationToken), null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a unit.</summary>
	/// <param name="item">Function, procedure, package or type.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the unit no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(OracleObjectItem item, CatalogCommandContext context)
	{
		OracleSourceDefinition original = (await OracleSourceDefinition.LoadAsync(item.Catalog, item.ObjectType, item.Owner, item.Name, context.CancellationToken) ??
										   throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", item.QualifiedName))));

		using _SourceEditor editor = new(item.Catalog, item.ObjectType, item.Owner, (item.Parent as CatalogFolder), [], original, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Gets if an item is a unit that the editor shows: a function, procedure, package or type of a schema, not a
	///          function of a package.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE if the item can be shown, otherwise returns FALSE.</returns>
	internal static bool _IsUnit(ICatalogItem item)
	{
		return ((item is OracleObjectItem { ObjectType: "FUNCTION" or "PROCEDURE" or "PACKAGE" or "TYPE" } unit) && (unit.Parent is CatalogFolder) &&
				_OracleEditors._IsUserObject(unit, unit.Kind));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of an object type.</summary>
	/// <param name="objectType">Object type.</param>
	/// <returns>Returns the kind.</returns>
	private static CatalogKind _GetKind(string objectType)
	{
		return objectType switch
		{
			"FUNCTION" => CatalogKind.Function,
			"PROCEDURE" => CatalogKind.Procedure,
			"PACKAGE" => CatalogKind.Package,
			_ => CatalogKind.UserDefinedType
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the editor of the source, for tests.</summary>
	internal SqlEditor _SourceBox
	{
		get { return _Source; }
	}


	/// <summary>Gets the editor of the body, NULL for functions and procedures; for tests.</summary>
	internal SqlEditor? _BodyBox
	{
		get { return _Body; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleSourceDefinition definition)
	{
		_Source.Text = definition.Source.ReplaceLineEndings(Environment.NewLine);
		if(_Body is not null) { _Body.Text = (definition.Body?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty); }
	}


	/// <inheritdoc/>
	protected override OracleSourceDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleSourceDefinition rval = (_Original?.Clone() ?? new OracleSourceDefinition(_ObjectType, _Schema, _NewName));
		rval.Source = _Source.Text.ReplaceLineEndings("\n").Trim();
		rval.Body = ((_Body is null) ? null : _OracleEditors._NullIfEmpty(_Body.Text.ReplaceLineEndings("\n").Trim()));

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleSourceDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleSourceDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleSourceDefinition?> _LoadAsync(OracleSourceDefinition definition, CancellationToken cancellationToken)
	{
		return OracleSourceDefinition.LoadAsync(_Catalog, definition.ObjectType, definition.Owner, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleSourceDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleSourceDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
