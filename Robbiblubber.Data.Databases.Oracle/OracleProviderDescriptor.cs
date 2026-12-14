namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes the Oracle provider.</summary>
[DbProvider(KEY, "Oracle", Vendor = "robbiblubber.org", Description = "Oracle Database 19c and later, with ODP.NET.",
			HelpUrl = "https://docs.oracle.com/en/database/oracle/oracle-database/23/sqlrf/",
			HelpPage = "provider-oracle")]
public sealed class OracleProviderDescriptor: DbProviderDescriptor<OracleProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "oracle";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return OracleLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new OracleInterpreter(provider);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the options of the Oracle provider (<see cref="OracleOptions"/>).</remarks>
	protected override DbOptions? _CreateOptions()
	{
		return new OracleOptions();
	}
}
