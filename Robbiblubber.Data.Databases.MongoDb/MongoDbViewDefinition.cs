namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class describes a MongoDB view, for the view editor.</summary>
/// <remarks><para>A view reads a collection or another view (the source) through an aggregation pipeline. A new view is created
///          with <c>createView</c>. A change of the source or the pipeline is written with <c>collMod</c>; a renamed view or
///          a changed collation drops the view and creates it again, because MongoDB cannot rename views or change their
///          collation.</para>
///          <para>The pipeline and the collation are texts in the shell syntax.</para></remarks>
public sealed class MongoDbViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public MongoDbViewDefinition(string database, string name)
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


	/// <summary>Gets or sets the collection or view the view reads.</summary>
	public string Source
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the pipeline as an array in the shell syntax, for example <c>[{ $match: { age: { $gte: 18 } } }]</c>.</summary>
	public string Pipeline
	{
		get; set;
	} = "[]";


	/// <summary>Gets or sets the collation as a document in the shell syntax, NULL for none.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the collections and views of the database, for the choice of the source.</summary>
	public IReadOnlyList<string> Sources
	{
		get; set;
	} = [];


	/// <summary>Gets why the view can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the expression of the view, for example <c>db.getSiblingDB("shop").adults</c>.</summary>
	public string QualifiedName
	{
		get { return _MongoDbDefinitions._Collection(Database, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a view.</summary>
	/// <param name="catalog">Catalog of the MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of the view, NULL for a definition without name for a new view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no view of that name. It holds the collections and views of the database
	///          (<see cref="Sources"/>).</returns>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public static async Task<MongoDbViewDefinition?> LoadAsync(ICatalog catalog, string database, string? name, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		List<BsonDocument> infos = await c.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database, null, n), cancellationToken).ConfigureAwait(false);
		List<string> sources = infos.Select(m => (MongoDbCatalog._String(m, "name") ?? string.Empty))
									.Where(m => (m.Length > 0) && (!m.StartsWith("system.", StringComparison.Ordinal))).ToList();
		if(name is null) { return new(database, string.Empty) { Sources = sources }; }

		BsonDocument? info = infos.FirstOrDefault(m => (MongoDbCatalog._String(m, "name") == name) && (MongoDbCatalog._String(m, "type") == "view"));
		if(info is null) { return null; }

		MongoDbViewDefinition rval = _FromInfo(database, info);
		rval.Sources = sources.Where(m => m != name).ToList();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a definition from the answer of <c>listCollections</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="info">Answer for the view.</param>
	/// <returns>Returns the definition.</returns>
	internal static MongoDbViewDefinition _FromInfo(string database, BsonDocument info)
	{
		BsonDocument options = (MongoDbCatalog._Document(info, "options") ?? []);
		MongoDbViewDefinition rval = new(database, (MongoDbCatalog._String(info, "name") ?? string.Empty))
		{
			Source = (MongoDbCatalog._String(options, "viewOn") ?? string.Empty),
			Pipeline = (_MongoDbDefinitions._WriteIndented(options.TryGetValue("pipeline", out BsonValue p) ? p : new BsonArray()) ?? "[]"),
			Collation = _MongoDbDefinitions._WriteIndented(MongoDbCatalog._Document(options, "collation"))
		};
		if(MongoDbCatalog._IsSystemDatabase(database))
		{
			rval.ReadOnlyReason = "mongodb:editor.readonly.system".LookUp("System collections are maintained by MongoDB and cannot be changed here.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates the view.</summary>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement()
	{
		string? error = null;
		BsonArray pipeline = (_MongoDbDefinitions._ParseArray(Pipeline, string.Empty, ref error) ?? []);
		BsonDocument? collation = _MongoDbDefinitions._ParseDocument(Collation, string.Empty, ref error);

		string rval = _MongoDbDefinitions._Database(Database) + ".createView(" + MongoDbLanguage._Quote(Name) + ", " + MongoDbLanguage._Quote(Source) + ", " +
					  _MongoDbDefinitions._Write(pipeline);
		if(collation is not null) { rval += ", " + _MongoDbDefinitions._Write(new BsonDocument("collation", collation)); }
		return rval + ")";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbViewDefinition Clone()
	{
		return (MongoDbViewDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MongoDbViewDefinition? original)
	{
		if(_MongoDbDefinitions._GetNameError(Name) is string nameError) { return nameError; }
		if(string.IsNullOrWhiteSpace(Source)) { return "mongodb:view.error.source".LookUp("Choose the collection or view the view reads."); }
		if(Source == Name) { return "mongodb:view.error.self".LookUp("A view cannot read itself."); }

		string? rval = null;
		if(string.IsNullOrWhiteSpace(Pipeline)) { return "mongodb:view.error.pipeline".LookUp("Enter the pipeline, [] for all documents."); }
		_MongoDbDefinitions._ParseArray(Pipeline, "mongodb:view.pipeline.name".LookUp("The pipeline"), ref rval);
		_MongoDbDefinitions._ParseDocument(Collation, "mongodb:view.collation.name".LookUp("The collation"), ref rval);
		return rval;
	}


	/// <summary>Gets the statements that create the view or change it.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements; empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(MongoDbViewDefinition? original)
	{
		if(original is null) { return [_GetCreateStatement()]; }

		if((Name != original.Name) || (!_MongoDbDefinitions._SameValue(Collation, original.Collation)))
		{
			return [original.QualifiedName + ".drop()", _GetCreateStatement()];
		}
		if((Source == original.Source) && _MongoDbDefinitions._SameValue(Pipeline, original.Pipeline)) { return []; }

		string? error = null;
		BsonDocument mod = new() { { "collMod", Name }, { "viewOn", Source }, { "pipeline", (_MongoDbDefinitions._ParseArray(Pipeline, string.Empty, ref error) ?? []) } };
		return [_MongoDbDefinitions._Database(Database) + ".runCommand(" + _MongoDbDefinitions._Write(mod) + ")"];
	}
}
