namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This class describes the JDBC provider.</summary>
/// <remarks><para>The language of the descriptor is the remote language without a profile (ANSI quotes and types); connections use the
///          language of their profile (<see cref="RemoteProviderBase.Language"/>).</para>
///          <para>The provider is optional (<see cref="DbProviderAttribute.Optional"/>): rqoon offers it only if its application
///          directory contains the file <c>jdbc.provider</c>.</para></remarks>
[DbProvider(KEY, "JDBC", Vendor = "robbiblubber.org", Description = "Any database with a JDBC driver, through the Java host of Robbiblubber.Data.Remote.",
			HelpUrl = "https://docs.oracle.com/en/java/javase/21/docs/api/java.sql/java/sql/package-summary.html",
			HelpPage = "provider-jdbc", Optional = true)]
public sealed class JdbcProviderDescriptor: DbProviderDescriptor<JdbcProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "jdbc";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return RemoteLanguage.Default; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new RemoteInterpreter(provider);
	}
}
