namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class holds a snapshot of the operations of a MongoDB server (<c>$currentOp</c>) and kills operations
///          (<c>killOp</c>).</summary>
/// <remarks><para>The snapshot is read on the catalog connection; its own <c>$currentOp</c> is left out. Reading the operations of
///          other users needs the action <c>inprog</c> (role <c>clusterMonitor</c>); without it, only the own operations can be
///          read. Killing operations of other users needs <c>killop</c> (role <c>hostManager</c>).</para>
///          <para>A filter is a document in the shell syntax that is applied to the documents of <c>$currentOp</c>, for example
///          <c>{ secs_running: { $gte: 5 } }</c> or <c>{ ns: { $regex: "^shop\\." } }</c>.</para></remarks>
public sealed class MongoDbActivity
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Comment of the own <c>$currentOp</c>, which is left out.</summary>
	private const string _COMMENT = "rqoon:currentOp";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="operations">Operations.</param>
	private MongoDbActivity(DateTime time, IReadOnlyList<MongoDbOperation> operations)
	{
		Time = time;
		Operations = operations;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks a filter.</summary>
	/// <param name="filter">Filter: a document in the shell syntax, NULL or empty for none.</param>
	/// <returns>Returns an error message, NULL if the filter is valid.</returns>
	public static string? GetFilterError(string? filter)
	{
		string? rval = null;
		_MongoDbDefinitions._ParseDocument(filter, "mongodb:activity.filter.name".LookUp("The filter"), ref rval);
		return rval;
	}


	/// <summary>Reads the operations of the server.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="idle">Determines if idle connections and sessions are read, not only running operations.</param>
	/// <param name="own">Determines if only the operations of the users of the connection are read.</param>
	/// <param name="system">Determines if internal operations of the server are read.</param>
	/// <param name="filter">Filter: a document in the shell syntax, NULL or empty for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot.</returns>
	/// <exception cref="FormatException">Thrown when the filter is no document.</exception>
	public static async Task<MongoDbActivity> LoadAsync(ICatalog catalog, bool idle = false, bool own = false, bool system = false, string? filter = null,
														CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		if(GetFilterError(filter) is string error) { throw new FormatException(error); }

		string? ignored = null;
		BsonDocument? match = _MongoDbDefinitions._ParseDocument(filter, string.Empty, ref ignored);
		BsonDocument options = new() { { "allUsers", (!own) }, { "idleConnections", idle }, { "idleSessions", idle }, { "localOps", false } };
		List<BsonDocument> pipeline = [new BsonDocument("$currentOp", options), new BsonDocument("$match", new BsonDocument("command.comment", new BsonDocument("$ne", _COMMENT)))];
		if(match is not null) { pipeline.Add(new BsonDocument("$match", match)); }

		DateTime time = DateTime.Now;
		List<BsonDocument> docs = await c.UseConnectionAsync(async (m, n) =>
		{
			IMongoDatabase admin = ((MongoDbConnection) m).Client.GetDatabase("admin");
			IAsyncCursor<BsonDocument> cursor = await admin.AggregateAsync<BsonDocument>(pipeline, new AggregateOptions() { Comment = _COMMENT }, n).ConfigureAwait(false);
			return await cursor.ToListAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);

		List<MongoDbOperation> operations = docs.Select(m => new MongoDbOperation(m)).Where(m => system || (!m.IsSystem))
												.OrderByDescending(m => m.IsActive).ThenByDescending(m => m.Duration ?? TimeSpan.Zero)
												.ThenBy(m => m.ConnectionId ?? long.MaxValue).ToList();
		return new MongoDbActivity(time, operations);
	}


	/// <summary>Gets the statement that kills an operation.</summary>
	/// <param name="opid">Operation ID.</param>
	/// <returns>Returns the statement (<c>db.getSiblingDB("admin").killOp(…)</c>).</returns>
	public static string GetKillStatement(BsonValue opid)
	{
		ArgumentNullException.ThrowIfNull(opid);
		return (_MongoDbDefinitions._Database("admin") + ".killOp(" + _MongoDbShellWriter.Write(opid) + ")");
	}


	/// <summary>Kills an operation (<c>killOp</c>); the server ends it at the next point where it can be interrupted.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="opid">Operation ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>The server throws an error if the user may not kill the operation; an operation that has ended already is no
	///          error.</remarks>
	public static async Task KillAsync(ICatalog catalog, BsonValue opid, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(opid);

		BsonDocument command = new() { { "killOp", 1 }, { "op", opid } };
		await c.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, "admin", command, n), cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the operations: the running ones first, the longest first; then the idle ones by connection.</summary>
	public IReadOnlyList<MongoDbOperation> Operations
	{
		get;
	}


	/// <summary>Gets the number of running operations.</summary>
	public int ActiveCount
	{
		get { return Operations.Count(m => m.IsActive); }
	}


	/// <summary>Gets the number of operations that wait for a lock.</summary>
	public int WaitingCount
	{
		get { return Operations.Count(m => m.IsWaitingForLock); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an operation.</summary>
	/// <param name="opid">Operation ID as a text.</param>
	/// <returns>Returns the operation, NULL if it is not in the snapshot.</returns>
	public MongoDbOperation? GetOperation(string opid)
	{
		return Operations.FirstOrDefault(m => (m.Opid is not null) && (m.OpidText == opid));
	}
}
