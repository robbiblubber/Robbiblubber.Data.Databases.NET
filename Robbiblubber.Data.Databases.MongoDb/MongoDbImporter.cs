namespace Robbiblubber.Data.Databases.MongoDb;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class imports documents from a file into a collection: JSON (one document per line or an array), CSV, TSV or
///          BSON.</summary>
/// <remarks><para>The files are those of <c>mongoexport</c> and the <c>.bson</c> files of <c>mongodump</c>, see
///          <see cref="MongoDbExporter"/>. CSV and TSV have a line of column names, unless the fields are given; column names
///          with dots become nested documents, and with <see cref="ColumnsHaveTypes"/> they carry types, like
///          <c>age.int32()</c>.</para>
///          <para>The documents are inserted, or with the modes of <c>mongoimport --mode</c> replaced, merged or deleted if they
///          match the upsert fields (<c>_id</c> if none are given). The collection is created if it does not exist.</para>
///          <para>The import runs on a connection of its own, without a transaction: the documents written before an error or a
///          cancellation stay.</para></remarks>
public sealed class MongoDbImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection, an empty text if it is not known yet.</param>
	/// <exception cref="ArgumentException">Thrown when the database is NULL or empty.</exception>
	public MongoDbImporter(string database, string collection = "")
	{
		ArgumentException.ThrowIfNullOrEmpty(database);
		ArgumentNullException.ThrowIfNull(collection);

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


	/// <summary>Gets or sets the collection.</summary>
	public string Collection
	{
		get; set;
	}


	/// <summary>Gets or sets the format; <see cref="MongoDbFileFormat.JSON"/> also reads arrays.</summary>
	public MongoDbFileFormat Format
	{
		get; set;
	} = MongoDbFileFormat.JSON;


	/// <summary>Gets or sets the mode.</summary>
	public MongoDbImportMode Mode
	{
		get; set;
	} = MongoDbImportMode.INSERT;


	/// <summary>Gets or sets the fields that identify existing documents for the modes but
	///          <see cref="MongoDbImportMode.INSERT"/>, separated by commas; NULL or empty for <c>_id</c>.</summary>
	public string? UpsertFields
	{
		get; set;
	}


	/// <summary>Gets or sets if the collection is dropped before the import.</summary>
	public bool Drop
	{
		get; set;
	}


	/// <summary>Gets or sets if the import stops at the first document that cannot be written; otherwise such documents are
	///          counted and the import goes on.</summary>
	public bool StopOnError
	{
		get; set;
	}


	/// <summary>Gets or sets the column names of CSV and TSV, separated by commas; NULL or empty if the first line holds them.</summary>
	public string? Fields
	{
		get; set;
	}


	/// <summary>Gets or sets if the column names of CSV and TSV carry types, for example <c>age.int32()</c> or
	///          <c>born.date(2006-01-02)</c>.</summary>
	public bool ColumnsHaveTypes
	{
		get; set;
	}


	/// <summary>Gets or sets if empty cells of CSV and TSV are left out instead of imported as empty texts.</summary>
	public bool IgnoreBlanks
	{
		get; set;
	}


	/// <summary>Gets or sets the number of documents per write.</summary>
	public int BatchSize
	{
		get; set;
	} = 1000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the options.</summary>
	/// <returns>Returns an error message, NULL if the options are valid.</returns>
	public string? GetError()
	{
		if(_MongoDbDefinitions._GetNameError(Collection) is string nameError) { return nameError; }
		if(BatchSize < 1) { return "mongodb:import.error.batch".LookUp("The number of documents per write must be at least 1."); }
		return null;
	}


	/// <summary>Imports the documents of a file.</summary>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="file">File.</param>
	/// <param name="progress">Receives the number of documents read so far, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the options are invalid.</exception>
	public async Task<MongoDbImportResult> ImportAsync(ICatalog catalog, string file, IProgress<long>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrEmpty(file);
		if(GetError() is string error) { throw new InvalidOperationException(error); }

		return await _MongoDbTransfer._UseConnectionAsync(catalog, async (m, n) =>
		{
			MongoDbImport import = new(m, Collection, Database)
			{
				Format = Format, Mode = Mode, UpsertFields = _MongoDbTransfer._SplitFields(UpsertFields), Drop = Drop, StopOnError = StopOnError,
				BatchSize = BatchSize, Fields = _MongoDbTransfer._SplitFields(Fields), ColumnsHaveTypes = ColumnsHaveTypes, IgnoreBlanks = IgnoreBlanks
			};

			FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
			await using(stream.ConfigureAwait(false))
			{
				return await import.ImportAsync(stream, progress, n).ConfigureAwait(false);
			}
		}, cancellationToken).ConfigureAwait(false);
	}
}
