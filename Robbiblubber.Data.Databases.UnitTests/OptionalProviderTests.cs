namespace Robbiblubber.Data.Databases.UnitTests;

using System.Reflection;

using Robbiblubber.Data.Databases.Remote;



/// <summary>This class tests optional providers (<see cref="DbProviderAttribute.Optional"/>) and their marker files.</summary>
[TestFixture][NonParallelizable]
public class OptionalProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary application directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try
		{
			Directory.Delete(_Dir, true);
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that JDBC and PDO are optional and the other providers are not.</summary>
	[Test]
	public void Attributes()
	{
		Assert.That(typeof(JdbcProviderDescriptor).GetCustomAttribute<DbProviderAttribute>()!.Optional, Is.True);
		Assert.That(typeof(PdoProviderDescriptor).GetCustomAttribute<DbProviderAttribute>()!.Optional, Is.True);
		Assert.That(new DbProviderAttribute("x", "X").Optional, Is.False);
	}


	/// <summary>Tests that an optional provider is enabled by its marker file only.</summary>
	[Test]
	public void IsEnabled()
	{
		DbProviderAttribute optional = new("pdo", "PDO") { Optional = true };
		DbProviderAttribute always = new("sqlite", "SQLite");

		Assert.That(DbProviderLoader.IsEnabled(optional, _Dir), Is.False);
		Assert.That(DbProviderLoader.IsEnabled(always, _Dir), Is.True);

		File.WriteAllText(Path.Combine(_Dir, "jdbc" + DbProviderLoader.MARKER_EXTENSION), string.Empty);
		Assert.That(DbProviderLoader.IsEnabled(optional, _Dir), Is.False, "The marker of another provider does not count.");

		File.WriteAllText(Path.Combine(_Dir, "pdo.provider"), string.Empty);
		Assert.That(DbProviderLoader.IsEnabled(optional, _Dir), Is.True);
		Assert.That(DbProviderLoader.IsEnabled(optional, _Dir + Path.DirectorySeparatorChar), Is.True);
	}


	/// <summary>Tests that discovery skips the descriptors a filter rejects and registers the others.</summary>
	[Test]
	public void Discover_Filter()
	{
		Type[] types = [typeof(JdbcProviderDescriptor), typeof(PdoProviderDescriptor)];
		List<string> seen = [];

		IReadOnlyList<DbProviderDescriptor> rval = DbProviders.Discover(types, m => { seen.Add(m.Key); return (m.Key == "pdo"); });
		Assert.That(seen, Is.EquivalentTo(new[] { "jdbc", "pdo" }));
		Assert.That(rval.Select(m => m.Key), Is.EqualTo(new[] { "pdo" }));
		Assert.That(DbProviders.Find("pdo"), Is.InstanceOf<PdoProviderDescriptor>());

		Assert.That(DbProviders.Discover(types, m => DbProviderLoader.IsEnabled(m, _Dir)), Is.Empty);
		Assert.That(DbProviders.Discover(types).Select(m => m.Key), Is.EquivalentTo(new[] { "jdbc", "pdo" }), "Without filter all are registered.");
	}
}
