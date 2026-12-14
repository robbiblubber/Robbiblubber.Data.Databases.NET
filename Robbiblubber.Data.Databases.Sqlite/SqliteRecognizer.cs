namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class recognizes SQLite databases on connections of generic providers, such as ODBC.</summary>
/// <remarks>A database is checked if the driver reports SQLite as DBMS; it is confirmed with <c>sqlite_version()</c>. Drivers
///          bring their own SQLite library; one older than <see cref="MINIMUM_VERSION"/> is not recognized, because the provider
///          needs <c>pragma_table_list</c>, <c>RETURNING</c>, <c>DROP COLUMN</c> and <c>STRICT</c> tables. The connection then
///          works with generic ODBC functions.</remarks>
[DbRecognizer]
public sealed class SqliteRecognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oldest SQLite library the provider works with as guest (3.37, for <c>pragma_table_list</c>).</summary>
	public static readonly Version MINIMUM_VERSION = new(3, 37);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an SQLite version is supported.</summary>
	/// <param name="version">Result of <c>sqlite_version()</c>, for example <c>3.45.1</c>.</param>
	/// <returns>Returns TRUE if the version is <see cref="MINIMUM_VERSION"/> or later, FALSE if it is older or cannot be read.</returns>
	public static bool IsSupported(string version)
	{
		string[] parts = version.Trim().Split('.');
		if((parts.Length < 2) || (!int.TryParse(parts[0], out int major)) || (!int.TryParse(parts[1], out int minor))) { return false; }

		return (new Version(major, minor) >= MINIMUM_VERSION);
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get { return SqliteProviderDescriptor.KEY; }
	}


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		if(!(context.DbmsName ?? string.Empty).Contains("SQLite", StringComparison.OrdinalIgnoreCase)) { return null; }

		string? version = await context.QueryAsync("SELECT sqlite_version()", cancellationToken).ConfigureAwait(false);
		return (((version is null) || (!IsSupported(version))) ? null : new DbRecognition(ProviderKey, 90, "SQLite " + version.Trim()));
	}
}
