namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class implements the descriptor for <see cref="TestSignInProvider"/>.</summary>
[DbProvider(KEY, "Unit test with sign-in")]
public sealed class TestSignInProviderDescriptor: DbProviderDescriptor<TestSignInProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "unittest.signin";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return SqliteLanguage.Instance; }
	}
}
