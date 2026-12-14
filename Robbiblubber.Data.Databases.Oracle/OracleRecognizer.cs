namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;



/// <summary>This class recognizes Oracle databases on connections of generic providers, such as ODBC.</summary>
/// <remarks>A database is checked if the driver reports Oracle as DBMS; it is confirmed with the full version of
///          <c>PRODUCT_COMPONENT_VERSION</c>, which every user can read and which must be <see cref="MINIMUM_VERSION"/> or later.</remarks>
[DbRecognizer]
public sealed class OracleRecognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oldest major version the provider works with (19).</summary>
	public const int MINIMUM_VERSION = 19;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an exception is an error of the sign-in that other credentials may fix.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE for ORA-01017 (wrong user name or password) and ORA-01005 (no password).</returns>
	internal static bool _IsAuthenticationError(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i.Message.Contains("ORA-01017", StringComparison.Ordinal) || i.Message.Contains("ORA-01005", StringComparison.Ordinal)) { return true; }
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product of a server.</summary>
	/// <param name="version">Full version of the database, for example <c>23.26.4.0.0</c> or <c>19.24.0.0.0</c>.</param>
	/// <returns>Returns the product, for example <c>Oracle 23.26.4</c>; NULL if the version cannot be read or is older than
	///          <see cref="MINIMUM_VERSION"/>.</returns>
	public static string? GetProduct(string? version)
	{
		string[] parts = (version ?? string.Empty).Trim().Split('.');
		if((parts.Length == 0) || (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major)) || (major < MINIMUM_VERSION)) { return null; }
		if(parts.Any(m => (m.Length == 0) || (!m.All(char.IsAsciiDigit)))) { return null; }

		int n = parts.Length;
		while((n > 2) && (parts[n - 1].TrimStart('0').Length == 0)) { n--; }
		return ("Oracle " + string.Join('.', parts.Take(n).Select(m => int.Parse(m, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get { return OracleProviderDescriptor.KEY; }
	}


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		if(!(context.DbmsName ?? string.Empty).Contains("Oracle", StringComparison.OrdinalIgnoreCase)) { return null; }

		string? version = await context.QueryAsync("SELECT version_full FROM product_component_version WHERE product LIKE 'Oracle%' AND ROWNUM = 1",
													cancellationToken).ConfigureAwait(false);
		string? product = GetProduct(version);
		return ((product is null) ? null : new DbRecognition(ProviderKey, 90, product));
	}


	/// <inheritdoc/>
	/// <remarks>Checks the error number in the message (ORA-01017, ORA-01005), which ODBC drivers pass on.</remarks>
	public bool IsAuthenticationError(Exception exception)
	{
		return _IsAuthenticationError(exception);
	}
}
