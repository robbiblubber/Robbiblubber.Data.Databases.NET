namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of MongoDB indexes (New › Index… of collections, and Properties… of an
///          index).</summary>
/// <remarks><para>The page "General" has the name, the collection, unique, sparse, hidden and the expiry (TTL); the page "Keys"
///          has the fields with their types; the pages "Partial Filter" and "Collation" have these documents.</para>
///          <para>Only hidden and the expiry are changed in place; other changes drop the index and create it again. See
///          <see cref="MongoDbIndexDefinition"/>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _IndexEditor: _DefinitionEditor<MongoDbIndexDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column of the fields.</summary>
	private const int _COL_FIELD = 0;

	/// <summary>Column of the types.</summary>
	private const int _COL_TYPE = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition that a new index starts from: it holds the fields of the collection.</summary>
	private readonly MongoDbIndexDefinition _Template;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Collection.</summary>
	private readonly TextBox _TextCollection = new() { ReadOnly = true };

	/// <summary>"Unique" check box.</summary>
	private readonly CheckBox _CheckUnique = new() { AutoSize = true };

	/// <summary>"Sparse" check box.</summary>
	private readonly CheckBox _CheckSparse = new() { AutoSize = true };

	/// <summary>"Hidden" check box.</summary>
	private readonly CheckBox _CheckHidden = new() { AutoSize = true };

	/// <summary>Expiry in seconds.</summary>
	private readonly TextBox _TextExpire = new();

	/// <summary>Grid of the keys.</summary>
	private readonly DataGridView _Grid = _MongoDbEditors._CreateGrid();

	/// <summary>Buttons of the keys: add, remove, up, down.</summary>
	private readonly Button[] _Buttons;

	/// <summary>Partial filter.</summary>
	private readonly SqlEditor _Filter;

	/// <summary>Collation.</summary>
	private readonly SqlEditor _Collation;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="folder">Folder that holds the index, NULL if unknown.</param>
	/// <param name="usedNames">Names of the indexes of the collection; a new index gets another name.</param>
	/// <param name="original">Definition of the existing index; for a new index a definition without name that holds the
	///                        fields of the collection.</param>
	/// <param name="isNew">Determines if the index is new.</param>
	/// <param name="context">Context of the command, NULL for none; it configures the editors of the documents.</param>
	internal _IndexEditor(ICatalog catalog, CatalogFolder? folder, IEnumerable<string> usedNames, MongoDbIndexDefinition original, bool isNew,
						  CatalogCommandContext? context = null): base(catalog, original.Database, folder, CatalogKind.Index, (isNew ? null : original))
	{
		_Template = original;
		_Filter = _MongoDbEditors._CreateShellEditor(context);
		_Collation = _MongoDbEditors._CreateShellEditor(context);
		Title = (isNew ? "mongodb:index.title.new".LookUp("New Index")
					   : "mongodb:index.title.properties".LookUp("Index Properties: $name", ("name", original.Name)));

		CatalogEditorPage general = new("mongodb:editor.page.general".LookUp("General"));
		general.AddField("mongodb:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("mongodb:index.collection".LookUp("Collection:"), _TextCollection);
		_CheckUnique.Text = "mongodb:index.unique".LookUp("&Unique");
		general.AddField(string.Empty, _CheckUnique);
		_CheckSparse.Text = "mongodb:index.sparse".LookUp("&Sparse (only documents that have the fields)");
		general.AddField(string.Empty, _CheckSparse);
		_CheckHidden.Text = "mongodb:index.hidden".LookUp("&Hidden (the query planner does not use it)");
		general.AddField(string.Empty, _CheckHidden);
		general.AddField("mongodb:index.expire".LookUp("&Expire after (seconds):"), _TextExpire);
		_MongoDbEditors._AddHint(general, "mongodb:index.expirehint".LookUp("TTL index: documents are removed this long after the date in the field; one field only, empty for never."));
		if(original.OtherOptions.ElementCount > 0)
		{
			_MongoDbEditors._AddHint(general, "mongodb:index.other".LookUp("Further options, kept as they are: $options", ("options", MongoDbLanguage.Instance.FormatLiteral(original.OtherOptions))));
		}
		if(!isNew)
		{
			_MongoDbEditors._AddFooter(general, original.ReadOnlyReason ??
												"mongodb:index.rebuildhint".LookUp("Hidden and the expiry are changed in place. Other changes drop the index and create it again; while it is built, queries cannot use it."));
		}

		CatalogEditorPage keys = new("mongodb:index.page.keys".LookUp("Keys"));
		_Grid.Columns.Add(_MongoDbEditors._ComboColumn("mongodb:index.column.field".LookUp("Field"), 75F, original.CollectionFields));
		_Grid.Columns.Add(_MongoDbEditors._ComboColumn("mongodb:index.column.type".LookUp("Type"), 25F, MongoDbIndexDefinition.KeyTypes));
		_Buttons = [_MongoDbEditors._CreateButton("mongodb:editor.add".LookUp("&Add")), _MongoDbEditors._CreateButton("mongodb:editor.remove".LookUp("&Remove")),
					_MongoDbEditors._CreateButton("mongodb:editor.up".LookUp("&Up")), _MongoDbEditors._CreateButton("mongodb:editor.down".LookUp("&Down"))];
		keys.AddFill(_MongoDbEditors._CreateGridPanel(_Grid, _Buttons));
		_MongoDbEditors._AddHint(keys, "mongodb:index.keyshint".LookUp("Type 1 ascending, -1 descending, or text, 2dsphere, 2d, hashed. A field $** or path.$** makes a wildcard index. Fields not in the list can be typed."));

		CatalogEditorPage filter = new("mongodb:index.page.filter".LookUp("Partial Filter"));
		filter.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
												  Text = "mongodb:index.filterhint".LookUp("Query document, for example { age: { $gt: 18 } }: the index only holds the documents that match; empty for all documents.") });
		filter.AddFill(_Filter);

		CatalogEditorPage collation = new("mongodb:index.page.collation".LookUp("Collation"));
		collation.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
													  Text = "mongodb:index.collationhint".LookUp("Collation document, for example { locale: \"de\", strength: 2 }; empty for the collation of the collection.") });
		collation.AddFill(_Collation);
		Pages = [general, keys, filter, collation];

		if(isNew)
		{
			MongoDbIndexDefinition definition = original.Clone();
			definition.Name = _MongoDbEditors._GetNewName("index", usedNames);
			_Show(definition);
		}
		else { _Show(original); }

		if(IsReadOnly)
		{
			_TextName.ReadOnly = _TextExpire.ReadOnly = _Grid.ReadOnly = _Filter.ReadOnly = _Collation.ReadOnly = true;
			_CheckUnique.Enabled = _CheckSparse.Enabled = _CheckHidden.Enabled = false;
			foreach(Button i in _Buttons) { i.Enabled = false; }
		}

		_Watch(_TextName, _CheckUnique, _CheckSparse, _CheckHidden, _TextExpire, _Filter, _Collation);
		_MongoDbEditors._AllowOtherValues(_Grid, _COL_FIELD);
		_MongoDbEditors._WatchGrid(_Grid, _OnInputChanged);
		_Buttons[0].Click += (s, e) => _AddRow();
		_Buttons[1].Click += (s, e) => _RemoveRow();
		_Buttons[2].Click += (s, e) => { if(_MongoDbEditors._Move(_Grid, -1)) { _OnInputChanged(); } };
		_Buttons[3].Click += (s, e) => { if(_MongoDbEditors._Move(_Grid, 1)) { _OnInputChanged(); } };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new index.</summary>
	/// <param name="collection">Collection.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the collection no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _CreateAsync(MongoDbCollectionItem collection, CatalogCommandContext context)
	{
		MongoDbIndexDefinition template = (await MongoDbIndexDefinition.LoadAsync(collection.Catalog, collection.Database, collection.Name, null, context.CancellationToken) ??
										   throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", collection.QualifiedName))));
		CatalogFolder? folder = await _MongoDbEditors._GetFolderAsync(collection, CatalogKind.Index, context.CancellationToken);

		using _IndexEditor editor = new(collection.Catalog, folder, await _MongoDbEditors._GetNamesAsync(folder, context.CancellationToken), template, true, context);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for an index.</summary>
	/// <param name="index">Index.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the index no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(MongoDbIndexItem index, CatalogCommandContext context)
	{
		MongoDbCollectionItem collection = index.Collection;
		MongoDbIndexDefinition original = (await MongoDbIndexDefinition.LoadAsync(index.Catalog, collection.Database, collection.Name, index.Name, context.CancellationToken) ??
										   throw new InvalidOperationException("mongodb:editor.missing".LookUp("The object $name no longer exists.", ("name", index.QualifiedName))));

		using _IndexEditor editor = new(index.Catalog, (index.Parent as CatalogFolder), [], original, false, context);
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


	/// <summary>Gets the grid of the keys, for tests.</summary>
	internal DataGridView _KeyGrid
	{
		get { return _Grid; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a key and starts editing its field.</summary>
	private void _AddRow()
	{
		int n = _Grid.Rows.Add(string.Empty, "1");
		_MongoDbEditors._Edit(_Grid, _Grid.Rows[n], _COL_FIELD);
		_OnInputChanged();
	}


	/// <summary>Removes the selected key.</summary>
	private void _RemoveRow()
	{
		if(_Grid.SelectedRows.Count == 0) { return; }

		_Grid.Rows.Remove(_Grid.SelectedRows[0]);
		_OnInputChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(MongoDbIndexDefinition definition)
	{
		_TextName.Text = definition.Name;
		_TextCollection.Text = definition.Collection;
		_CheckUnique.Checked = definition.Unique;
		_CheckSparse.Checked = definition.Sparse;
		_CheckHidden.Checked = definition.Hidden;
		_TextExpire.Text = _MongoDbEditors._Format(definition.ExpireAfterSeconds);
		_Filter.Text = (definition.PartialFilter ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
		_Collation.Text = (definition.Collation ?? string.Empty).ReplaceLineEndings(Environment.NewLine);
		_Grid.Rows.Clear();
		foreach((string field, string type) in definition.Keys)
		{
			_MongoDbEditors._AddItem((DataGridViewComboBoxColumn) _Grid.Columns[_COL_FIELD], field);
			_MongoDbEditors._AddItem((DataGridViewComboBoxColumn) _Grid.Columns[_COL_TYPE], type);
			_Grid.Rows.Add(field, type);
		}
	}


	/// <inheritdoc/>
	protected override MongoDbIndexDefinition _GetDefinition(out string? error)
	{
		MongoDbIndexDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _TextName.Text.Trim();
		rval.Unique = _CheckUnique.Checked;
		rval.Sparse = _CheckSparse.Checked;
		rval.Hidden = _CheckHidden.Checked;
		error = _MongoDbEditors._Parse(_TextExpire, "mongodb:index.expire".LookUp("&Expire after (seconds):"), out long? expire);
		rval.ExpireAfterSeconds = ((error is null) ? expire : _Original?.ExpireAfterSeconds);
		rval.PartialFilter = _MongoDbEditors._NullIfEmpty(_Filter.Text.ReplaceLineEndings("\n"));
		rval.Collation = _MongoDbEditors._NullIfEmpty(_Collation.Text.ReplaceLineEndings("\n"));
		rval.Keys = _Grid.Rows.Cast<DataGridViewRow>().Select(m => (_MongoDbEditors._GetText(m, _COL_FIELD), _MongoDbEditors._GetText(m, _COL_TYPE))).ToList();

		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(MongoDbIndexDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(MongoDbIndexDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override async Task<MongoDbIndexDefinition?> _LoadAsync(MongoDbIndexDefinition definition, CancellationToken cancellationToken)
	{
		MongoDbIndexDefinition? rval = await MongoDbIndexDefinition.LoadAsync(_Catalog, definition.Database, definition.Collection, definition.Name, cancellationToken);
		if(rval is not null) { rval.CollectionFields = _Template.CollectionFields; }
		return rval;
	}


	/// <inheritdoc/>
	protected override string _GetName(MongoDbIndexDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(MongoDbIndexDefinition definition)
	{
		return definition.ReadOnlyReason;
	}
}
