namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;



/// <summary>This class holds a snapshot of the statistics of a MongoDB database: <c>dbStats</c>, and the sizes of its collections
///          (<c>$collStats</c>) and the sizes and use of their indexes (<c>$indexStats</c>).</summary>
/// <remarks><para>Views and system collections are left out. Reading the statistics needs the actions <c>dbStats</c>,
///          <c>collStats</c> and <c>indexStats</c> (role <c>dbAdmin</c> or <c>clusterMonitor</c>); a collection whose statistics
///          cannot be read keeps the error in <see cref="MongoDbCollectionStatistics.Error"/>.</para>
///          <para>On a sharded cluster, the values of the shards are added up.</para></remarks>
public sealed class MongoDbStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="time">Time of the snapshot.</param>
	/// <param name="stats">Answer of <c>dbStats</c>.</param>
	/// <param name="collections">Collections.</param>
	/// <param name="indexes">Indexes.</param>
	private MongoDbStatistics(string database, DateTime time, BsonDocument stats, IReadOnlyList<MongoDbCollectionStatistics> collections, IReadOnlyList<MongoDbIndexStatistics> indexes)
	{
		Database = database;
		Time = time;
		Collections = collections;
		Indexes = indexes;

		CollectionCount = (MongoDbCatalog._Long(stats, "collections") ?? 0);
		ViewCount = (MongoDbCatalog._Long(stats, "views") ?? 0);
		DocumentCount = (MongoDbCatalog._Long(stats, "objects") ?? 0);
		DataSize = (MongoDbCatalog._Long(stats, "dataSize") ?? 0);
		StorageSize = (MongoDbCatalog._Long(stats, "storageSize") ?? 0);
		IndexSize = (MongoDbCatalog._Long(stats, "indexSize") ?? 0);
		FileSystemUsed = MongoDbCatalog._Long(stats, "fsUsedSize");
		FileSystemTotal = MongoDbCatalog._Long(stats, "fsTotalSize");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics of a collection and its indexes.</summary>
	/// <param name="db">Database.</param>
	/// <param name="collection">Statistics to fill.</param>
	/// <param name="indexes">Receives the indexes.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _ReadAsync(IMongoDatabase db, MongoDbCollectionStatistics collection, List<MongoDbIndexStatistics> indexes, CancellationToken cancellationToken)
	{
		IMongoCollection<BsonDocument> c = db.GetCollection<BsonDocument>(collection.Name);
		BsonDocument[] stats = [new BsonDocument("$collStats", new BsonDocument("storageStats", new BsonDocument("scale", 1)))];
		Dictionary<string, MongoDbIndexStatistics> byName = new(StringComparer.Ordinal);
		List<string> shards = [];

		MongoDbIndexStatistics index(string name)
		{
			if(!byName.TryGetValue(name, out MongoDbIndexStatistics? rval)) { byName.Add(name, rval = new(collection.Name, name, string.Empty)); }
			return rval;
		}

		foreach(BsonDocument i in await (await c.AggregateAsync<BsonDocument>(stats, cancellationToken: cancellationToken).ConfigureAwait(false)).ToListAsync(cancellationToken).ConfigureAwait(false))
		{
			if(MongoDbCatalog._String(i, "shard") is string shard) { shards.Add(shard); }
			BsonDocument s = (MongoDbCatalog._Document(i, "storageStats") ?? []);

			collection.Count += (MongoDbCatalog._Long(s, "count") ?? 0);
			collection.Size += (MongoDbCatalog._Long(s, "size") ?? 0);
			collection.StorageSize += (MongoDbCatalog._Long(s, "storageSize") ?? 0);
			collection.FreeStorageSize += (MongoDbCatalog._Long(s, "freeStorageSize") ?? 0);
			collection.IndexSize += (MongoDbCatalog._Long(s, "totalIndexSize") ?? 0);
			collection.IndexCount = Math.Max(collection.IndexCount, (int) (MongoDbCatalog._Long(s, "nindexes") ?? 0));
			collection.IsCapped |= _MongoDbDefinitions._Bool(s, "capped");
			foreach(BsonElement j in (MongoDbCatalog._Document(s, "indexSizes") ?? []))
			{
				if(j.Value.IsNumeric) { MongoDbIndexStatistics x = index(j.Name); x.Size = ((x.Size ?? 0) + j.Value.ToInt64()); }
			}
		}
		collection.Shards = shards.Distinct().Order(StringComparer.Ordinal).ToList();

		if(collection.Kind == MongoDbKinds.Collection)
		{
			BsonDocument[] usage = [new BsonDocument("$indexStats", new BsonDocument())];
			foreach(BsonDocument i in await (await c.AggregateAsync<BsonDocument>(usage, cancellationToken: cancellationToken).ConfigureAwait(false)).ToListAsync(cancellationToken).ConfigureAwait(false))
			{
				if(MongoDbCatalog._String(i, "name") is not string name) { continue; }

				MongoDbIndexStatistics x = index(name);
				if(MongoDbCatalog._Document(i, "key") is BsonDocument key) { x.Keys = _MongoDbShellWriter.Write(key); }

				BsonDocument? accesses = MongoDbCatalog._Document(i, "accesses");
				if(MongoDbCatalog._Long(accesses, "ops") is long ops) { x.Accesses = ((x.Accesses ?? 0) + ops); }
				if((accesses is not null) && accesses.TryGetValue("since", out BsonValue since) && since.IsValidDateTime)
				{
					DateTime t = since.ToUniversalTime().ToLocalTime();
					if((x.Since is null) || (t < x.Since)) { x.Since = t; }
				}
			}
		}
		indexes.AddRange(byName.Values.OrderBy(m => m.Name, StringComparer.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the statistics of a database.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the snapshot.</returns>
	public static async Task<MongoDbStatistics> LoadAsync(ICatalog catalog, string database, CancellationToken cancellationToken = default)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(database);

		DateTime time = DateTime.Now;
		return await c.UseConnectionAsync(async (m, n) =>
		{
			IMongoDatabase db = ((MongoDbConnection) m).Client.GetDatabase(database);
			BsonDocument stats = await db.RunCommandAsync<BsonDocument>(new BsonDocument("dbStats", 1), cancellationToken: n).ConfigureAwait(false);

			List<MongoDbCollectionStatistics> collections = [];
			List<MongoDbIndexStatistics> indexes = [];
			foreach(BsonDocument i in await MongoDbCatalog._ListCollectionsAsync(m, database, null, n).ConfigureAwait(false))
			{
				string name = (MongoDbCatalog._String(i, "name") ?? string.Empty);
				string type = (MongoDbCatalog._String(i, "type") ?? "collection");
				if((name.Length == 0) || name.StartsWith("system.", StringComparison.Ordinal) || ((type != "collection") && (type != "timeseries"))) { continue; }

				MongoDbCollectionStatistics s = new(name, ((type == "timeseries") ? MongoDbKinds.TimeSeries : MongoDbKinds.Collection));
				try
				{
					await _ReadAsync(db, s, indexes, n).ConfigureAwait(false);
				}
				catch(MongoException ex) { s.Error = ex.Message; }
				collections.Add(s);
			}

			return new MongoDbStatistics(database, time, stats, collections.OrderByDescending(x => x.TotalSize).ThenBy(x => x.Name, StringComparer.Ordinal).ToList(),
										 indexes.OrderByDescending(x => x.Size ?? 0).ThenBy(x => x.Collection, StringComparer.Ordinal).ThenBy(x => x.Name, StringComparer.Ordinal).ToList());
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Formats a size in bytes.</summary>
	/// <param name="bytes">Size in bytes.</param>
	/// <returns>Returns the size in bytes, KB, MB, GB or TB, with one decimal from KB on.</returns>
	public static string FormatSize(long bytes)
	{
		string[] units = ["KB", "MB", "GB", "TB"];
		if(Math.Abs(bytes) < 1024) { return (bytes.ToString("N0", CultureInfo.CurrentCulture) + " B"); }

		double v = bytes;
		int u = -1;
		while((Math.Abs(v) >= 1024) && (u < (units.Length - 1))) { v /= 1024; u++; }
		return (v.ToString("N1", CultureInfo.CurrentCulture) + " " + units[u]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the local time of the snapshot.</summary>
	public DateTime Time
	{
		get;
	}


	/// <summary>Gets the collections, the largest first.</summary>
	public IReadOnlyList<MongoDbCollectionStatistics> Collections
	{
		get;
	}


	/// <summary>Gets the indexes of the collections, the largest first.</summary>
	public IReadOnlyList<MongoDbIndexStatistics> Indexes
	{
		get;
	}


	/// <summary>Gets the number of collections (<c>dbStats</c>), system collections included.</summary>
	public long CollectionCount
	{
		get;
	}


	/// <summary>Gets the number of views.</summary>
	public long ViewCount
	{
		get;
	}


	/// <summary>Gets the number of documents.</summary>
	public long DocumentCount
	{
		get;
	}


	/// <summary>Gets the size of the documents in bytes, uncompressed.</summary>
	public long DataSize
	{
		get;
	}


	/// <summary>Gets the size of the documents on disk in bytes.</summary>
	public long StorageSize
	{
		get;
	}


	/// <summary>Gets the size of the indexes on disk in bytes.</summary>
	public long IndexSize
	{
		get;
	}


	/// <summary>Gets the size on disk in bytes: documents and indexes.</summary>
	public long TotalSize
	{
		get { return (StorageSize + IndexSize); }
	}


	/// <summary>Gets the used space of the file system of the data in bytes, NULL if it is not known.</summary>
	public long? FileSystemUsed
	{
		get;
	}


	/// <summary>Gets the size of the file system of the data in bytes, NULL if it is not known.</summary>
	public long? FileSystemTotal
	{
		get;
	}


	/// <summary>Gets the number of indexes that have not been used (<see cref="MongoDbIndexStatistics.IsUnused"/>).</summary>
	public int UnusedCount
	{
		get { return Indexes.Count(m => m.IsUnused); }
	}
}
