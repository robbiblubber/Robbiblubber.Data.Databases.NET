namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class recognizes PostgreSQL databases on connections of generic providers, such as ODBC.</summary>
/// <remarks>A database is checked if the driver reports PostgreSQL as DBMS; it is confirmed with <c>version()</c>, which must
///          start with <c>PostgreSQL</c>, and <c>server_version_num</c>, which must be <see cref="MINIMUM_VERSION"/> or later.
///          Servers that only speak the protocol of PostgreSQL (CockroachDB, Redshift and others) are not recognized; the
///          connection then works with generic ODBC functions.</remarks>
[DbRecognizer]
public sealed class PostgreSqlRecognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oldest server the provider works with (13).</summary>
	public const int MINIMUM_VERSION = 130000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product of a server.</summary>
	/// <param name="version">Result of <c>version()</c>, for example <c>PostgreSQL 16.4 on x86_64-pc-linux-gnu, …</c>.</param>
	/// <param name="versionNumber">Result of <c>current_setting('server_version_num')</c>, for example <c>160004</c>.</param>
	/// <returns>Returns the product, for example <c>PostgreSQL 16.4</c>; NULL if the server is no PostgreSQL server or older than
	///          <see cref="MINIMUM_VERSION"/>.</returns>
	public static string? GetProduct(string? version, string? versionNumber)
	{
		if((version is null) || (!version.StartsWith("PostgreSQL ", StringComparison.Ordinal))) { return null; }
		if((!int.TryParse(versionNumber?.Trim(), out int n)) || (n < MINIMUM_VERSION)) { return null; }

		string rval = version["PostgreSQL ".Length..];
		int end = rval.IndexOfAny([' ', ',']);
		return ("PostgreSQL " + ((end < 0) ? rval : rval[..end]));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get { return PostgreSqlProviderDescriptor.KEY; }
	}


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		if(!(context.DbmsName ?? string.Empty).Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)) { return null; }

		string? version = await context.QueryAsync("SELECT version()", cancellationToken).ConfigureAwait(false);
		if(version is null) { return null; }

		string? product = GetProduct(version, await context.QueryAsync("SELECT current_setting('server_version_num')", cancellationToken).ConfigureAwait(false));
		return ((product is null) ? null : new DbRecognition(ProviderKey, 90, product));
	}


	/// <inheritdoc/>
	/// <remarks>psqlODBC reports errors of the sign-in with the SQL state 08001; the message of libpq is checked instead: a wrong
	///          password (<c>password authentication failed</c>, also in German) or a missing one (<c>no password
	///          supplied</c>).</remarks>
	public bool IsAuthenticationError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		string text = exception.Message;
		return (text.Contains("password authentication failed", StringComparison.OrdinalIgnoreCase) ||
				text.Contains("Passwort-Authentifizierung", StringComparison.OrdinalIgnoreCase) ||
				text.Contains("no password supplied", StringComparison.OrdinalIgnoreCase));
	}
}
