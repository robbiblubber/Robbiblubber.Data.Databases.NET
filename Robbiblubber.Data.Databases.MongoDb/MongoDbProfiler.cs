namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class holds the settings of the profiler of a MongoDB database, changes them and reads its entries
///          (<c>system.profile</c>).</summary>
/// <remarks><para>Levels: 0 is off, 1 records operations that take longer than <see cref="SlowMs"/>, 2 records all operations.
///          <see cref="SampleRate"/> is the share of the slow operations that are recorded. The settings apply to the server the
///          connection uses, on a replica set the primary, and are lost when it restarts.</para>
///          <para>A <c>mongos</c> has no profiler: its settings only decide which operations it writes to its log, and there is
///          no <c>system.profile</c> to read; <see cref="IsRouter"/> is then TRUE. Changing the settings needs the action
///          <c>enableProfiler</c> (role <c>dbAdmin</c>).</para></remarks>
public sealed class MongoDbProfiler
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of entries that are read by default.</summary>
	public const int DEFAULT_LIMIT = 200;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	private MongoDbProfiler(string database)
	{
		Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the settings of the profiler of a database (<c>profile: -1</c>).</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the settings.</returns>
	public static async Task<MongoDbProfiler> LoadAsync(ICatalog catalog, string database, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			BsonDocument answer = await MongoDbCatalog._RunAsync(m, database, new BsonDocument("profile", -1), n).ConfigureAwait(false);
			BsonDocument hello = await MongoDbCatalog._RunAsync(m, "admin", new BsonDocument("hello", 1), n).ConfigureAwait(false);

			MongoDbProfiler rval = new(database)
			{
				Level = (int) (MongoDbCatalog._Long(answer, "was") ?? 0),
				SlowMs = (MongoDbCatalog._Long(answer, "slowms") ?? 100),
				SampleRate = ((answer.TryGetValue("sampleRate", out BsonValue r) && r.IsNumeric) ? r.ToDouble() : 1.0),
				Filter = _MongoDbDefinitions._WriteIndented(MongoDbCatalog._Document(answer, "filter")),
				IsRouter = (MongoDbCatalog._String(hello, "msg") == "isdbgrid")
			};
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the level: 0 off, 1 slow operations, 2 all operations.</summary>
	public int Level
	{
		get; set;
	}


	/// <summary>Gets or sets the time in milliseconds from which an operation is slow.</summary>
	public long SlowMs
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets the share of the slow operations that are recorded, from 0 to 1.</summary>
	public double SampleRate
	{
		get; set;
	} = 1.0;


	/// <summary>Gets the filter of the operations that are recorded, a document in the shell syntax; NULL for none. It is set
	///          in the shell and kept by the editor.</summary>
	public string? Filter
	{
		get; private set;
	}


	/// <summary>Gets if the server is a <c>mongos</c>, which has no profiler.</summary>
	public bool IsRouter
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the settings.</summary>
	/// <returns>Returns the copy.</returns>
	public MongoDbProfiler Clone()
	{
		return (MongoDbProfiler) MemberwiseClone();
	}


	/// <summary>Checks the settings.</summary>
	/// <returns>Returns an error message, NULL if they are valid.</returns>
	public string? GetError()
	{
		if((Level < 0) || (Level > 2)) { return "mongodb:profiler.error.level".LookUp("The level is 0, 1 or 2."); }
		if(SlowMs < 0) { return "mongodb:profiler.error.slowms".LookUp("The time of slow operations must not be negative."); }
		if(double.IsNaN(SampleRate) || (SampleRate < 0) || (SampleRate > 1)) { return "mongodb:profiler.error.samplerate".LookUp("The sample rate is a number from 0 to 1."); }
		return null;
	}


	/// <summary>Gets the statement that applies the settings.</summary>
	/// <returns>Returns the statement (<c>db.getSiblingDB("shop").setProfilingLevel(1, { slowms: 100, sampleRate: 1 })</c>).</returns>
	public string GetStatement()
	{
		BsonDocument options = new() { { "slowms", _MongoDbDefinitions._Number(SlowMs) }, { "sampleRate", SampleRate } };
		return (_MongoDbDefinitions._Database(Database) + ".setProfilingLevel(" + Level.ToString(CultureInfo.InvariantCulture) + ", " + _MongoDbDefinitions._Write(options) + ")");
	}


	/// <summary>Applies the settings (<c>profile</c>).</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="ArgumentException">Thrown when the settings are not valid.</exception>
	public async Task ApplyAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		if(GetError() is string error) { throw new ArgumentException(error); }

		BsonDocument command = new() { { "profile", Level }, { "slowms", _MongoDbDefinitions._Number(SlowMs) }, { "sampleRate", SampleRate } };
		await c.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, Database, command, n), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the entries of the profiler, the newest first.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="limit">Maximum number of entries.</param>
	/// <param name="minMilliseconds">Shortest duration of the entries, 0 for all.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the entries, empty if there are none or the server is a <c>mongos</c>.</returns>
	public async Task<IReadOnlyList<MongoDbProfileEntry>> ReadAsync(ICatalog catalog, int limit = DEFAULT_LIMIT, long minMilliseconds = 0, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		if(IsRouter) { return []; }

		return await c.UseConnectionAsync<IReadOnlyList<MongoDbProfileEntry>>(async (m, n) =>
		{
			IMongoCollection<BsonDocument> profile = ((MongoDbConnection) m).Client.GetDatabase(Database).GetCollection<BsonDocument>("system.profile");
			FilterDefinition<BsonDocument> filter = ((minMilliseconds > 0) ? new BsonDocument("millis", new BsonDocument("$gte", minMilliseconds)) : new BsonDocument());
			List<BsonDocument> docs = await profile.Find(filter).Sort(new BsonDocument("ts", -1)).Limit(Math.Max(limit, 1)).ToListAsync(n).ConfigureAwait(false);
			return docs.Select(x => new MongoDbProfileEntry(x)).ToList();
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Removes the entries of the profiler: it is turned off, <c>system.profile</c> is dropped, and the profiler is turned
	///          on again at its level.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public async Task ClearAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		if(IsRouter) { return; }

		MongoDbProfiler current = await LoadAsync(catalog, Database, cancellationToken).ConfigureAwait(false);
		await c.UseConnectionAsync(async (m, n) =>
		{
			IMongoDatabase db = ((MongoDbConnection) m).Client.GetDatabase(Database);
			if(current.Level != 0) { await db.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 0), cancellationToken: n).ConfigureAwait(false); }
			try
			{
				await db.DropCollectionAsync("system.profile", n).ConfigureAwait(false);
			}
			finally
			{
				if(current.Level != 0) { await db.RunCommandAsync<BsonDocument>(new BsonDocument("profile", current.Level), cancellationToken: n).ConfigureAwait(false); }
			}
			return true;
		}, cancellationToken).ConfigureAwait(false);
	}
}
