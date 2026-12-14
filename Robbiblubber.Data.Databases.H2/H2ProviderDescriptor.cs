namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes the H2 provider.</summary>
/// <remarks>The provider is optional (<see cref="DbProviderAttribute.Optional"/>): rqoon offers it only if its application
///          directory contains the file <c>h2.provider</c>.</remarks>
[DbProvider(KEY, "H2", Vendor = "H2 Group", Description = "H2 2.x databases: files, servers and in-memory databases, through the Java host of Robbiblubber.Data.Remote.",
			HelpUrl = "https://h2database.com/html/main.html", HelpPage = "provider-h2", Optional = true)]
public sealed class H2ProviderDescriptor: DbProviderDescriptor<H2Provider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "h2";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return H2Language.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new H2Interpreter(provider);
	}
}
