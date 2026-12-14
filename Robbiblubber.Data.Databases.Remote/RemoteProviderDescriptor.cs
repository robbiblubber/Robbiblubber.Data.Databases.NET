namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This class describes the robbiblubber.org Remote provider.</summary>
/// <remarks><para>The language of the descriptor is the remote language without a profile (ANSI quotes and types); connections use the
///          language of their profile (<see cref="RemoteProviderBase.Language"/>).</para>
///          <para>The provider is optional (<see cref="DbProviderAttribute.Optional"/>): rqoon offers it only if its application
///          directory contains the file <c>remote.provider</c>.</para></remarks>
[DbProvider(KEY, "robbiblubber.org Remote", Vendor = "robbiblubber.org",
			Description = "Databases behind an HTTP host of Robbiblubber.Data.Remote (.NET, Java or PHP) on a server.",
			HelpPage = "provider-remote", Optional = true)]
public sealed class RemoteProviderDescriptor: DbProviderDescriptor<RemoteProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "remote";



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
