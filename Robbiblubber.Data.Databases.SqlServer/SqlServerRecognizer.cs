namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;



/// <summary>This class recognizes SQL Server databases on connections of generic providers, such as ODBC.</summary>
/// <remarks>A database is checked if the driver reports SQL Server as DBMS; it is confirmed with the version and the engine edition
///          of <c>SERVERPROPERTY</c>, which every login can read. SQL Server must be <see cref="MINIMUM_VERSION"/> or later; Azure
///          SQL Database and Managed Instance are recognized by their edition.</remarks>
[DbRecognizer]
public sealed class SqlServerRecognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oldest major version the provider works with (14, SQL Server 2017).</summary>
	public const int MINIMUM_VERSION = 14;

	/// <summary>Query of the version and the engine edition, separated by <c>;</c>.</summary>
	internal const string _VERSION_QUERY = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) + ';' + CAST(SERVERPROPERTY('EngineEdition') AS nvarchar(10))";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product of a server.</summary>
	/// <param name="version">Version of the server (<c>SERVERPROPERTY('ProductVersion')</c>), for example <c>16.0.4325.4</c>.</param>
	/// <param name="engineEdition">Engine edition (<c>SERVERPROPERTY('EngineEdition')</c>): 5 is Azure SQL Database, 8 Azure SQL
	///                             Managed Instance; NULL or other values are SQL Server.</param>
	/// <returns>Returns the product, for example <c>SQL Server 2022 (16.0.4325.4)</c> or <c>Azure SQL Database (12.0.2000.8)</c>;
	///          NULL if the version cannot be read, if SQL Server is older than <see cref="MINIMUM_VERSION"/>, or for other engines of
	///          Azure (Synapse, Edge).</returns>
	public static string? GetProduct(string? version, int? engineEdition = null)
	{
		string v = (version ?? string.Empty).Trim();
		string[] parts = v.Split('.');
		if((parts.Length < 2) || parts.Any(m => (m.Length == 0) || (!m.All(char.IsAsciiDigit)))) { return null; }
		int major = int.Parse(parts[0], CultureInfo.InvariantCulture);

		switch(engineEdition)
		{
			case 5:
				return "Azure SQL Database (" + v + ")";
			case 8:
				return "Azure SQL Managed Instance (" + v + ")";
			case 6:
			case 9:
			case 11:
				return null;
		}
		if(major < MINIMUM_VERSION) { return null; }

		string name = major switch
		{
			14 => "SQL Server 2017",
			15 => "SQL Server 2019",
			16 => "SQL Server 2022",
			17 => "SQL Server 2025",
			_ => "SQL Server"
		};
		return name + " (" + v + ")";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product from the result of <see cref="_VERSION_QUERY"/>.</summary>
	/// <param name="result">Result, for example <c>16.0.4325.4;3</c>.</param>
	/// <returns>Returns the product; NULL if the server is not supported.</returns>
	internal static string? _GetProduct(string? result)
	{
		if(result is null) { return null; }

		string[] parts = result.Split(';');
		int? edition = (((parts.Length > 1) && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int e)) ? e : null);
		return GetProduct(parts[0], edition);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get { return SqlServerProviderDescriptor.KEY; }
	}


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		string dbms = (context.DbmsName ?? string.Empty);
		if(!(dbms.Contains("SQL Server", StringComparison.OrdinalIgnoreCase) || dbms.Contains("Azure SQL", StringComparison.OrdinalIgnoreCase))) { return null; }

		string? product = _GetProduct(await context.QueryAsync(_VERSION_QUERY, cancellationToken).ConfigureAwait(false));
		return ((product is null) ? null : new DbRecognition(ProviderKey, 90, product));
	}


	/// <inheritdoc/>
	/// <remarks>Checks the SQL state 28000 (invalid authorization), which the ODBC drivers of SQL Server report for a failed
	///          login.</remarks>
	public bool IsAuthenticationError(Exception exception)
	{
		return SqlServerProvider._IsLoginError(exception);
	}
}
