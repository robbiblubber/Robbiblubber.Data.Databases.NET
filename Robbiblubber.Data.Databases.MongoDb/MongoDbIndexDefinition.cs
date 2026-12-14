namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a MongoDB index, for the index editor.</summary>
/// <remarks><para>The keys are fields with a type: <c>1</c> (ascending), <c>-1</c> (descending), <c>text</c>, <c>2dsphere</c>,
///          <c>2d</c> or <c>hashed</c>; a wildcard index has the field <c>$**</c> or <c>path.$**</c>. Options are unique,
///          sparse, hidden, the expiry (TTL), the partial filter and the collation; options the editor does not show (such as
///          the weights of a text index or the projection of a wildcard index) are kept as they are.</para>
///          <para>A new index is created with <c>createIndex</c>. If only hidden or the expiry of an existing index change, it is
///          changed with <c>collMod</c>; any other change drops the index and creates it again (MongoDB cannot change or rename
///          indexes). The index <c>_id_</c> cannot be changed.</para></remarks>
public sealed class MongoDbIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types of keys.</summary>
	public static readonly IReadOnlyList<string> KeyTypes = ["1", "-1", "text", "2dsphere", "2d", "hashed"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fields of <c>listIndexes</c> that are no options of <c>createIndex</c> or that the editor shows.</summary>
	private static readonly HashSet<string> _Shown = new(["v", "key", "name", "ns", "unique", "sparse", "hidden", "expireAfterSeconds", "partialFilterExpression", "collation",
														  "textIndexVersion", "2dsphereIndexVersion"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbIndexDefinition(string database, string collection, string name)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(collection);
		ArgumentNullException.ThrowIfNull(name);

		Database = database;
		Collection = collection;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the collection.</summary>
	public string Collection
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the keys: the field and the type (<see cref="KeyTypes"/>).</summary>
	public List<(string Field, string Type)> Keys
	{
		get; set;
	} = [];


	/// <summary>Gets or sets if the index is unique.</summary>
	public bool Unique
	{
		get; set;
	}


	/// <summary>Gets or sets if the index only holds documents that have the fields.</summary>
	public bool Sparse
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is hidden from the query planner.</summary>
	public bool Hidden
	{
		get; set;
	}


	/// <summary>Gets or sets after how many seconds documents expire (TTL), NULL for never.</summary>
	public long? ExpireAfterSeconds
	{
		get; set;
	}


	/// <summary>Gets or sets the filter of a partial index as a document in the shell syntax, NULL for all documents.</summary>
	public string? PartialFilter
	{
		get; set;
	}


	/// <summary>Gets or sets the collation as a document in the shell syntax, NULL for the collation of the collection.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the other options, which the editor does not show, for example <c>weights</c>.</summary>
	public BsonDocument OtherOptions
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the fields of the collection, for the choice of keys.</summary>
	public IReadOnlyList<string> CollectionFields
	{
		get; set;
	} = [];


	/// <summary>Gets why the index can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the expression of the collection, for example <c>db.getSiblingDB("shop").people</c>.</summary>
	public string QualifiedCollection
	{
		get { return _MongoDbDefinitions._Collection(Database, Collection); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="name">Name of the index, NULL for a definition without name and keys for a new index.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no index (or, for a new index, no collection) of that name. It holds
	///          the fields of the collection from the catalog (<see cref="CollectionFields"/>).</returns>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public static async Task<MongoDbIndexDefinition?> LoadAsync(ICatalog catalog, string database, string collection, string? name, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(collection);

		List<BsonDocument>? indexes = await c.UseConnectionAsync(async (m, n) =>
		{
			List<BsonDocument> infos = await MongoDbCatalog._ListCollectionsAsync(m, database, collection, n).ConfigureAwait(false);
			if(!infos.Any(i => MongoDbCatalog._String(i, "name") == collection)) { return null; }

			BsonDocument answer = await MongoDbCatalog._RunAsync(m, database, new BsonDocument("listIndexes", collection), n).ConfigureAwait(false);
			return MongoDbCatalog._Document(answer, "cursor")?.GetValue("firstBatch", new BsonArray()).AsBsonArray.Where(i => i.IsBsonDocument).Select(i => i.AsBsonDocument).ToList() ?? [];
		}, cancellationToken).ConfigureAwait(false);
		if(indexes is null) { return null; }

		MongoDbIndexDefinition rval;
		if(name is null) { rval = new(database, collection, string.Empty); }
		else if(indexes.FirstOrDefault(m => MongoDbCatalog._String(m, "name") == name) is BsonDocument info) { rval = _FromInfo(database, collection, info); }
		else { return null; }

		rval.CollectionFields = await _GetFieldsAsync(c, database, collection, cancellationToken).ConfigureAwait(false);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a definition from the answer of <c>listIndexes</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="info">Answer for the index.</param>
	/// <returns>Returns the definition.</returns>
	internal static MongoDbIndexDefinition _FromInfo(string database, string collection, BsonDocument info)
	{
		MongoDbIndexDefinition rval = new(database, collection, (MongoDbCatalog._String(info, "name") ?? string.Empty))
		{
			Unique = _MongoDbDefinitions._Bool(info, "unique"),
			Sparse = _MongoDbDefinitions._Bool(info, "sparse"),
			Hidden = _MongoDbDefinitions._Bool(info, "hidden"),
			ExpireAfterSeconds = MongoDbCatalog._Long(info, "expireAfterSeconds"),
			PartialFilter = _MongoDbDefinitions._WriteIndented(MongoDbCatalog._Document(info, "partialFilterExpression")),
			Collation = _MongoDbDefinitions._WriteIndented(MongoDbCatalog._Document(info, "collation"))
		};

		BsonDocument? weights = MongoDbCatalog._Document(info, "weights");
		foreach(BsonElement i in (MongoDbCatalog._Document(info, "key") ?? []))
		{
			if(i.Name == "_fts")
			{
				foreach(BsonElement j in (weights ?? [])) { rval.Keys.Add((j.Name, "text")); }
			}
			else if(i.Name != "_ftsx") { rval.Keys.Add((i.Name, _GetKeyType(i.Value))); }
		}

		foreach(BsonElement i in info)
		{
			if(_Shown.Contains(i.Name)) { continue; }
			if((i.Name == "weights") && (weights is not null) && weights.All(m => m.Value.IsNumeric && (m.Value.ToDouble() == 1))) { continue; }
			if((i.Name == "default_language") && (i.Value == "english")) { continue; }
			if((i.Name == "language_override") && (i.Value == "language")) { continue; }
			rval.OtherOptions.Add(i);
		}

		if(rval.Name == "_id_")
		{
			rval.ReadOnlyReason = "mongodb:index.readonly.id".LookUp("The index _id_ belongs to every collection and cannot be changed.");
		}
		else if(MongoDbCatalog._IsSystemDatabase(database) || collection.StartsWith("system.", StringComparison.Ordinal))
		{
			rval.ReadOnlyReason = "mongodb:editor.readonly.system".LookUp("System collections are maintained by MongoDB and cannot be changed here.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of a key.</summary>
	/// <param name="value">Value of the key in the index.</param>
	/// <returns>Returns the type (<see cref="KeyTypes"/>).</returns>
	private static string _GetKeyType(BsonValue value)
	{
		if(value.IsString) { return value.AsString; }
		return ((value.IsNumeric && (value.ToDouble() < 0)) ? "-1" : "1");
	}


	/// <summary>Gets the fields of a collection from the catalog.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the paths of the fields, nested fields with dots; empty if the collection is not in the catalog.</returns>
	private static async Task<IReadOnlyList<string>> _GetFieldsAsync(MongoDbCatalog catalog, string database, string collection, CancellationToken cancellationToken)
	{
		try
		{
			SqlCatalogCache cache = new(catalog);
			if(await cache.FindObjectAsync([database, collection], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false) is not MongoDbCollectionItem item) { return []; }

			List<string> rval = [];
			async Task add(IEnumerable<IColumnItem> fields)
			{
				foreach(IColumnItem i in fields)
				{
					if(i is MongoDbFieldItem f) { rval.Add(f.Path); } else { rval.Add(i.Name); }
					if(i.HasChildren) { await add((await i.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<IColumnItem>()).ConfigureAwait(false); }
				}
			}
			await add(await item.GetColumnsAsync(cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
			return rval;
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return []; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keys of <c>createIndex</c>.</summary>
	/// <returns>Returns the keys.</returns>
	private BsonDocument _GetKeys()
	{
		BsonDocument rval = [];
		foreach((string field, string type) in Keys)
		{
			rval[field] = type switch
			{
				"1" => 1,
				"-1" => -1,
				_ => type
			};
		}
		return rval;
	}


	/// <summary>Gets the options of <c>createIndex</c>.</summary>
	/// <returns>Returns the options.</returns>
	private BsonDocument _GetOptions()
	{
		string? error = null;
		BsonDocument rval = new("name", Name);
		if(Unique) { rval.Add("unique", true); }
		if(Sparse) { rval.Add("sparse", true); }
		if(Hidden) { rval.Add("hidden", true); }
		if(ExpireAfterSeconds is long expire) { rval.Add("expireAfterSeconds", _MongoDbDefinitions._Number(expire)); }
		if(_MongoDbDefinitions._ParseDocument(PartialFilter, string.Empty, ref error) is BsonDocument filter) { rval.Add("partialFilterExpression", filter); }
		if(_MongoDbDefinitions._ParseDocument(Collation, string.Empty, ref error) is BsonDocument collation) { rval.Add("collation", collation); }
		foreach(BsonElement i in OtherOptions) { rval[i.Name] = i.Value; }
		return rval;
	}


	/// <summary>Gets the statement that creates the index.</summary>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement()
	{
		return (QualifiedCollection + ".createIndex(" + _MongoDbDefinitions._Write(_GetKeys()) + ", " + _MongoDbDefinitions._Write(_GetOptions()) + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbIndexDefinition Clone()
	{
		MongoDbIndexDefinition rval = (MongoDbIndexDefinition) MemberwiseClone();
		rval.Keys = [.. Keys];
		rval.OtherOptions = (BsonDocument) OtherOptions.DeepClone();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MongoDbIndexDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return "mongodb:editor.error.name".LookUp("Enter a name."); }
		if(Name == "_id_") { return "mongodb:index.error.idname".LookUp("The name _id_ is reserved for the index of _id."); }
		if(Keys.Count == 0) { return "mongodb:index.error.nokeys".LookUp("Add at least one field."); }
		foreach((string field, string type) in Keys)
		{
			if(string.IsNullOrWhiteSpace(field)) { return "mongodb:index.error.field".LookUp("Every key needs a field."); }
			if(!KeyTypes.Contains(type)) { return "mongodb:index.error.type".LookUp("The type of $field is 1, -1, text, 2dsphere, 2d or hashed.", ("field", field)); }
		}
		if(Keys.Select(m => m.Field).Distinct(StringComparer.Ordinal).Count() != Keys.Count) { return "mongodb:index.error.duplicate".LookUp("A field is used twice."); }
		if(Sparse && (!string.IsNullOrWhiteSpace(PartialFilter))) { return "mongodb:index.error.sparse".LookUp("An index is either sparse or partial, not both."); }
		if(ExpireAfterSeconds is < 0) { return "mongodb:index.error.expire".LookUp("The expiry is a number of seconds, 0 or more, or empty for never."); }

		string? rval = null;
		_MongoDbDefinitions._ParseDocument(PartialFilter, "mongodb:index.filter.name".LookUp("The partial filter"), ref rval);
		_MongoDbDefinitions._ParseDocument(Collation, "mongodb:index.collation.name".LookUp("The collation"), ref rval);
		return rval;
	}


	/// <summary>Gets the statements that create the index or change it.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements; empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(MongoDbIndexDefinition? original)
	{
		if(original is null) { return [_GetCreateStatement()]; }

		bool rebuild = ((Name != original.Name) || (!Keys.SequenceEqual(original.Keys)) || (Unique != original.Unique) || (Sparse != original.Sparse) ||
						(!_MongoDbDefinitions._SameValue(PartialFilter, original.PartialFilter)) || (!_MongoDbDefinitions._SameValue(Collation, original.Collation)) ||
						(!OtherOptions.Equals(original.OtherOptions)) || ((ExpireAfterSeconds is null) && (original.ExpireAfterSeconds is not null)));
		if(rebuild) { return [original.QualifiedCollection + ".dropIndex(" + MongoDbLanguage._Quote(original.Name) + ")", _GetCreateStatement()]; }

		BsonDocument index = new("name", Name);
		if(Hidden != original.Hidden) { index.Add("hidden", Hidden); }
		if(ExpireAfterSeconds != original.ExpireAfterSeconds) { index.Add("expireAfterSeconds", _MongoDbDefinitions._Number(ExpireAfterSeconds!.Value)); }
		if(index.ElementCount == 1) { return []; }

		BsonDocument mod = new() { { "collMod", Collection }, { "index", index } };
		return [_MongoDbDefinitions._Database(Database) + ".runCommand(" + _MongoDbDefinitions._Write(mod) + ")"];
	}


	/// <summary>Determines if the statements of a change drop the index and create it again.</summary>
	/// <param name="original">Definition in the database.</param>
	/// <returns>Returns TRUE if the index is dropped and created again, otherwise returns FALSE.</returns>
	public bool IsRebuilt(MongoDbIndexDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);
		IReadOnlyList<string> statements = GetStatements(original);
		return ((statements.Count > 0) && statements[0].Contains(".dropIndex(", StringComparison.Ordinal));
	}
}
