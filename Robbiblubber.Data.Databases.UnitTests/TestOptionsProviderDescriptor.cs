namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class implements a descriptor for <see cref="TestProvider"/> with options (<see cref="TestOptions"/>); it is not
///          registered.</summary>
[DbProvider(KEY, "Unit test with options")]
public sealed class TestOptionsProviderDescriptor: DbProviderDescriptor<TestProvider>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider key.</summary>
	public const string KEY = "unittest.options";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets how often the options have been created.</summary>
	public int Created
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return SqliteLanguage.Instance; }
	}


	/// <inheritdoc/>
	protected override DbOptions? _CreateOptions()
	{
		Created++;
		return new TestOptions();
	}
}
