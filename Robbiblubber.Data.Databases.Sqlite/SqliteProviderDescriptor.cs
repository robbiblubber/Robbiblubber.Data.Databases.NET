namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes the SQLite provider.</summary>
[DbProvider(KEY, "SQLite", Vendor = "robbiblubber.org", Description = "SQLite database files, with Microsoft.Data.Sqlite.", HelpUrl = "https://sqlite.org/lang.html",
			HelpPage = "provider-sqlite")]
public sealed class SqliteProviderDescriptor: DbProviderDescriptor<SqliteProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "sqlite";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return SqliteLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new SqliteInterpreter(provider);
	}
}
