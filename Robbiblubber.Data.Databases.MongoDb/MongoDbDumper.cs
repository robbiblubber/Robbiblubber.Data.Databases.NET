namespace Robbiblubber.Data.Databases.MongoDb;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class dumps a database into a directory and restores it, in the layout of <c>mongodump</c> and
///          <c>mongorestore</c>.</summary>
/// <remarks><para>A dump writes <c>&lt;directory&gt;/&lt;database&gt;</c> with a <c>.bson</c> file of the documents and a
///          <c>.metadata.json</c> file of the options and indexes for each collection, time series and view, optionally
///          compressed with gzip (<c>.gz</c>). System collections, users and roles are not dumped.</para>
///          <para>A restore reads the directory of the database of a dump or its parent (see <see cref="FindDumpDirectory"/>),
///          also dumps of <c>mongodump</c> into another database. It creates the collections with their options and indexes,
///          inserts the documents and creates the views last; existing documents with the same id are counted as failures,
///          unless the collections are dropped first.</para>
///          <para>Both run on a connection of their own.</para></remarks>
public sealed class MongoDbDumper
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Endings of the files of a dump.</summary>
	private static readonly string[] _Endings = [".metadata.json", ".metadata.json.gz", ".bson", ".bson.gz"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <exception cref="ArgumentException">Thrown when the database is NULL or empty.</exception>
	public MongoDbDumper(string database)
	{
		ArgumentException.ThrowIfNullOrEmpty(database);
		Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the collections, time series and views that are dumped or restored; NULL or empty for all.</summary>
	public IList<string>? Collections
	{
		get; set;
	}


	/// <summary>Gets or sets if the files of a dump are compressed with gzip.</summary>
	public bool Gzip
	{
		get; set;
	}


	/// <summary>Gets or sets if a restore drops each collection before it is restored.</summary>
	public bool Drop
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the collection of a file of a dump.</summary>
	/// <param name="file">File name.</param>
	/// <returns>Returns the name, NULL if the file is no file of a dump.</returns>
	private static string? _GetName(string file)
	{
		foreach(string i in _Endings)
		{
			if(file.EndsWith(i, StringComparison.Ordinal)) { return file[..^i.Length]; }
		}
		return null;
	}


	/// <summary>Determines if a directory holds a dump of a database.</summary>
	/// <param name="directory">Directory.</param>
	/// <returns>Returns TRUE if the directory holds files of a dump.</returns>
	private static bool _HasDump(string directory)
	{
		return (Directory.Exists(directory) && Directory.EnumerateFiles(directory).Any(m => _GetName(Path.GetFileName(m)) is not null));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the directory of the dump of a database.</summary>
	/// <param name="directory">Directory of the dump of a database or its parent.</param>
	/// <param name="database">Database: in a parent, its subdirectory is used, otherwise the only subdirectory with a dump.</param>
	/// <returns>Returns the directory, NULL if there is no dump.</returns>
	public static string? FindDumpDirectory(string directory, string database)
	{
		ArgumentNullException.ThrowIfNull(directory);

		try
		{
			if(_HasDump(directory)) { return directory; }
			if(!Directory.Exists(directory)) { return null; }

			List<string> subs = Directory.EnumerateDirectories(directory).Where(_HasDump).ToList();
			return (subs.FirstOrDefault(m => Path.GetFileName(m) == database) ?? ((subs.Count == 1) ? subs[0] : null));
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
	}


	/// <summary>Gets the collections, time series and views of the dump of a database.</summary>
	/// <param name="directory">Directory of the dump of a database or its parent (see <see cref="FindDumpDirectory"/>).</param>
	/// <param name="database">Database.</param>
	/// <returns>Returns the names in order, empty if there is no dump; buckets of time series and system collections are left
	///          out.</returns>
	public static IReadOnlyList<string> GetDumpCollections(string directory, string database)
	{
		if(FindDumpDirectory(directory, database) is not string dir) { return []; }

		try
		{
			return Directory.EnumerateFiles(dir).Select(m => _GetName(Path.GetFileName(m))).OfType<string>()
							.Where(m => !m.StartsWith("system.", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Dumps the database into <c>&lt;directory&gt;/&lt;database&gt;</c>.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="directory">Directory; it is created if needed. Files of the same collections are replaced.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one entry per collection, time series and view.</returns>
	public Task<List<MongoDbDumpEntry>> DumpAsync(ICatalog catalog, string directory, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrEmpty(directory);

		return _MongoDbTransfer._UseConnectionAsync(catalog, (m, n) =>
		{
			MongoDbDump dump = new(m, Database) { Collections = ((Collections is { Count: > 0 }) ? Collections : null), Gzip = Gzip };
			return dump.DumpAsync(directory, n);
		}, cancellationToken);
	}


	/// <summary>Restores a dump into the database.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="directory">Directory of the dump of a database or its parent (see <see cref="FindDumpDirectory"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one entry per collection, time series and view.</returns>
	/// <exception cref="DirectoryNotFoundException">Thrown when the directory holds no dump.</exception>
	public Task<List<MongoDbDumpEntry>> RestoreAsync(ICatalog catalog, string directory, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrEmpty(directory);

		string dir = (FindDumpDirectory(directory, Database)
					  ?? throw new DirectoryNotFoundException("mongodb:restore.error.nodump".LookUp("There is no dump in $DIR.", ("DIR", directory))));
		return _MongoDbTransfer._UseConnectionAsync(catalog, (m, n) =>
		{
			MongoDbDump dump = new(m, Database) { Collections = ((Collections is { Count: > 0 }) ? Collections : null), Drop = Drop };
			return dump.RestoreAsync(dir, n);
		}, cancellationToken);
	}
}
