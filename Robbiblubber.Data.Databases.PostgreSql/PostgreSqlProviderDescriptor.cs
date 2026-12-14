namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes the PostgreSQL provider.</summary>
[DbProvider(KEY, "PostgreSQL", Vendor = "robbiblubber.org", Description = "PostgreSQL 13 and later, with Npgsql.",
			HelpUrl = "https://www.postgresql.org/docs/current/sql-commands.html",
			HelpPage = "provider-postgresql")]
public sealed class PostgreSqlProviderDescriptor: DbProviderDescriptor<PostgreSqlProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "postgresql";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return PostgreSqlLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new PostgreSqlInterpreter(provider);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="PostgreSqlOptions"/>.</remarks>
	protected override DbOptions? _CreateOptions()
	{
		return new PostgreSqlOptions();
	}
}
