namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This class describes the PDO provider.</summary>
/// <remarks><para>The language of the descriptor is the remote language without a profile (ANSI quotes and types); connections use the
///          language of their profile (<see cref="RemoteProviderBase.Language"/>).</para>
///          <para>The provider is optional (<see cref="DbProviderAttribute.Optional"/>): rqoon offers it only if its application
///          directory contains the file <c>pdo.provider</c>.</para></remarks>
[DbProvider(KEY, "PDO (PHP)", Vendor = "robbiblubber.org", Description = "Any database with a PDO driver of a local PHP installation, through the PHP host of Robbiblubber.Data.Remote.",
			HelpUrl = "https://www.php.net/manual/en/book.pdo.php",
			HelpPage = "provider-pdo", Optional = true)]
public sealed class PdoProviderDescriptor: DbProviderDescriptor<PdoProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "pdo";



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
