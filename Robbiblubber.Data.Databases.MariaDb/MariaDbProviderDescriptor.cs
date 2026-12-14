namespace Robbiblubber.Data.Databases.MariaDb;



/// <summary>This class describes the MariaDB provider.</summary>
[DbProvider(KEY, "MariaDB", Vendor = "robbiblubber.org", Description = "MariaDB 10.6 and later, with MySqlConnector.",
			HelpUrl = "https://mariadb.com/docs/server/reference/sql-statements",
			HelpPage = "provider-mariadb")]
public sealed class MariaDbProviderDescriptor: DbProviderDescriptor<MariaDbProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "mariadb";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return MariaDbLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new MariaDbInterpreter(provider);
	}
}
