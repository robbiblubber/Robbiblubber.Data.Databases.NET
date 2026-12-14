namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a MongoDB collection, for the collection editor.</summary>
/// <remarks><para>A new collection is created with <c>createCollection</c> and all its options. Of an existing collection, the
///          validator, the validation level and action, the size of a capped collection, the expiry of time series and
///          clustered collections and the granularity of a time series collection are changed with <c>collMod</c>; the name
///          with <c>renameCollection</c>. The type, the time and meta field and the collation cannot be changed.</para>
///          <para>Documents (validator, collation) are texts in the shell syntax; the statements hold them as MongoDB reads them.
///          Statements name the database (<c>db.getSiblingDB("shop")</c>), so they do not depend on <c>use</c>.</para></remarks>
public sealed class MongoDbCollectionDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Granularities of time series collections, from fine to coarse.</summary>
	public static readonly IReadOnlyList<string> Granularities = ["seconds", "minutes", "hours"];

	/// <summary>Validation levels.</summary>
	public static readonly IReadOnlyList<string> ValidationLevels = ["strict", "moderate", "off"];

	/// <summary>Validation actions.</summary>
	public static readonly IReadOnlyList<string> ValidationActions = ["error", "warn"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbCollectionDefinition(string database, string name)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		Database = database;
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


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the type.</summary>
	public MongoDbCollectionType Type
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum size of a capped collection in bytes.</summary>
	public long? CappedSize
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum number of documents of a capped collection, NULL for no limit (MongoDB stores the
	///          removed limit as 2147483647, which is read as NULL).</summary>
	public long? CappedMax
	{
		get; set;
	}


	/// <summary>Gets or sets the time field of a time series collection.</summary>
	public string? TimeField
	{
		get; set;
	}


	/// <summary>Gets or sets the meta field of a time series collection, NULL for none.</summary>
	public string? MetaField
	{
		get; set;
	}


	/// <summary>Gets or sets the granularity of a time series collection (<see cref="Granularities"/>), NULL for the default
	///          (<c>seconds</c>).</summary>
	public string? Granularity
	{
		get; set;
	}


	/// <summary>Gets or sets after how many seconds documents of a time series or clustered collection expire, NULL for
	///          never.</summary>
	public long? ExpireAfterSeconds
	{
		get; set;
	}


	/// <summary>Gets or sets the collation as a document in the shell syntax, NULL for the simple binary comparison.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the validator as a document in the shell syntax, for example
	///          <c>{ $jsonSchema: { required: ["name"] } }</c>; NULL for none.</summary>
	public string? Validator
	{
		get; set;
	}


	/// <summary>Gets or sets the validation level (<see cref="ValidationLevels"/>), NULL for the default (<c>strict</c>).</summary>
	public string? ValidationLevel
	{
		get; set;
	}


	/// <summary>Gets or sets the validation action (<see cref="ValidationActions"/>), NULL for the default
	///          (<c>error</c>).</summary>
	public string? ValidationAction
	{
		get; set;
	}


	/// <summary>Gets why the collection can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the expression of the collection, for example <c>db.getSiblingDB("shop").people</c>.</summary>
	public string QualifiedName
	{
		get { return _MongoDbDefinitions._Collection(Database, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a collection.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no collection of that name (views are no collections).</returns>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public static async Task<MongoDbCollectionDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		List<BsonDocument> infos = await c.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database, name, n), cancellationToken).ConfigureAwait(false);
		BsonDocument? info = infos.FirstOrDefault(m => MongoDbCatalog._String(m, "name") == name);
		if((info is null) || (MongoDbCatalog._String(info, "type") == "view")) { return null; }

		return _FromInfo(database, info);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a definition from the answer of <c>listCollections</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="info">Answer for the collection.</param>
	/// <returns>Returns the definition.</returns>
	internal static MongoDbCollectionDefinition _FromInfo(string database, BsonDocument info)
	{
		string name = (MongoDbCatalog._String(info, "name") ?? string.Empty);
		BsonDocument options = (MongoDbCatalog._Document(info, "options") ?? []);
		MongoDbCollectionDefinition rval = new(database, name);

		if(MongoDbCatalog._Document(options, "timeseries") is BsonDocument ts)
		{
			rval.Type = MongoDbCollectionType.TIME_SERIES;
			rval.TimeField = MongoDbCatalog._String(ts, "timeField");
			rval.MetaField = MongoDbCatalog._String(ts, "metaField");
			rval.Granularity = MongoDbCatalog._String(ts, "granularity");
		}
		else if(_MongoDbDefinitions._Bool(options, "capped"))
		{
			rval.Type = MongoDbCollectionType.CAPPED;
			rval.CappedSize = MongoDbCatalog._Long(options, "size");
			rval.CappedMax = ((MongoDbCatalog._Long(options, "max") is long max) && (max > 0) && (max < int.MaxValue) ? max : null);
		}
		else if(options.TryGetValue("clusteredIndex", out BsonValue clustered) && (!clustered.IsBsonNull) && (!(clustered.IsBoolean && (!clustered.AsBoolean))))
		{
			rval.Type = MongoDbCollectionType.CLUSTERED;
		}

		rval.ExpireAfterSeconds = MongoDbCatalog._Long(options, "expireAfterSeconds");
		rval.Collation = _MongoDbDefinitions._WriteIndented(MongoDbCatalog._Document(options, "collation"));
		if((MongoDbCatalog._Document(options, "validator") is BsonDocument validator) && (validator.ElementCount > 0)) { rval.Validator = _MongoDbDefinitions._WriteIndented(validator); }
		rval.ValidationLevel = MongoDbCatalog._String(options, "validationLevel");
		rval.ValidationAction = MongoDbCatalog._String(options, "validationAction");

		if(MongoDbCatalog._IsSystemDatabase(database) || name.StartsWith("system.", StringComparison.Ordinal))
		{
			rval.ReadOnlyReason = "mongodb:editor.readonly.system".LookUp("System collections are maintained by MongoDB and cannot be changed here.");
		}
		else if(_MongoDbDefinitions._Bool(MongoDbCatalog._Document(info, "info"), "readOnly"))
		{
			rval.ReadOnlyReason = "mongodb:editor.readonly.readonly".LookUp("The collection is read-only.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the documents of the definition.</summary>
	/// <param name="validator">Validator, NULL for none.</param>
	/// <param name="collation">Collation, NULL for none.</param>
	/// <returns>Returns the error text, NULL if the documents can be read.</returns>
	private string? _ParseDocuments(out BsonDocument? validator, out BsonDocument? collation)
	{
		string? rval = null;
		validator = _MongoDbDefinitions._ParseDocument(Validator, "mongodb:collection.validator.name".LookUp("The validator"), ref rval);
		collation = _MongoDbDefinitions._ParseDocument(Collation, "mongodb:collection.collation.name".LookUp("The collation"), ref rval);
		return rval;
	}


	/// <summary>Gets the options of <c>createCollection</c>.</summary>
	/// <returns>Returns the options.</returns>
	private BsonDocument _GetOptions()
	{
		_ParseDocuments(out BsonDocument? validator, out BsonDocument? collation);
		BsonDocument rval = [];

		switch(Type)
		{
			case MongoDbCollectionType.CAPPED:
				rval.Add("capped", true);
				rval.Add("size", _MongoDbDefinitions._Number(CappedSize ?? 0));
				if(CappedMax is long max) { rval.Add("max", _MongoDbDefinitions._Number(max)); }
				break;
			case MongoDbCollectionType.TIME_SERIES:
				BsonDocument ts = new("timeField", (TimeField ?? string.Empty));
				if(!string.IsNullOrEmpty(MetaField)) { ts.Add("metaField", MetaField); }
				if(!string.IsNullOrEmpty(Granularity)) { ts.Add("granularity", Granularity); }
				rval.Add("timeseries", ts);
				if(ExpireAfterSeconds is long tsExpire) { rval.Add("expireAfterSeconds", _MongoDbDefinitions._Number(tsExpire)); }
				break;
			case MongoDbCollectionType.CLUSTERED:
				rval.Add("clusteredIndex", new BsonDocument { { "key", new BsonDocument("_id", 1) }, { "unique", true } });
				if(ExpireAfterSeconds is long expire) { rval.Add("expireAfterSeconds", _MongoDbDefinitions._Number(expire)); }
				break;
		}
		if(collation is not null) { rval.Add("collation", collation); }
		if(validator is not null) { rval.Add("validator", validator); }
		if(!string.IsNullOrEmpty(ValidationLevel)) { rval.Add("validationLevel", ValidationLevel); }
		if(!string.IsNullOrEmpty(ValidationAction)) { rval.Add("validationAction", ValidationAction); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbCollectionDefinition Clone()
	{
		return (MongoDbCollectionDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new collection.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MongoDbCollectionDefinition? original)
	{
		if(_MongoDbDefinitions._GetNameError(Name) is string nameError) { return nameError; }
		if(_ParseDocuments(out _, out _) is string documentError) { return documentError; }
		if((original is not null) &&
		   ((Type != original.Type) || (!string.Equals(TimeField, original.TimeField, StringComparison.Ordinal)) ||
			(!string.Equals(MetaField ?? string.Empty, original.MetaField ?? string.Empty, StringComparison.Ordinal)) || (!_MongoDbDefinitions._SameValue(Collation, original.Collation))))
		{
			return "mongodb:collection.error.fixed".LookUp("The type, the time and meta field and the collation of an existing collection cannot be changed.");
		}

		switch(Type)
		{
			case MongoDbCollectionType.CAPPED:
				if((CappedSize is not long size) || (size <= 0)) { return "mongodb:collection.error.size".LookUp("A capped collection needs a maximum size in bytes."); }
				if(CappedMax is <= 0) { return "mongodb:collection.error.max".LookUp("The maximum number of documents is greater than 0, or empty for no limit."); }
				break;
			case MongoDbCollectionType.TIME_SERIES:
				if(string.IsNullOrWhiteSpace(TimeField)) { return "mongodb:collection.error.timefield".LookUp("A time series collection needs a time field."); }
				if((Granularity is not null) && (!Granularities.Contains(Granularity))) { return "mongodb:collection.error.granularity".LookUp("The granularity is seconds, minutes or hours."); }
				break;
		}
		if(ExpireAfterSeconds is <= 0) { return "mongodb:collection.error.expire".LookUp("The expiry is a number of seconds greater than 0, or empty for never."); }
		if((ValidationLevel is not null) && (!ValidationLevels.Contains(ValidationLevel))) { return "mongodb:collection.error.level".LookUp("The validation level is strict, moderate or off."); }
		if((ValidationAction is not null) && (!ValidationActions.Contains(ValidationAction))) { return "mongodb:collection.error.action".LookUp("The validation action is error or warn."); }

		if(original is null) { return null; }

		int oldGranularity = ((original.Granularity is null) ? 0 : Math.Max(0, Granularities.ToList().IndexOf(original.Granularity)));
		int newGranularity = ((Granularity is null) ? 0 : Granularities.ToList().IndexOf(Granularity));
		if((Type == MongoDbCollectionType.TIME_SERIES) && (newGranularity < oldGranularity))
		{
			return "mongodb:collection.error.coarser".LookUp("The granularity of a time series collection can only be made coarser.");
		}
		if((Type == MongoDbCollectionType.TIME_SERIES) && (Name != original.Name)) { return "mongodb:collection.error.renamets".LookUp("Time series collections cannot be renamed."); }
		return null;
	}


	/// <summary>Gets the statements that create the collection or change it.</summary>
	/// <param name="original">Definition in the database, NULL for a new collection.</param>
	/// <returns>Returns the statements; empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(MongoDbCollectionDefinition? original)
	{
		string db = _MongoDbDefinitions._Database(Database);
		if(original is null)
		{
			BsonDocument options = _GetOptions();
			return [db + ".createCollection(" + MongoDbLanguage._Quote(Name) + ((options.ElementCount > 0) ? (", " + _MongoDbDefinitions._Write(options)) : string.Empty) + ")"];
		}

		List<string> rval = [];
		_ParseDocuments(out BsonDocument? validator, out _);
		BsonDocument mod = new("collMod", original.Name);

		if(!_MongoDbDefinitions._SameValue(Validator, original.Validator)) { mod.Add("validator", (BsonValue?) validator ?? new BsonDocument()); }
		if((ValidationLevel ?? "strict") != (original.ValidationLevel ?? "strict")) { mod.Add("validationLevel", (ValidationLevel ?? "strict")); }
		if((ValidationAction ?? "error") != (original.ValidationAction ?? "error")) { mod.Add("validationAction", (ValidationAction ?? "error")); }
		if(Type == MongoDbCollectionType.CAPPED)
		{
			if(CappedSize != original.CappedSize) { mod.Add("cappedSize", _MongoDbDefinitions._Number(CappedSize ?? 0)); }
			if(CappedMax != original.CappedMax) { mod.Add("cappedMax", _MongoDbDefinitions._Number(CappedMax ?? 0)); }
		}
		if((Type is MongoDbCollectionType.TIME_SERIES or MongoDbCollectionType.CLUSTERED) && (ExpireAfterSeconds != original.ExpireAfterSeconds))
		{
			mod.Add("expireAfterSeconds", ((ExpireAfterSeconds is long expire) ? _MongoDbDefinitions._Number(expire) : "off"));
		}
		if(mod.ElementCount > 1) { rval.Add(db + ".runCommand(" + _MongoDbDefinitions._Write(mod) + ")"); }

		if((Type == MongoDbCollectionType.TIME_SERIES) && ((Granularity ?? "seconds") != (original.Granularity ?? "seconds")))
		{
			rval.Add(db + ".runCommand(" + _MongoDbDefinitions._Write(new BsonDocument { { "collMod", original.Name }, { "timeseries", new BsonDocument("granularity", (Granularity ?? "seconds")) } }) + ")");
		}
		if(Name != original.Name) { rval.Add(original.QualifiedName + ".renameCollection(" + MongoDbLanguage._Quote(Name) + ")"); }
		return rval;
	}
}
