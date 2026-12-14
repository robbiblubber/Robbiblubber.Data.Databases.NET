namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.MySqlBase.Controls;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.MySql.Controls;



/// <summary>This class runs the tests of <see cref="MySqlBaseExportEditorTests"/> for MySQL.</summary>
/// <remarks>The tests need a MySQL server; its connection string is read from the environment variable <c>RQOON_TEST_MYSQL</c>.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class MySqlExportEditorTests: MySqlBaseExportEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new MySqlProviderDescriptor());
		CatalogCommands.Discover(typeof(MySqlVisuals).Assembly);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseExportEditorTests                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _EnvironmentVariable
	{
		get { return "RQOON_TEST_MYSQL"; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseProvider _CreateProvider()
	{
		return new MySqlProvider();
	}


	/// <inheritdoc/>
	protected override MySqlBaseVisuals _CreateVisuals()
	{
		return new MySqlVisuals();
	}
}
