namespace Robbiblubber.Data.Databases.SharepointTables;



/// <summary>This class describes the SharePoint provider.</summary>
[DbProvider(KEY, "SharePoint Lists", Vendor = "robbiblubber.org", Description = "Lists of a SharePoint site, through Microsoft Graph.",
			HelpUrl = "https://learn.microsoft.com/graph/api/resources/list",
			HelpPage = "provider-sharepoint")]
public sealed class SharepointProviderDescriptor: DbProviderDescriptor<SharepointProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "sharepoint";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return SharepointLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new SharepointInterpreter(provider);
	}
}
