namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class runs the tests of <see cref="MySqlBaseTests"/> for MySQL and tests what is special to MySQL.</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_MYSQL</c> holds a connection string,
///          for example <c>Server=localhost;User ID=rqoon;Password=…</c>.</remarks>
[TestFixture]
[NonParallelizable]
public class MySqlTests: MySqlBaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the MySQL and MariaDB providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new MySqlProviderDescriptor());
		DbProviders.Register(new MariaDb.MariaDbProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseTests                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _EnvironmentVariable
	{
		get { return "RQOON_TEST_MYSQL"; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseLanguage _Language
	{
		get { return MySqlLanguage.Instance; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseFlavor _Flavor
	{
		get { return MySqlBaseFlavor.MYSQL; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseProvider _CreateProvider()
	{
		return new MySqlProvider();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered.</summary>
	[Test]
	public void Discover_FindsMySql()
	{
		Assert.That(DbProviders.Discover(typeof(MySqlProvider).Assembly), Has.Some.InstanceOf<MySqlProviderDescriptor>());
		Assert.That(DbProviders.Create("MySQL"), Is.InstanceOf<MySqlProvider>());
		Assert.That(DbProviders.Find("mysql")!.Language, Is.SameAs(MySqlLanguage.Instance));
		Assert.That(DbProviders.Find("mysql")!.Settings.Select(m => m.Name), Does.Contain("Host").And.Contain("SslMode").And.Contain("AllowPublicKeyRetrieval"));
	}


	/// <summary>Tests the functions and types of MySQL.</summary>
	[Test]
	public void Signatures_MySql()
	{
		Assert.That(MySqlLanguage.Instance.GetSignatures("uuid_to_bin"), Has.Count.EqualTo(2));
		Assert.That(MySqlLanguage.Instance.GetSignatures("concat_ws"), Has.Count.EqualTo(1));
		Assert.That(MySqlLanguage.Instance.GetSignatures("nextval"), Is.Empty);
		Assert.That(MySqlLanguage.Instance.Functions.Contains("JSON_PRETTY") && MySqlLanguage.Instance.Functions.Contains("CONCAT"), Is.True);
		Assert.That(MySqlLanguage.Instance.Functions.Contains("NEXTVAL"), Is.False);
		Assert.That(MySqlLanguage.Instance.DataTypes, Does.Contain("VECTOR").And.Not.Contain("INET6"));
	}


	/// <summary>Tests the public key retrieval in the connection string.</summary>
	[Test]
	public void ConnectionString_PublicKey()
	{
		MySqlProvider p = new() { Host = "x" };
		Assert.That(p.ConnectionString.ToLowerInvariant(), Does.Not.Contain("allow public key retrieval"));
		p.AllowPublicKeyRetrieval = true;
		Assert.That(p.ConnectionString.ToLowerInvariant(), Does.Contain("allow public key retrieval=true"));
	}



	/// <summary>Tests the catalog objects that only MySQL has: invisible and functional indexes and constraints that are not
	///          enforced.</summary>
	[Test]
	public async Task Catalog_MySqlObjects()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE TABLE t (a INT, b INT, KEY ix_a (a) INVISIBLE, KEY ix_f ((a + b)), CONSTRAINT ck_b CHECK (b > 0) NOT ENFORCED)");

		ICatalogItem t = (await p.Catalog.FindAsync("t", CatalogKind.Table))!;
		IReadOnlyList<ICatalogItem> folders = await t.GetChildrenAsync();
		IReadOnlyList<ICatalogItem> indexes = await folders.Single(m => m.Name == "Indexes").GetChildrenAsync();
		Assert.That(indexes.Select(m => m.Name), Is.EqualTo(new[] { "ix_a", "ix_f" }));
		Assert.That(indexes[0].Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That((await indexes[0].GetPropertiesAsync()).Single(m => m.Key == "visible").Value, Is.EqualTo(false));
		Assert.That(await indexes[0].GetDefinitionAsync(), Does.Contain("ADD KEY `ix_a` (`a`) /*!80000 INVISIBLE */;"));
		Assert.That((await indexes[1].GetPropertiesAsync()).Single(m => m.Key == "columns").Value, Is.EqualTo("(`a` + `b`)"));

		ICatalogItem check = (await folders.Single(m => m.Name == "Constraints").GetChildrenAsync()).Single();
		Assert.That((await check.GetPropertiesAsync()).Single(m => m.Key == "enforced").Value, Is.EqualTo(false));
		Assert.That(((IConstraintItem) check).Expression, Is.EqualTo("`b` > 0"));
	}
}
