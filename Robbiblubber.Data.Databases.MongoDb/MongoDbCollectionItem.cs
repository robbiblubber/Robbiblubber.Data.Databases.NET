namespace Robbiblubber.Data.Databases.MongoDb;

using System.Text;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class represents a collection, a view or a time series collection of a MongoDB database.</summary>
/// <remarks><para>Collections and views have a folder of their fields; collections and time series collections also one of
///          their indexes. The fields come from a sample of documents (<c>$sample</c>, as many as
///          <see cref="MongoDbProvider.SampleSize"/>) and the <c>$jsonSchema</c> of the validator; fields of nested documents
///          are children of their field.</para>
///          <para>The definition is <c>db.createCollection(…)</c> with the options of the collection, followed by
///          <c>createIndex(…)</c> for each index except <c>_id_</c>, or <c>db.createView(…)</c>. The properties come from
///          <c>listCollections</c> and <c>$collStats</c>.</para>
///          <para>As tables, collections are read with <c>find()</c>; the key is <c>_id</c>. Collections can be renamed.</para></remarks>
public sealed class MongoDbCollectionItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the fields.</summary>
	private readonly CatalogFolder _Fields;

	/// <summary>Folder of the indexes, NULL for views.</summary>
	private readonly CatalogFolder? _Indexes;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="database">Database.</param>
	/// <param name="info">Answer of <c>listCollections</c> for the collection.</param>
	/// <param name="flags">Flags.</param>
	internal MongoDbCollectionItem(MongoDbCatalog catalog, ICatalogItem parent, string database, BsonDocument info, CatalogItemFlag flags):
								   base(catalog, parent, (MongoDbCatalog._String(info, "name") ?? string.Empty), _GetKind(info), true, flags)
	{
		Database = database;
		Info = info;
		_Fields = new(catalog, this, "mongodb:folder.fields", "Fields", (m, n) => _LoadFieldsAsync(m, n), contentKind: CatalogKind.Column);
		if(Kind != MongoDbKinds.View) { _Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", (m, n) => _LoadIndexesAsync(m, n), contentKind: CatalogKind.Index); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of a collection.</summary>
	/// <param name="info">Answer of <c>listCollections</c>.</param>
	/// <returns>Returns the kind.</returns>
	private static CatalogKind _GetKind(BsonDocument info)
	{
		return MongoDbCatalog._String(info, "type") switch
		{
			"view" => MongoDbKinds.View,
			"timeseries" => MongoDbKinds.TimeSeries,
			_ => MongoDbKinds.Collection
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the fields.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the fields of the top level.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFieldsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		int size = Math.Max(Catalog.Provider.SampleSize, 1);
		List<BsonDocument> documents = await Catalog.UseConnectionAsync(async (m, n) =>
		{
			IMongoCollection<BsonDocument> c = ((MongoDbConnection) m).Client.GetDatabase(Database).GetCollection<BsonDocument>(Name);
			IAsyncCursor<BsonDocument> cursor = await c.AggregateAsync<BsonDocument>(new[] { new BsonDocument("$sample", new BsonDocument("size", size)) },
																					 cancellationToken: n).ConfigureAwait(false);
			return await cursor.ToListAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);

		List<_MongoDbField> fields = _MongoDbField.Analyze(documents, MongoDbCatalog._Document(Options, "validator"));
		return MongoDbFieldItem._Create(Catalog, folder, this, fields, documents.Count);
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes, <c>_id_</c> first.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		(List<BsonDocument> indexes, BsonDocument? sizes) = await Catalog.UseConnectionAsync(async (m, n) =>
		{
			List<BsonDocument> list = await _ListIndexesAsync(m, n).ConfigureAwait(false);
			BsonDocument? stats = await _GetStatsAsync(m, n).ConfigureAwait(false);
			return (list, MongoDbCatalog._Document(stats, "indexSizes"));
		}, cancellationToken).ConfigureAwait(false);

		return indexes.OrderBy(m => (MongoDbCatalog._String(m, "name") == "_id_") ? 0 : 1).ThenBy(m => MongoDbCatalog._String(m, "name"), StringComparer.Ordinal)
					  .Select(m => (ICatalogItem) new MongoDbIndexItem(Catalog, folder, this, m, MongoDbCatalog._Long(sizes, MongoDbCatalog._String(m, "name") ?? string.Empty)))
					  .ToList();
	}


	/// <summary>Lists the indexes.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the answers of <c>listIndexes</c>.</returns>
	private async Task<List<BsonDocument>> _ListIndexesAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
	{
		if(Kind == MongoDbKinds.View) { return []; }

		IMongoCollection<BsonDocument> c = ((MongoDbConnection) connection).Client.GetDatabase(Database).GetCollection<BsonDocument>(Name);
		IAsyncCursor<BsonDocument> cursor = await c.Indexes.ListAsync(cancellationToken).ConfigureAwait(false);
		return await cursor.ToListAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the storage statistics.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the field <c>storageStats</c> of <c>$collStats</c>, NULL for views or if the statistics cannot be
	///          read.</returns>
	private async Task<BsonDocument?> _GetStatsAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
	{
		if(Kind == MongoDbKinds.View) { return null; }
		try
		{
			IMongoCollection<BsonDocument> c = ((MongoDbConnection) connection).Client.GetDatabase(Database).GetCollection<BsonDocument>(Name);
			BsonDocument stage = new("$collStats", new BsonDocument("storageStats", new BsonDocument()));
			IAsyncCursor<BsonDocument> cursor = await c.AggregateAsync<BsonDocument>(new[] { stage }, cancellationToken: cancellationToken).ConfigureAwait(false);
			BsonDocument? first = (await cursor.ToListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			return MongoDbCatalog._Document(first, "storageStats");
		}
		catch(MongoException) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates an index.</summary>
	/// <param name="index">Answer of <c>listIndexes</c> for the index.</param>
	/// <returns>Returns <c>db.people.createIndex(keys, options)</c>, NULL for <c>_id_</c>.</returns>
	internal string? _GetIndexStatement(BsonDocument index)
	{
		string? name = MongoDbCatalog._String(index, "name");
		if((name is null) || (name == "_id_") || (MongoDbCatalog._Document(index, "key") is not BsonDocument keys)) { return null; }

		BsonDocument options = new("name", name);
		foreach(BsonElement i in index)
		{
			if(i.Name is "v" or "key" or "name" or "ns") { continue; }
			options[i.Name] = i.Value;
		}
		return QualifiedName + ".createIndex(" + _MongoDbShellWriter.Write(keys) + ", " + _MongoDbShellWriter.Write(options, true) + ")";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MongoDbCatalog Catalog
	{
		get { return (MongoDbCatalog) base.Catalog; }
	}


	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the answer of <c>listCollections</c> for the collection.</summary>
	public BsonDocument Info
	{
		get;
	}


	/// <summary>Gets the options of the collection, as <c>createCollection</c> takes them.</summary>
	public BsonDocument Options
	{
		get { return (MongoDbCatalog._Document(Info, "options") ?? new BsonDocument()); }
	}


	/// <summary>Gets if the collection is a view.</summary>
	public bool IsView
	{
		get { return (Kind == MongoDbKinds.View); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the expression of the collection, for example <c>db.people</c>,
	///          <c>db.getSiblingDB("shop").orders</c> or <c>db.getCollection("order items")</c>.</remarks>
	public override string QualifiedName
	{
		get { return Catalog._GetCollectionExpression(Database, Name); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>find()</c> on the collection.</remarks>
	public override string? Query
	{
		get { return (QualifiedName + ".find()"); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Fields.Invalidate();
		_Indexes?.Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>See <see cref="_MongoDbActions._ForCollection"/>.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MongoDbActions._ForCollection(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>((_Indexes is null) ? [_Fields] : [_Fields, _Indexes]);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string db = Catalog._GetDatabaseExpression(Database);
		BsonDocument options = (BsonDocument) Options.DeepClone();

		if(IsView)
		{
			string source = (MongoDbCatalog._String(options, "viewOn") ?? string.Empty);
			BsonValue pipeline = (options.TryGetValue("pipeline", out BsonValue p) ? p : new BsonArray());
			options.Remove("viewOn");
			options.Remove("pipeline");

			string view = db + ".createView(" + MongoDbLanguage._Quote(Name) + ", " + MongoDbLanguage._Quote(source) + ", " + _MongoDbShellWriter.Write(pipeline, true);
			if(options.ElementCount > 0) { view += ", " + _MongoDbShellWriter.Write(options, true); }
			return view + ")";
		}

		List<BsonDocument> indexes = await Catalog.UseConnectionAsync((m, n) => _ListIndexesAsync(m, n), cancellationToken).ConfigureAwait(false);
		StringBuilder rval = new(db + ".createCollection(" + MongoDbLanguage._Quote(Name));
		if(options.ElementCount > 0) { rval.Append(", ").Append(_MongoDbShellWriter.Write(options, true)); }
		rval.Append(')');

		foreach(BsonDocument i in indexes.OrderBy(m => MongoDbCatalog._String(m, "name"), StringComparer.Ordinal))
		{
			if(_GetIndexStatement(i) is string statement) { rval.Append('\n').Append(statement); }
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		BsonDocument? stats = await Catalog.UseConnectionAsync((m, n) => _GetStatsAsync(m, n), cancellationToken).ConfigureAwait(false);
		BsonDocument options = Options, info = (MongoDbCatalog._Document(Info, "info") ?? new BsonDocument());
		List<CatalogProperty> rval = [];

		void add(string key, string symbol, string text, object? value, string? group = null)
		{
			if((value is not null) && ((value is not string s) || (s.Length > 0))) { rval.Add(new(key, symbol.LookUp(text), value, group)); }
		}
		void count(string key, string field, string symbol, string text)
		{
			if(MongoDbCatalog._Long(stats, field) is long v) { rval.Add(new(key, symbol.LookUp(text), v)); }
		}

		add("name", "mongodb:property.name", "Name", Name);
		add("database", "mongodb:property.database", "Database", Database);
		add("type", "databases:property.type", "Type", Kind.Text);
		count("documents", "count", "mongodb:property.documents", "Documents");
		count("datasize", "size", "mongodb:property.datasize", "Data size (bytes)");
		count("storagesize", "storageSize", "mongodb:property.storagesize", "Storage size (bytes)");
		count("avgsize", "avgObjSize", "mongodb:property.avgsize", "Average document size (bytes)");
		count("indexes", "nindexes", "mongodb:property.indexes", "Indexes");
		count("indexsize", "totalIndexSize", "mongodb:property.indexsize", "Index size (bytes)");

		if(IsView)
		{
			add("viewon", "mongodb:property.viewon", "View on", MongoDbCatalog._String(options, "viewOn"));
			if(options.TryGetValue("pipeline", out BsonValue pipeline)) { add("pipeline", "mongodb:property.pipeline", "Pipeline", _MongoDbShellWriter.Write(pipeline)); }
		}
		if(options.TryGetValue("capped", out BsonValue capped) && capped.ToBoolean())
		{
			add("capped", "mongodb:property.capped", "Capped", true);
			add("maxsize", "mongodb:property.maxsize", "Maximum size (bytes)", MongoDbCatalog._Long(options, "size"));
			add("maxdocuments", "mongodb:property.maxdocuments", "Maximum documents", MongoDbCatalog._Long(options, "max"));
		}
		if(MongoDbCatalog._Document(options, "timeseries") is BsonDocument ts)
		{
			add("timefield", "mongodb:property.timefield", "Time field", MongoDbCatalog._String(ts, "timeField"));
			add("metafield", "mongodb:property.metafield", "Meta field", MongoDbCatalog._String(ts, "metaField"));
			add("granularity", "mongodb:property.granularity", "Granularity", MongoDbCatalog._String(ts, "granularity"));
		}
		add("expireafter", "mongodb:property.expireafter", "Expire after (seconds)", MongoDbCatalog._Long(options, "expireAfterSeconds"));
		if(options.TryGetValue("clusteredIndex", out BsonValue clustered) && (!clustered.IsBsonNull)) { add("clustered", "mongodb:property.clustered", "Clustered", true); }
		if(MongoDbCatalog._Document(options, "validator") is BsonDocument validator)
		{
			add("validator", "mongodb:property.validator", "Validator", _MongoDbShellWriter.Write(validator));
			add("validationlevel", "mongodb:property.validationlevel", "Validation level", MongoDbCatalog._String(options, "validationLevel") ?? "strict");
			add("validationaction", "mongodb:property.validationaction", "Validation action", MongoDbCatalog._String(options, "validationAction") ?? "error");
		}
		if(MongoDbCatalog._Document(options, "collation") is BsonDocument collation) { add("collation", "mongodb:property.collation", "Collation", MongoDbCatalog._String(collation, "locale")); }
		if(info.TryGetValue("readOnly", out BsonValue ro) && ro.ToBoolean()) { add("readonly", "mongodb:property.readonly", "Read only", true); }
		if(info.TryGetValue("uuid", out BsonValue uuid) && (uuid is BsonBinaryData b) && (b.Bytes.Length == 16))
		{
			add("uuid", "mongodb:property.uuid", "UUID", b.ToGuid(GuidRepresentation.Standard).ToString("D"));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Views and system collections cannot be updated.</remarks>
	public bool IsUpdatable
	{
		get { return ((!IsView) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no foreign keys.</remarks>
	public bool? HasForeignKeys
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the fields of the top level.</remarks>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Fields.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>_id</c>; views have no key.</remarks>
	public ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult<IReadOnlyList<string>>(IsView ? [] : ["_id"]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Collections can be renamed, views, time series collections and system collections cannot.</remarks>
	public bool CanRename
	{
		get { return ((Kind == MongoDbKinds.Collection) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>renameCollection("name")</c>.</remarks>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }

		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }
		return ValueTask.FromResult<IReadOnlyList<string>>([QualifiedName + ".renameCollection(" + MongoDbLanguage._Quote(name) + ")"]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		if(statements.Count > 0) { await Catalog.ExecuteScriptAsync(statements, cancellationToken).ConfigureAwait(false); }
	}
}
