namespace Robbiblubber.Data.Databases.MySql;



/// <summary>This class describes the MySQL provider.</summary>
[DbProvider(KEY, "MySQL", Vendor = "robbiblubber.org", Description = "MySQL 8.0 and later, with MySqlConnector.",
			HelpUrl = "https://dev.mysql.com/doc/refman/8.4/en/sql-statements.html",
			HelpPage = "provider-mysql")]
public sealed class MySqlProviderDescriptor: DbProviderDescriptor<MySqlProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "mysql";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return MySqlLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new MySqlInterpreter(provider);
	}
}
