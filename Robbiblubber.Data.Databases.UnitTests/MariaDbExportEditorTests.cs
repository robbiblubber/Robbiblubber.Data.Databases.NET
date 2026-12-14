namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.MySqlBase.Controls;
using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MariaDb.Controls;



/// <summary>This class runs the tests of <see cref="MySqlBaseExportEditorTests"/> for MariaDB.</summary>
/// <remarks>The tests need a MariaDB server; its connection string is read from the environment variable <c>RQOON_TEST_MARIADB</c>.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class MariaDbExportEditorTests: MySqlBaseExportEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new MariaDbProviderDescriptor());
		CatalogCommands.Discover(typeof(MariaDbVisuals).Assembly);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseExportEditorTests                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _EnvironmentVariable
	{
		get { return "RQOON_TEST_MARIADB"; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseProvider _CreateProvider()
	{
		return new MariaDbProvider();
	}


	/// <inheritdoc/>
	protected override MySqlBaseVisuals _CreateVisuals()
	{
		return new MariaDbVisuals();
	}
}
