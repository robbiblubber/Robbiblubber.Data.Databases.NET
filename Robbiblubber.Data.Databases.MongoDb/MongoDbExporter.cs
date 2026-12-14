namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class exports the documents of a collection or view into a file: JSON (one document per line or an array), CSV,
///          TSV or BSON.</summary>
/// <remarks><para>The files are those of <c>mongoexport</c> (JSON, CSV, TSV) and the <c>.bson</c> files of <c>mongodump</c>,
///          so they can be read with <c>mongoimport</c> and <c>mongorestore</c> and with <see cref="MongoDbImporter"/>. Texts are
///          written in UTF-8 without BOM and with LF line endings.</para>
///          <para>The fields are dotted paths; for CSV and TSV they are the columns (without fields, the top-level fields of the
///          first document), for JSON they are the projection. The filter and the sort order are documents in the shell syntax.</para>
///          <para>The export runs on a connection of its own, so the catalog stays usable; a file that has been begun is deleted
///          when the export fails or is cancelled.</para></remarks>
public sealed class MongoDbExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection or view.</param>
	/// <exception cref="ArgumentException">Thrown when a name is NULL or empty.</exception>
	public MongoDbExporter(string database, string collection)
	{
		ArgumentException.ThrowIfNullOrEmpty(database);
		ArgumentException.ThrowIfNullOrEmpty(collection);

		Database = database;
		Collection = collection;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the collection or view.</summary>
	public string Collection
	{
		get;
	}


	/// <summary>Gets or sets the format.</summary>
	public MongoDbFileFormat Format
	{
		get; set;
	} = MongoDbFileFormat.JSON;


	/// <summary>Gets or sets the notation of JSON.</summary>
	public MongoDbJsonMode JsonMode
	{
		get; set;
	} = MongoDbJsonMode.RELAXED;


	/// <summary>Gets or sets if JSON is indented; JSON with one document per line is never indented.</summary>
	public bool Pretty
	{
		get; set;
	}


	/// <summary>Gets or sets the fields, separated by commas, NULL or empty for all.</summary>
	public string? Fields
	{
		get; set;
	}


	/// <summary>Gets or sets the filter, a document in the shell syntax, NULL or empty for all documents.</summary>
	public string? Filter
	{
		get; set;
	}


	/// <summary>Gets or sets the sort order, a document in the shell syntax, NULL or empty for the natural order.</summary>
	public string? Sort
	{
		get; set;
	}


	/// <summary>Gets or sets the number of documents that are skipped.</summary>
	public int Skip
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum number of documents, 0 for all.</summary>
	public int Limit
	{
		get; set;
	}


	/// <summary>Gets or sets if CSV and TSV are written without the line of the column names.</summary>
	public bool NoHeaderLine
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the format of a file from its extension.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns the format, NULL if the extension is unknown: <c>.json</c>, <c>.jsonl</c> and <c>.ndjson</c> are
	///          <see cref="MongoDbFileFormat.JSON"/>, <c>.csv</c>, <c>.tsv</c> and <c>.bson</c> the others.</returns>
	public static MongoDbFileFormat? GetFormat(string? file)
	{
		return _MongoDbTransfer._GuessFormat(file);
	}


	/// <summary>Gets the extension of a format.</summary>
	/// <param name="format">Format.</param>
	/// <returns>Returns the extension without dot, for example <c>json</c>.</returns>
	public static string GetExtension(MongoDbFileFormat format)
	{
		return _MongoDbTransfer._GetExtension(format);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the options.</summary>
	/// <returns>Returns an error message, NULL if the options are valid.</returns>
	public string? GetError()
	{
		string? rval = null;
		_MongoDbDefinitions._ParseDocument(Filter, "mongodb:export.filter.name".LookUp("The filter"), ref rval);
		_MongoDbDefinitions._ParseDocument(Sort, "mongodb:export.sort.name".LookUp("The sort order"), ref rval);
		if(Skip < 0) { rval ??= "mongodb:export.error.skip".LookUp("The number of documents to skip must not be negative."); }
		if(Limit < 0) { rval ??= "mongodb:export.error.limit".LookUp("The maximum number of documents must not be negative."); }
		return rval;
	}


	/// <summary>Exports the documents into a file.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="file">File; an existing file is replaced.</param>
	/// <param name="progress">Receives the number of documents written so far, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of documents.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the options are invalid.</exception>
	public async Task<long> ExportAsync(ICatalog catalog, string file, IProgress<long>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrEmpty(file);
		if(GetError() is string error) { throw new InvalidOperationException(error); }

		string? ignored = null;
		BsonDocument? filter = _MongoDbDefinitions._ParseDocument(Filter, string.Empty, ref ignored);
		BsonDocument? sort = _MongoDbDefinitions._ParseDocument(Sort, string.Empty, ref ignored);

		return await _MongoDbTransfer._UseConnectionAsync(catalog, async (m, n) =>
		{
			MongoDbExport export = new(m, Collection, Database)
			{
				Format = Format, JsonMode = JsonMode, Pretty = Pretty, Fields = _MongoDbTransfer._SplitFields(Fields), Filter = filter, Sort = sort,
				Skip = Skip, Limit = Limit, NoHeaderLine = NoHeaderLine
			};

			bool done = false;
			try
			{
				long rval;
				FileStream stream = new(file, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
				await using(stream.ConfigureAwait(false))
				{
					rval = await export.ExportAsync(stream, progress, n).ConfigureAwait(false);
				}
				done = true;
				return rval;
			}
			finally
			{
				if(!done) { _MongoDbTransfer._TryDelete(file); }
			}
		}, cancellationToken).ConfigureAwait(false);
	}
}
