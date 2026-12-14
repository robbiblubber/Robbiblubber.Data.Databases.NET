namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class describes the MongoDB provider.</summary>
[DbProvider(KEY, "MongoDB", Vendor = "robbiblubber.org", Description = "MongoDB 8.0 and later and MongoDB Atlas, with the shell syntax of mongosh and JavaScript.",
			HelpUrl = "https://www.mongodb.com/docs/mongodb-shell/",
			HelpPage = "provider-mongodb")]
public sealed class MongoDbProviderDescriptor: DbProviderDescriptor<MongoDbProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "mongodb";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return MongoDbLanguage.Instance; }
	}


	/// <inheritdoc/>
	public override ISqlInterpreter CreateInterpreter(IDbProvider provider)
	{
		return new MongoDbInterpreter(provider);
	}
}
