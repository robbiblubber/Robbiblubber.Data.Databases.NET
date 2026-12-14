namespace Robbiblubber.Data.Databases.MongoDb;

using System.Text.RegularExpressions;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class gives access to the files of a GridFS bucket of a database: it lists, uploads, downloads, renames and
///          deletes them.</summary>
/// <remarks><para>A bucket consists of the collections <c>&lt;bucket&gt;.files</c> and <c>&lt;bucket&gt;.chunks</c>; the default
///          bucket is <c>fs</c>. The bucket is created by the first upload.</para>
///          <para>Uploads and downloads run on a connection of their own, the other methods on the catalog connection. A file
///          that has been begun by a download is deleted when the download fails or is cancelled; an upload that fails leaves
///          no file in the bucket.</para></remarks>
public sealed class MongoDbGridFSBucket
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the default bucket.</summary>
	public const string DEFAULT_BUCKET = MongoDbGridFS.DEFAULT_BUCKET;

	/// <summary>Default number of files that <see cref="ListAsync"/> returns.</summary>
	public const int DEFAULT_LIMIT = 1000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ending of the collection of the file documents.</summary>
	private const string _FILES = ".files";

	/// <summary>Ending of the collection of the chunks.</summary>
	private const string _CHUNKS = ".chunks";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="bucket">Bucket.</param>
	/// <exception cref="ArgumentException">Thrown when a name is NULL or empty.</exception>
	public MongoDbGridFSBucket(string database, string bucket = DEFAULT_BUCKET)
	{
		ArgumentException.ThrowIfNullOrEmpty(database);
		ArgumentException.ThrowIfNullOrEmpty(bucket);

		Database = database;
		Bucket = bucket;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the bucket.</summary>
	public string Bucket
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs a function with the bucket on the catalog connection.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="catalog">Catalog.</param>
	/// <param name="function">Function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	private Task<T> _UseAsync<T>(ICatalog catalog, Func<MongoDbGridFS, CancellationToken, Task<T>> function, CancellationToken cancellationToken)
	{
		return _MongoDbDefinitions._Catalog(catalog).UseConnectionAsync((m, n) => function(new MongoDbGridFS((MongoDbConnection) m, Bucket, Database), n), cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the buckets of a database.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names of the buckets in order: the collections <c>&lt;bucket&gt;.files</c> without the ending.</returns>
	public static async Task<IReadOnlyList<string>> GetBucketsAsync(ICatalog catalog, string database, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(database);

		return await _MongoDbDefinitions._Catalog(catalog).UseConnectionAsync<IReadOnlyList<string>>(async (m, n) =>
		{
			List<BsonDocument> list = await MongoDbCatalog._ListCollectionsAsync(m, database, null, n).ConfigureAwait(false);
			return list.Select(x => MongoDbCatalog._String(x, "name") ?? string.Empty)
					   .Where(x => (x.Length > _FILES.Length) && x.EndsWith(_FILES, StringComparison.Ordinal))
					   .Select(x => x[..^_FILES.Length]).Order(StringComparer.Ordinal).ToList();
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the bucket of a collection.</summary>
	/// <param name="collection">Collection.</param>
	/// <returns>Returns the bucket if the collection is <c>&lt;bucket&gt;.files</c> or <c>&lt;bucket&gt;.chunks</c>, otherwise
	///          NULL.</returns>
	public static string? GetBucket(string? collection)
	{
		if(collection is null) { return null; }
		foreach(string i in (string[]) [_FILES, _CHUNKS])
		{
			if((collection.Length > i.Length) && collection.EndsWith(i, StringComparison.Ordinal)) { return collection[..^i.Length]; }
		}
		return null;
	}


	/// <summary>Checks the name of a bucket.</summary>
	/// <param name="bucket">Bucket.</param>
	/// <returns>Returns an error message, NULL if the name is valid.</returns>
	public static string? GetBucketError(string? bucket)
	{
		if(string.IsNullOrWhiteSpace(bucket)) { return "mongodb:gridfs.error.nobucket".LookUp("Enter the name of the bucket."); }
		return _MongoDbDefinitions._GetNameError(bucket + _FILES);
	}


	/// <summary>Checks metadata.</summary>
	/// <param name="metadata">Metadata: a document in the shell syntax, NULL or empty for none.</param>
	/// <returns>Returns an error message, NULL if the metadata are valid.</returns>
	public static string? GetMetadataError(string? metadata)
	{
		string? rval = null;
		_MongoDbDefinitions._ParseDocument(metadata, "mongodb:gridfs.metadata.name".LookUp("The metadata"), ref rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lists the files of the bucket by name and upload date.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="filter">Part of the file names, case-insensitive; NULL or empty for all files.</param>
	/// <param name="limit">Maximum number of files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the files, empty if the bucket does not exist.</returns>
	public Task<IReadOnlyList<MongoDbGridFSFile>> ListAsync(ICatalog catalog, string? filter = null, int limit = DEFAULT_LIMIT, CancellationToken cancellationToken = default)
	{
		BsonDocument? f = (string.IsNullOrWhiteSpace(filter) ? null : new BsonDocument("filename", new BsonRegularExpression(Regex.Escape(filter.Trim()), "i")));

		return _UseAsync<IReadOnlyList<MongoDbGridFSFile>>(catalog, async (m, n) =>
		{
			IAsyncCursor<BsonDocument> c = await m.FindAsync(f, null, Math.Max(limit, 1), n).ConfigureAwait(false);
			return (await c.ToListAsync(n).ConfigureAwait(false)).Select(x => new MongoDbGridFSFile(x)).ToList();
		}, cancellationToken);
	}


	/// <summary>Uploads a file.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="file">Local file.</param>
	/// <param name="filename">Name in the bucket, NULL or empty for the name of the local file.</param>
	/// <param name="metadata">Metadata: a document in the shell syntax, NULL or empty for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the uploaded file.</returns>
	/// <exception cref="ArgumentException">Thrown when the metadata are no document.</exception>
	public async Task<MongoDbGridFSFile> UploadAsync(ICatalog catalog, string file, string? filename = null, string? metadata = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(file);
		if(GetMetadataError(metadata) is string error) { throw new ArgumentException(error, nameof(metadata)); }

		string? ignored = null;
		BsonDocument? meta = _MongoDbDefinitions._ParseDocument(metadata, string.Empty, ref ignored);
		string name = (string.IsNullOrWhiteSpace(filename) ? Path.GetFileName(file) : filename.Trim());

		return await _MongoDbTransfer._UseConnectionAsync(catalog, async (m, n) =>
		{
			MongoDbGridFS fs = new(m, Bucket, Database);
			BsonValue id;
			FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
			await using(stream.ConfigureAwait(false))
			{
				id = await fs.UploadAsync(name, stream, meta, null, n).ConfigureAwait(false);
			}
			return new MongoDbGridFSFile((await fs.GetFileAsync(id, n).ConfigureAwait(false)) ?? new BsonDocument { { "_id", id }, { "filename", name } });
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Downloads a file.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="id">Id of the file.</param>
	/// <param name="file">Local file; an existing file is replaced.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public Task DownloadAsync(ICatalog catalog, BsonValue id, string file, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(id);
		ArgumentException.ThrowIfNullOrEmpty(file);

		return _MongoDbTransfer._UseConnectionAsync(catalog, async (m, n) =>
		{
			MongoDbGridFS fs = new(m, Bucket, Database);
			bool done = false;
			try
			{
				FileStream stream = new(file, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
				await using(stream.ConfigureAwait(false))
				{
					await fs.DownloadAsync(id, stream, n).ConfigureAwait(false);
				}
				done = true;
				return true;
			}
			finally
			{
				if(!done) { _MongoDbTransfer._TryDelete(file); }
			}
		}, cancellationToken);
	}


	/// <summary>Renames a file.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="id">Id of the file.</param>
	/// <param name="filename">New name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public Task RenameAsync(ICatalog catalog, BsonValue id, string filename, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(id);
		ArgumentException.ThrowIfNullOrWhiteSpace(filename);

		return _UseAsync(catalog, async (m, n) =>
		{
			await m.RenameAsync(id, filename.Trim(), n).ConfigureAwait(false);
			return true;
		}, cancellationToken);
	}


	/// <summary>Deletes files with their chunks.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="ids">Ids of the files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of deleted files.</returns>
	public Task<int> DeleteAsync(ICatalog catalog, IEnumerable<BsonValue> ids, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(ids);
		List<BsonValue> list = ids.ToList();

		return _UseAsync(catalog, async (m, n) =>
		{
			int rval = 0;
			foreach(BsonValue i in list)
			{
				await m.DeleteAsync(i, n).ConfigureAwait(false);
				rval++;
			}
			return rval;
		}, cancellationToken);
	}
}
