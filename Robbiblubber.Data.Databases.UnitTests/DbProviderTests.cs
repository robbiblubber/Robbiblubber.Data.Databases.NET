namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data;
using System.Data.Common;

using Robbiblubber.Spellbook;



/// <summary>This class tests <see cref="DbProviders"/> and <see cref="DbProviderBase"/>.</summary>
[TestFixture]
public class DbProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that registered providers are found by key and type.</summary>
	[Test]
	public void Registry_FindsByKeyAndType()
	{
		Assert.That(DbProviders.Find("UnitTest"), Is.InstanceOf<TestProviderDescriptor>());
		Assert.That(DbProviders.Find(typeof(TestProvider)), Is.InstanceOf<TestProviderDescriptor>());
		Assert.That(DbProviders.Find("does.not.exist"), Is.Null);
		Assert.That(DbProviders.All, Has.Some.InstanceOf<TestProviderDescriptor>());
	}


	/// <summary>Tests that discovery finds descriptors with the provider attribute.</summary>
	[Test]
	public void Discover_FindsDescriptor()
	{
		IReadOnlyList<DbProviderDescriptor> found = DbProviders.Discover(typeof(TestProvider).Assembly);

		Assert.That(found, Has.Some.InstanceOf<TestProviderDescriptor>());
		Assert.That(DbProviders.Find(TestProviderDescriptor.KEY), Is.InstanceOf<TestProviderDescriptor>());
	}


	/// <summary>Tests the descriptor values.</summary>
	[Test]
	public void Descriptor_HasAttributeValues()
	{
		IDbProvider p = DbProviders.Create(TestProviderDescriptor.KEY);

		Assert.That(p, Is.InstanceOf<TestProvider>());
		Assert.That(p.Descriptor.Key, Is.EqualTo(TestProviderDescriptor.KEY));
		Assert.That(p.Descriptor.DisplayName, Is.EqualTo("Unit test"));
		Assert.That(p.Descriptor.IsAvailable, Is.True);
		Assert.That(p.Id, Is.Not.Empty);
		Assert.That(p.Descriptor.Vendor, Is.Null);
		Assert.That(p.Descriptor.Description, Is.Null);
		Assert.That(p.Descriptor.HelpUrl, Is.Null);
		Assert.That(p.Descriptor.ShowHelp(), Is.False, "Without help address there is no help.");
	}


	/// <summary>Tests that creating an unregistered provider fails.</summary>
	[Test]
	public void Create_UnknownKey_Throws()
	{
		Assert.Throws<KeyNotFoundException>(() => DbProviders.Create("does.not.exist"));
	}


	/// <summary>Tests that settings survive saving and loading, without secrets.</summary>
	[Test]
	public void SaveLoad_WithoutSecrets()
	{
		TestProvider p = new() { Name = "Test", DataSource = "test.db", Timeout = 12, Password = "geheim", HistoryMode = DbHistoryMode.NONE };
		DdnElement e = Ddn.Create();

		p.Save(e);
		Assert.That(e["password"].Exists || e["Password"].Exists, Is.False);

		TestProvider q = (TestProvider) DbProviders.Load(e);
		Assert.That(q.Id, Is.EqualTo(p.Id));
		Assert.That(q.Name, Is.EqualTo("Test"));
		Assert.That(q.DataSource, Is.EqualTo("test.db"));
		Assert.That(q.Timeout, Is.EqualTo(12));
		Assert.That(q.HistoryMode, Is.EqualTo(DbHistoryMode.NONE));
		Assert.That(q.Password, Is.Empty);
	}


	/// <summary>Tests that secrets are saved when requested.</summary>
	[Test]
	public void SaveLoad_WithSecrets()
	{
		TestProvider p = new() { Password = "geheim", SaveSecrets = true };
		DdnElement e = Ddn.Create();

		p.Save(e);
		TestProvider q = (TestProvider) DbProviders.Load(e);

		Assert.That(q.Password, Is.EqualTo("geheim"));
		Assert.That(q.SaveSecrets, Is.True);
	}


	/// <summary>Tests that passwords are removed from the enhanced connection string unless secrets are saved.</summary>
	[Test]
	public void EnhancedConnectionString_RemovesPasswords()
	{
		TestProvider p = new() { DataSource = "a.db", EnhancedConnectionString = "Data Source=b.db;Password=geheim;Default Timeout=5" };
		DdnElement e = Ddn.Create();

		Assert.That(p.ConnectionString, Does.Contain("b.db").And.Not.Contain("a.db"));

		p.Save(e);
		TestProvider q = (TestProvider) DbProviders.Load(e);
		Assert.That(q.EnhancedConnectionString, Does.Contain("b.db").And.Contain("5").And.Not.Contain("geheim"));
		Assert.That(p.EnhancedConnectionString, Does.Contain("geheim"));

		p.SaveSecrets = true;
		p.Save(e);
		Assert.That(((TestProvider) DbProviders.Load(e)).EnhancedConnectionString, Does.Contain("geheim"));
	}


	/// <summary>Tests that unknown providers keep their data.</summary>
	[Test]
	public async Task Load_UnknownProvider_PreservesData()
	{
		DdnElement e = Ddn.Create();
		e.Set("provider", "does.not.exist");
		e.Set("id", "abc");
		e.Set("Name", "Fremd");
		e.Set("server", "db.example.org");

		IDbProvider p = DbProviders.Load(e);
		Assert.That(p, Is.Not.InstanceOf<TestProvider>());
		Assert.That(p.Descriptor.IsAvailable, Is.False);
		Assert.That(p.Id, Is.EqualTo("abc"));
		Assert.That(p.Name, Is.EqualTo("Fremd"));
		await Assert.ThrowsAsync<NotSupportedException>(() => p.OpenAsync());

		DdnElement f = Ddn.Create();
		p.Save(f);
		Assert.That(f["provider"].Value, Is.EqualTo("does.not.exist"));
		Assert.That(f["id"].Value, Is.EqualTo("abc"));
		Assert.That(f["server"].Value, Is.EqualTo("db.example.org"));

		IDbProvider c = p.Clone(true);
		DdnElement g = Ddn.Create();
		c.Save(g);
		Assert.That(c.Id, Is.Not.EqualTo("abc"));
		Assert.That(g["server"].Value, Is.EqualTo("db.example.org"));
	}


	/// <summary>Tests cloning with and without a new identifier.</summary>
	[Test]
	public void Clone_KeepsSettingsAndId()
	{
		TestProvider p = new() { Name = "Test", Timeout = 7, Password = "geheim" };

		TestProvider same = (TestProvider) p.Clone();
		TestProvider other = (TestProvider) p.Clone(true);

		Assert.That(same, Is.Not.SameAs(p));
		Assert.That(same.Id, Is.EqualTo(p.Id));
		Assert.That(other.Id, Is.Not.EqualTo(p.Id));
		Assert.That(other.Timeout, Is.EqualTo(7));
		Assert.That(other.Password, Is.EqualTo("geheim"));
		Assert.That(other.Parent, Is.Null);
	}


	/// <summary>Tests the state events of opening and closing.</summary>
	[Test]
	public async Task OpenClose_RaisesStateEvents()
	{
		await using TestProvider p = new();
		List<(DbProviderState Old, DbProviderState New)> states = new();
		p.StateChanged += (_, e) => states.Add((e.OldState, e.NewState));

		await p.OpenAsync();
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(p.Connection.State, Is.EqualTo(ConnectionState.Open));

		await p.OpenAsync();
		await p.CloseAsync();
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.Throws<InvalidOperationException>(() => _ = p.Connection);

		Assert.That(states, Is.EqualTo(new[] { (DbProviderState.CLOSED, DbProviderState.OPENING),
											   (DbProviderState.OPENING, DbProviderState.OPEN),
											   (DbProviderState.OPEN, DbProviderState.CLOSED) }));
	}


	/// <summary>Tests that a failing open returns to the closed state.</summary>
	[Test]
	public async Task Open_Failure_ReturnsToClosed()
	{
		await using TestProvider p = new() { DataSource = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "x", "missing.db") + ";Mode=ReadOnly" };

		await Assert.CatchAsync<Exception>(() => p.OpenAsync());
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
	}


	/// <summary>Tests transactions and their events.</summary>
	[Test]
	public async Task Transactions_RaiseEvents()
	{
		await using TestProvider p = new();
		List<DbTransactionChange> changes = new();
		p.TransactionChanged += (_, e) => changes.Add(e.Change);

		await p.OpenAsync();
		using(DbCommand cmd = p.Connection.CreateCommand())
		{
			cmd.CommandText = "CREATE TABLE t (a INTEGER)";
			await cmd.ExecuteNonQueryAsync();
		}

		await p.BeginTransactionAsync();
		Assert.That(p.Transaction, Is.Not.Null);
		await Assert.ThrowsAsync<InvalidOperationException>(() => p.BeginTransactionAsync());
		await _InsertAsync(p);
		await p.RollbackAsync();
		Assert.That(await _CountAsync(p), Is.EqualTo(0));

		await p.BeginTransactionAsync();
		await _InsertAsync(p);
		await p.CommitAsync();
		Assert.That(p.Transaction, Is.Null);
		Assert.That(await _CountAsync(p), Is.EqualTo(1));
		await Assert.ThrowsAsync<InvalidOperationException>(() => p.CommitAsync());

		await p.BeginTransactionAsync();
		await p.CloseAsync();

		Assert.That(changes, Is.EqualTo(new[] { DbTransactionChange.BEGUN, DbTransactionChange.ROLLED_BACK,
												DbTransactionChange.BEGUN, DbTransactionChange.COMMITTED,
												DbTransactionChange.BEGUN, DbTransactionChange.ROLLED_BACK }));
	}


	/// <summary>Tests that an extra connection is independent of the provider state.</summary>
	[Test]
	public async Task OpenConnection_IsIndependent()
	{
		await using TestProvider p = new();
		await using DbConnection cn = await p.OpenConnectionAsync();

		Assert.That(cn.State, Is.EqualTo(ConnectionState.Open));
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		await Assert.DoesNotThrowAsync(() => p.TestAsync());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Inserts a row into the test table.</summary>
	/// <param name="p">Provider.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _InsertAsync(TestProvider p)
	{
		using DbCommand cmd = p.Connection.CreateCommand();
		cmd.Transaction = p.Transaction;
		cmd.CommandText = "INSERT INTO t (a) VALUES (1)";
		await cmd.ExecuteNonQueryAsync();
	}


	/// <summary>Counts the rows of the test table.</summary>
	/// <param name="p">Provider.</param>
	/// <returns>Returns the number of rows.</returns>
	private static async Task<long> _CountAsync(TestProvider p)
	{
		using DbCommand cmd = p.Connection.CreateCommand();
		cmd.Transaction = p.Transaction;
		cmd.CommandText = "SELECT COUNT(*) FROM t";
		return (long) (await cmd.ExecuteScalarAsync())!;
	}
}
