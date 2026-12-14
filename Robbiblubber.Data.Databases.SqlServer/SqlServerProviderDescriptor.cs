namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes the SQL Server provider.</summary>
[DbProvider(KEY, "SQL Server", Vendor = "robbiblubber.org", Description = "Microsoft SQL Server 2017 and later, Azure SQL Database and Managed Instance, with Microsoft.Data.SqlClient.",
			HelpUrl = "https://learn.microsoft.com/sql/t-sql/language-reference",
			HelpPage = "provider-sqlserver")]
public sealed class SqlServerProviderDescriptor: DbProviderDescriptor<SqlServerProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "sqlserver";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return SqlServerLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new SqlServerInterpreter(provider);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the options of the SQL Server provider (<see cref="SqlServerOptions"/>).</remarks>
	protected override DbOptions? _CreateOptions()
	{
		return new SqlServerOptions();
	}
}
