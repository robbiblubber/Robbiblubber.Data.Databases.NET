namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MongoDB collections (New › Collection… and Properties… of a collection or time
///          series collection).</summary>
/// <remarks><para>The page "General" has the name, the type (normal, capped, time series, clustered) and the options of the
///          type; the page "Validation" has the validator, the validation level and the validation action; the page "Collation"
///          has the collation.</para>
///          <para>The type, the time and meta field and the collation are fixed when the collection exists. See
///          <see cref="MongoDbCollectionDefinition"/> for the statements.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CollectionEditor: _DefinitionEditor<MongoDbCollectionDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the time series collections, NULL if the database has none yet.</summary>
	private readonly CatalogFolder? _TimeSeriesFolder;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Database.</summary>
	private readonly TextBox _TextDatabase = new() { ReadOnly = true };

	/// <summary>Type.</summary>
	private readonly ComboBox _ComboType;

	/// <summary>Maximum size of a capped collection.</summary>
	private readonly TextBox _TextSize = new();

	/// <summary>Maximum number of documents of a capped collection.</summary>
	private readonly TextBox _TextMax = new();

	/// <summary>Time field.</summary>
	private readonly TextBox _TextTimeField = new();

	/// <summary>Meta field.</summary>
	private readonly TextBox _TextMetaField = new();

	/// <summary>Granularity.</summary>
	private readonly ComboBox _ComboGranularity;

	/// <summary>Expiry in seconds.</summary>
	private readonly TextBox _TextExpire = new();

	/// <summary>Validation level.</summary>
	private readonly ComboBox _ComboLevel;

	/// <summary>Validation action.</summary>
	private readonly ComboBox _ComboAction;

	/// <summary>Validator.</summary>
	private readonly SqlEditor _Validator;

	/// <summary>Collation.</summary>
	private readonly SqlEditor _Collation;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="folder">Folder of the collections, NULL if unknown.</param>
	/// <param name="timeSeriesFolder">Folder of the time series collections, NULL if the database has none yet.</param>
	/// <param name="usedNames">Names of the collections and views of the database; a new collection gets another name.</param>
	/// <param name="original">Definition of the existing collection, NULL for a new collection.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editors of the documents.</param>
	internal _CollectionEditor(ICatalog catalog, string database, CatalogFolder? folder, CatalogFolder? timeSeriesFolder, IEnumerable<string> usedNames,
							   MongoDbCollectionDefinition? original, CatalogCommandContext? context): base(catalog, database, folder, MongoDbKinds.Collection, original)
	{
		_TimeSeriesFolder = timeSeriesFolder;
		_ComboType = _MongoDbEditors._CreateCombo([_TypeText(MongoDbCollectionType.NORMAL), _TypeText(MongoDbCollectionType.CAPPED), _TypeText(MongoDbCollectionType.TIME_SERIES),
												   _TypeText(MongoDbCollectionType.CLUSTERED)]);
		_ComboGranularity = _MongoDbEditors._CreateCombo(["(" + "mongodb:collection.default".LookUp("default") + ")", .. MongoDbCollectionDefinition.Granularities]);
		_ComboLevel = _MongoDbEditors._CreateCombo(MongoDbCollectionDefinition.ValidationLevels);
		_ComboAction = _MongoDbEditors._CreateCombo(MongoDbCollectionDefinition.ValidationActions);
		_Validator = _MongoDbEditors._CreateShellEditor(context);
		_Collation = _MongoDbEditors._CreateShellEditor(context);
		Title = ((original is null) ? "mongodb:collection.title.new".LookUp("New Collection")
									: "mongodb:collection.title.properties".LookUp("Collection Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		general.AddField("mongodb:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("mongodb:editor.database".LookUp("Database:"), _TextDatabase);
		general.AddField("mongodb:collection.type".LookUp("&Type:"), _ComboType);
		general.AddField("mongodb:collection.size".LookUp("Maximum &size (bytes):"), _TextSize);
		general.AddField("mongodb:collection.max".LookUp("Maximum &documents:"), _TextMax);
		_MongoDbEditors._AddHint(general, "mongodb:collection.cappedhint".LookUp("Only for capped collections; empty for no limit of documents."));
		general.AddField("mongodb:collection.timefield".LookUp("T&ime field:"), _TextTimeField);
		general.AddField("mongodb:collection.metafield".LookUp("&Meta field:"), _TextMetaField);
		general.AddField("mongodb:collection.granularity".LookUp("&Granularity:"), _ComboGranularity);
		general.AddField("mongodb:collection.expire".LookUp("&Expire after (seconds):"), _TextExpire);
		_MongoDbEditors._AddHint(general, "mongodb:collection.expirehint".LookUp("For time series and clustered collections: documents are removed after this time; empty for never."));
		_MongoDbEditors._AddFooter(general, original?.ReadOnlyReason ??
											((original is null) ? null : "mongodb:collection.alterhint".LookUp("The type, the time and meta field and the collation cannot be changed. The granularity can only be made coarser.")));

		CatalogEditorPage validation = new("mongodb:collection.page.validation".LookUp("Validation"));
		validation.AddField("mongodb:collection.level".LookUp("&Level:"), _ComboLevel);
		validation.AddField("mongodb:collection.action".LookUp("&Action:"), _ComboAction);
		validation.AddField(string.Empty, new Label { AutoSize = true, Text = "mongodb:collection.validator".LookUp("&Validator (query document or { $jsonSchema: … }, empty for none):") });
		validation.AddFill(_Validator);

		CatalogEditorPage collation = new("mongodb:collection.page.collation".LookUp("Collation"));
		collation.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
													  Text = "mongodb:collection.collationhint".LookUp("Collation document, for example { locale: \"de\", strength: 2 }; empty for the binary comparison. Only for new collections.") });
		collation.AddFill(_Collation);
		Pages = [general, validation, collation];

		_Show(original ?? new MongoDbCollectionDefinition(database, _MongoDbEditors._GetNewName("newCollection", usedNames)));
		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextSize.ReadOnly = _TextMax.ReadOnly = _TextTimeField.ReadOnly = _TextMetaField.ReadOnly = _TextExpire.ReadOnly = true;
			_Validator.ReadOnly = _Collation.ReadOnly = true;
			_ComboType.Enabled = _ComboGranularity.Enabled = _ComboLevel.Enabled = _ComboAction.Enabled = false;
		}
		else if(original is not null)
		{
			_ComboType.Enabled = false;
			_TextTimeField.ReadOnly = _TextMetaField.ReadOnly = _Collation.ReadOnly = true;
		}
		_UpdateFields();

		_ComboType.SelectedIndexChanged += (s, e) => _UpdateFields();
		_Watch(_TextName, _ComboType, _TextSize, _TextMax, _TextTimeField, _TextMetaField, _ComboGranularity, _TextExpire, _ComboLevel, _ComboAction, _Validator, _Collation);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a type.</summary>
	/// <param name="type">Type.</param>
	/// <returns>Returns the text.</returns>
	private static string _TypeText(MongoDbCollectionType type)
	{
		return type switch
		{
			MongoDbCollectionType.CAPPED => "mongodb:collection.type.capped".LookUp("Capped"),
			MongoDbCollectionType.TIME_SERIES => "mongodb:collection.type.timeseries".LookUp("Time series"),
			MongoDbCollectionType.CLUSTERED => "mongodb:collection.type.clustered".LookUp("Clustered (stored in the order of _id)"),
			_ => "mongodb:collection.type.normal".LookUp("Normal")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new collection.</summary>
	/// <param name="database">Database.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		CatalogFolder? folder = await _MongoDbEditors._GetFolderAsync(database, MongoDbKinds.Collection, context.CancellationToken);
		CatalogFolder? ts = await _MongoDbEditors._GetFolderAsync(database, MongoDbKinds.TimeSeries, context.CancellationToken);
		List<string> used = [.. await _MongoDbEditors._GetNamesAsync(folder, context.CancellationToken), .. await _MongoDbEditors._GetNamesAsync(ts, context.CancellationToken),
							 .. await _MongoDbEditors._GetNamesAsync(await _MongoDbEditors._GetFolderAsync(database, MongoDbKinds.View, context.CancellationToken), context.CancellationToken)];

		using _CollectionEditor editor = new(database.Catalog, database.Name, folder, ts, used, null, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a collection.</summary>
	/// <param name="collection">Collection.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the collection no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MongoDbCollectionItem collection, CatalogCommandContext context)
	{
		MongoDbCollectionDefinition original = (await MongoDbCollectionDefinition.LoadAsync(collection.Catalog, collection.Database, collection.Name, context.CancellationToken) ??
												throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", collection.QualifiedName))));
		CatalogFolder? folder = (collection.Parent as CatalogFolder);

		using _CollectionEditor editor = new(collection.Catalog, collection.Database, folder, folder, [], original, context);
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


	/// <summary>Gets the type, for tests.</summary>
	internal ComboBox _TypeBox
	{
		get { return _ComboType; }
	}


	/// <summary>Gets the validator, for tests.</summary>
	internal SqlEditor _ValidatorBox
	{
		get { return _Validator; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type that is chosen.</summary>
	private MongoDbCollectionType _Type
	{
		get { return (MongoDbCollectionType) Math.Max(0, _ComboType.SelectedIndex); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the fields of the type that is chosen.</summary>
	private void _UpdateFields()
	{
		MongoDbCollectionType type = _Type;
		bool editable = (!IsReadOnly);
		_TextSize.Enabled = _TextMax.Enabled = (type == MongoDbCollectionType.CAPPED);
		_TextTimeField.Enabled = _TextMetaField.Enabled = _ComboGranularity.Enabled = ((type == MongoDbCollectionType.TIME_SERIES) && editable);
		_TextExpire.Enabled = (type is MongoDbCollectionType.TIME_SERIES or MongoDbCollectionType.CLUSTERED);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(MongoDbCollectionDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextDatabase.Text = definition.Database;
		_ComboType.SelectedIndex = (int) definition.Type;
		_TextSize.Text = _MongoDbEditors._Format(definition.CappedSize);
		_TextMax.Text = _MongoDbEditors._Format(definition.CappedMax);
		_TextTimeField.Text = (definition.TimeField ?? string.Empty);
		_TextMetaField.Text = (definition.MetaField ?? string.Empty);
		_ComboGranularity.SelectedIndex = ((definition.Granularity is null) ? 0 : (MongoDbCollectionDefinition.Granularities.ToList().IndexOf(definition.Granularity) + 1));
		_TextExpire.Text = _MongoDbEditors._Format(definition.ExpireAfterSeconds);
		_ComboLevel.SelectedIndex = Math.Max(0, MongoDbCollectionDefinition.ValidationLevels.ToList().IndexOf(definition.ValidationLevel ?? "strict"));
		_ComboAction.SelectedIndex = Math.Max(0, MongoDbCollectionDefinition.ValidationActions.ToList().IndexOf(definition.ValidationAction ?? "error"));
		_Validator.Text = (definition.Validator ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
		_Collation.Text = (definition.Collation ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
	}


	/// <inheritdoc/>
	protected override MongoDbCollectionDefinition _GetDefinition(out string? error)
	{
		MongoDbCollectionDefinition rval = (_Original?.Clone() ?? new MongoDbCollectionDefinition(_Database, string.Empty));
		MongoDbCollectionType type = _Type;
		rval.Name = _TextName.Text.Trim();
		rval.Type = type;

		string? sizeError = _MongoDbEditors._Parse(_TextSize, "mongodb:collection.size".LookUp("Maximum &size (bytes):"), out long? size);
		string? maxError = _MongoDbEditors._Parse(_TextMax, "mongodb:collection.max".LookUp("Maximum &documents:"), out long? max);
		string? expireError = _MongoDbEditors._Parse(_TextExpire, "mongodb:collection.expire".LookUp("&Expire after (seconds):"), out long? expire);
		error = ((type == MongoDbCollectionType.CAPPED) ? (sizeError ?? maxError) : null) ?? ((type is MongoDbCollectionType.TIME_SERIES or MongoDbCollectionType.CLUSTERED) ? expireError : null);

		rval.CappedSize = ((type == MongoDbCollectionType.CAPPED) ? size : null);
		rval.CappedMax = ((type == MongoDbCollectionType.CAPPED) ? max : null);
		rval.TimeField = ((type == MongoDbCollectionType.TIME_SERIES) ? _MongoDbEditors._NullIfEmpty(_TextTimeField.Text) : null);
		rval.MetaField = ((type == MongoDbCollectionType.TIME_SERIES) ? _MongoDbEditors._NullIfEmpty(_TextMetaField.Text) : null);
		rval.Granularity = (((type == MongoDbCollectionType.TIME_SERIES) && (_ComboGranularity.SelectedIndex > 0)) ? MongoDbCollectionDefinition.Granularities[_ComboGranularity.SelectedIndex - 1] : null);
		rval.ExpireAfterSeconds = ((type is MongoDbCollectionType.TIME_SERIES or MongoDbCollectionType.CLUSTERED) ? expire : null);

		string level = MongoDbCollectionDefinition.ValidationLevels[Math.Max(0, _ComboLevel.SelectedIndex)];
		string action = MongoDbCollectionDefinition.ValidationActions[Math.Max(0, _ComboAction.SelectedIndex)];
		rval.ValidationLevel = (((level == "strict") && (_Original?.ValidationLevel is null)) ? null : level);
		rval.ValidationAction = (((action == "error") && (_Original?.ValidationAction is null)) ? null : action);
		rval.Validator = _MongoDbEditors._NullIfEmpty(_Validator.Text.ReplaceLineEndings("\n"));
		rval.Collation = _MongoDbEditors._NullIfEmpty(_Collation.Text.ReplaceLineEndings("\n"));
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(MongoDbCollectionDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(MongoDbCollectionDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<MongoDbCollectionDefinition?> _LoadAsync(MongoDbCollectionDefinition definition, CancellationToken cancellationToken)
	{
		return MongoDbCollectionDefinition.LoadAsync(_Catalog, definition.Database, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(MongoDbCollectionDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(MongoDbCollectionDefinition definition)
	{
		return definition.ReadOnlyReason;
	}


	/// <inheritdoc/>
	/// <remarks>A time series collection is selected in the folder of the time series collections, or, if the database had none,
	///          below the database.</remarks>
	public override CatalogCommandResult GetResult()
	{
		if((_Original is null) || (_Original.Type != MongoDbCollectionType.TIME_SERIES)) { return base.GetResult(); }
		return new(true, (_TimeSeriesFolder ?? _Parent?.Parent ?? _Parent), MongoDbKinds.TimeSeries, _Original.Name);
	}
}
