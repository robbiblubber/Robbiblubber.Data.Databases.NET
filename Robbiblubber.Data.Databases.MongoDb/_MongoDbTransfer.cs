namespace Robbiblubber.Data.Databases.MongoDb;

using Robbiblubber.Data.MongoDb;



/// <summary>This class provides methods for the export, the import, the dump and GridFS.</summary>
internal static class _MongoDbTransfer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs a function on a connection of its own, so that a long task does not block the catalog.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="catalog">Catalog of a MongoDB connection.</param>
	/// <param name="function">Function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	internal static async Task<T> _UseConnectionAsync<T>(ICatalog catalog, Func<MongoDbConnection, CancellationToken, Task<T>> function, CancellationToken cancellationToken)
	{
		MongoDbCatalog c = _MongoDbDefinitions._Catalog(catalog);
		System.Data.Common.DbConnection cn = await c.Provider.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using(cn.ConfigureAwait(false))
		{
			return await function((MongoDbConnection) cn, cancellationToken).ConfigureAwait(false);
		}
	}


	/// <summary>Splits a list of fields.</summary>
	/// <param name="text">Fields, separated by commas, NULL or empty for none.</param>
	/// <returns>Returns the fields, NULL for none.</returns>
	internal static List<string>? _SplitFields(string? text)
	{
		if(string.IsNullOrWhiteSpace(text)) { return null; }

		List<string> rval = text.Split(',').Select(m => m.Trim()).Where(m => m.Length > 0).Distinct(StringComparer.Ordinal).ToList();
		return ((rval.Count == 0) ? null : rval);
	}


	/// <summary>Deletes a file and ignores errors.</summary>
	/// <param name="file">File.</param>
	internal static void _TryDelete(string file)
	{
		try { File.Delete(file); }
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the format of a file from its extension.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns the format, NULL if the extension is unknown. <c>.json</c> is <see cref="MongoDbFileFormat.JSON"/>, which
	///          also reads arrays.</returns>
	internal static MongoDbFileFormat? _GuessFormat(string? file)
	{
		return Path.GetExtension(file ?? string.Empty).ToLowerInvariant() switch
		{
			".json" or ".jsonl" or ".ndjson" => MongoDbFileFormat.JSON,
			".csv" => MongoDbFileFormat.CSV,
			".tsv" or ".tab" => MongoDbFileFormat.TSV,
			".bson" => MongoDbFileFormat.BSON,
			_ => null
		};
	}


	/// <summary>Gets the extension of a format.</summary>
	/// <param name="format">Format.</param>
	/// <returns>Returns the extension without dot.</returns>
	internal static string _GetExtension(MongoDbFileFormat format)
	{
		return format switch
		{
			MongoDbFileFormat.CSV => "csv",
			MongoDbFileFormat.TSV => "tsv",
			MongoDbFileFormat.BSON => "bson",
			_ => "json"
		};
	}
}
