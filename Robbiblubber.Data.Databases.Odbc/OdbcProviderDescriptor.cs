namespace Robbiblubber.Data.Databases.Odbc;



/// <summary>This class describes the ODBC provider.</summary>
/// <remarks>The language of the descriptor is the ODBC language without a profile (ANSI quotes and types); connections use the
///          language of their profile (<see cref="OdbcProvider.Language"/>).</remarks>
[DbProvider(KEY, "ODBC", Vendor = "robbiblubber.org", Description = "Any database with an ODBC driver.",
			HelpUrl = "https://learn.microsoft.com/sql/odbc/reference/odbc-programmer-s-reference",
			HelpPage = "provider-odbc")]
public sealed class OdbcProviderDescriptor: DbProviderDescriptor<OdbcProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "odbc";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return OdbcLanguage.Default; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new OdbcInterpreter(provider);
	}
}
