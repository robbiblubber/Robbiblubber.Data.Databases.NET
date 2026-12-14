namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class runs the tests of <see cref="MySqlBaseTests"/> for MariaDB and tests what is special to MariaDB.</summary>
/// <remarks>The tests that need a server run only if the environment variable <c>RQOON_TEST_MARIADB</c> holds a connection string,
///          for example <c>Server=localhost;User ID=rqoon;Password=…</c>.</remarks>
[TestFixture]
[NonParallelizable]
public class MariaDbTests: MySqlBaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the MySQL and MariaDB providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new MySql.MySqlProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseTests                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _EnvironmentVariable
	{
		get { return "RQOON_TEST_MARIADB"; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseLanguage _Language
	{
		get { return MariaDbLanguage.Instance; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseFlavor _Flavor
	{
		get { return MySqlBaseFlavor.MARIADB; }
	}


	/// <inheritdoc/>
	protected override MySqlBaseProvider _CreateProvider()
	{
		return new MariaDbProvider();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered.</summary>
	[Test]
	public void Discover_FindsMariaDb()
	{
		Assert.That(DbProviders.Discover(typeof(MariaDbProvider).Assembly), Has.Some.InstanceOf<MariaDbProviderDescriptor>());
		Assert.That(DbProviders.Create("MariaDB"), Is.InstanceOf<MariaDbProvider>());
		Assert.That(DbProviders.Find("mariadb")!.Language, Is.SameAs(MariaDbLanguage.Instance));
		Assert.That(DbProviders.Find("mariadb")!.Settings.Select(m => m.Name), Does.Contain("Host").And.Contain("ServerSpn").And.Not.Contain("AllowPublicKeyRetrieval"));
	}


	/// <summary>Tests the functions and types of MariaDB.</summary>
	[Test]
	public void Signatures_MariaDb()
	{
		Assert.That(MariaDbLanguage.Instance.GetSignatures("setval"), Has.Count.EqualTo(2));
		Assert.That(MariaDbLanguage.Instance.GetSignatures("concat_ws"), Has.Count.EqualTo(1));
		Assert.That(MariaDbLanguage.Instance.GetSignatures("uuid_to_bin"), Is.Empty);
		Assert.That(MariaDbLanguage.Instance.Functions.Contains("NEXTVAL") && MariaDbLanguage.Instance.Functions.Contains("CONCAT"), Is.True);
		Assert.That(MariaDbLanguage.Instance.Functions.Contains("JSON_PRETTY"), Is.False);
		Assert.That(MariaDbLanguage.Instance.DataTypes, Does.Contain("INET6").And.Contain("UUID"));
	}


	/// <summary>Tests the service principal in the connection string.</summary>
	[Test]
	public void ConnectionString_ServerSpn()
	{
		MariaDbProvider p = new() { Host = "x", ServerSpn = "mariadb/db.example.org" };
		Assert.That(p.ConnectionString, Does.Contain("mariadb/db.example.org"));
	}


	/// <summary>Tests a compound statement and a sequence, which only MariaDB has.</summary>
	[Test]
	public async Task Execute_CompoundAndSequence()
	{
		MySqlBaseProvider p = await _OpenAsync();
		SqlRun run = new("x");
		await run.CollectAsync(p.Descriptor.CreateInterpreter(p).ExecuteAsync("BEGIN NOT ATOMIC DECLARE x INT DEFAULT 2; SELECT x * 3; END;\n" + "CREATE TEMPORARY SEQUENCE s START WITH 5; SELECT NEXTVAL(s), NEXTVAL(s)"));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(Convert.ToInt64(run.Tables[0].Rows[0][0]), Is.EqualTo(6));
		Assert.That(Convert.ToInt64(run.Tables[1].Rows[0][1]), Is.EqualTo(6));
	}



	/// <summary>Tests the catalog objects that only MariaDB has: sequences, system-versioned tables, column-level CHECK constraints
	///          and ignored indexes.</summary>
	[Test]
	public async Task Catalog_MariaDbObjects()
	{
		MySqlBaseProvider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE SEQUENCE sq START WITH 10 INCREMENT BY 5; CREATE TABLE ver (id INT PRIMARY KEY, x INT) WITH SYSTEM VERSIONING; " +
							   "CREATE TABLE cc (a INT CHECK (a < 10), b INT, KEY ix_b (b) IGNORED)");

		ICatalogItem sq = (await p.Catalog.FindAsync("sq", CatalogKind.Sequence))!;
		Assert.That(sq.Parent!.Name, Is.EqualTo("Sequences"));
		Assert.That(await p.Catalog.FindAsync("sq", CatalogKind.Table), Is.Null);
		Assert.That(await sq.GetDefinitionAsync(), Does.StartWith("CREATE SEQUENCE `sq` start with 10").And.EndWith(";\n"));
		IReadOnlyList<CatalogProperty> props = await sq.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "start").Value, Is.EqualTo(10L));
		Assert.That(props.Single(m => m.Key == "increment").Value, Is.EqualTo(5L));

		MySqlBaseTableItem ver = (MySqlBaseTableItem) (await p.Catalog.FindAsync("ver", CatalogKind.Table))!;
		Assert.That(ver.IsSystemVersioned, Is.True);
		Assert.That((await ver.GetPropertiesAsync()).Single(m => m.Key == "systemversioning").Value, Is.EqualTo(true));
		Assert.That((await ver.GetColumnsAsync()).Select(m => m.Name), Is.EqualTo(new[] { "id", "x" }));

		ICatalogItem cc = (await p.Catalog.FindAsync("cc", CatalogKind.Table))!;
		IReadOnlyList<ICatalogItem> folders = await cc.GetChildrenAsync();
		IConstraintItem check = (await folders.Single(m => m.Name == "Constraints").GetChildrenAsync()).Cast<IConstraintItem>().Single();
		Assert.That(check.Name, Is.EqualTo("a"));
		Assert.That(check.Expression, Is.EqualTo("`a` < 10"));
		Assert.That((await check.GetPropertiesAsync()).Single(m => m.Key == "level").Value, Is.EqualTo("Column"));
		Assert.That(await check.GetDefinitionAsync(), Is.EqualTo("ALTER TABLE " + cc.Parent!.Parent!.Name + ".cc\n    ADD CONSTRAINT `a` CHECK (`a` < 10);\n"));

		ICatalogItem index = (await folders.Single(m => m.Name == "Indexes").GetChildrenAsync()).Single();
		Assert.That(index.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That((await index.GetPropertiesAsync()).Single(m => m.Key == "ignored").Value, Is.EqualTo(true));
		Assert.That(await index.GetDefinitionAsync(), Does.Contain("ADD KEY `ix_b` (`b`) IGNORED;"));
	}


	/// <summary>Tests system-versioned tables in the table definition: creating, changing, removing and adding the versioning, and
	///          tables with explicit period columns, which are read-only.</summary>
	[Test]
	public async Task TableDefinition_SystemVersioning()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		string db = MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT DATABASE()", CancellationToken.None))[0][0])!;

		MySqlBaseTableDefinition d = new(catalog, db, "ver") { IsSystemVersioned = true };
		Assert.That(d.SupportsSystemVersioning, Is.True);
		d.Columns.Add(new MySqlBaseColumnDefinition("id", "int") { IsNotNull = true });
		d.Columns.Add(new MySqlBaseColumnDefinition("x", "int"));
		d.PrimaryKey.Add("id");
		Assert.That(d.GetStatements(null).Single(), Does.EndWith(") WITH SYSTEM VERSIONING"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));
		await _ExecuteAsync(p, "INSERT INTO ver VALUES (1, 1); UPDATE ver SET x = 2");

		MySqlBaseTableDefinition r = (await MySqlBaseTableDefinition.LoadAsync(catalog, db, "ver"))!;
		Assert.That(r.IsSystemVersioned, Is.True);
		MySqlBaseTableDefinition e = r.Clone();
		e.Columns[1].Type = "bigint";
		e.Columns.Add(new MySqlBaseColumnDefinition("y", "int"));
		IReadOnlyList<string> sql = e.GetStatements(r);
		Assert.That(sql.Single(), Does.StartWith("SET STATEMENT system_versioning_alter_history = KEEP FOR ALTER TABLE " + db + ".ver "));
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT COUNT(*) FROM ver FOR SYSTEM_TIME ALL", CancellationToken.None))[0][0]), Is.EqualTo(2));

		r = (await MySqlBaseTableDefinition.LoadAsync(catalog, db, "ver"))!;
		e = r.Clone();
		e.IsSystemVersioned = false;
		e.Comment = "plain";
		sql = e.GetStatements(r);
		Assert.That(sql[0], Is.EqualTo("ALTER TABLE " + db + ".ver DROP SYSTEM VERSIONING"));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseTableDefinition.LoadAsync(catalog, db, "ver"))!;
		Assert.That(r.IsSystemVersioned, Is.False);
		Assert.That(r.Comment, Is.EqualTo("plain"));

		e = r.Clone();
		e.IsSystemVersioned = true;
		sql = e.GetStatements(r);
		Assert.That(sql.Single(), Is.EqualTo("ALTER TABLE " + db + ".ver ADD SYSTEM VERSIONING"));
		await catalog.ExecuteScriptAsync(sql);
		r = (await MySqlBaseTableDefinition.LoadAsync(catalog, db, "ver"))!;
		Assert.That(r.IsSystemVersioned, Is.True);
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		await _ExecuteAsync(p, "CREATE TABLE per (id INT, rs TIMESTAMP(6) GENERATED ALWAYS AS ROW START, re TIMESTAMP(6) GENERATED ALWAYS AS ROW END, " +
							   "PERIOD FOR SYSTEM_TIME (rs, re)) WITH SYSTEM VERSIONING");
		MySqlBaseTableDefinition per = (await MySqlBaseTableDefinition.LoadAsync(catalog, db, "per"))!;
		Assert.That(per.ReadOnlyReason, Is.Not.Null);
		Assert.That(per.GetError(per), Is.EqualTo(per.ReadOnlyReason));
	}


	/// <summary>Tests reading, creating and changing sequences.</summary>
	[Test]
	public async Task SequenceDefinition_Apply()
	{
		MySqlBaseProvider p = await _OpenAsync();
		MySqlBaseCatalog catalog = (MySqlBaseCatalog) p.Catalog;
		string db = MySqlBaseCatalog._String((await catalog._QueryAsync("SELECT DATABASE()", CancellationToken.None))[0][0])!;

		Assert.That(await MySqlBaseSequenceDefinition.LoadAsync(catalog, db, "missing"), Is.Null);
		MySqlBaseSequenceDefinition d = new(catalog, db, "sq") { Start = 10, Increment = 5, MinValue = 1, MaxValue = 1000, Cache = 0, IsCycle = true, Comment = "test" };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("CREATE SEQUENCE " + db + ".sq\n    START WITH 10\n    INCREMENT BY 5\n    MINVALUE 1\n    MAXVALUE 1000\n" +
																"    CACHE 0\n    CYCLE\n    COMMENT='test'"));
		await catalog.ExecuteScriptAsync(d.GetStatements(null));

		MySqlBaseSequenceDefinition r = (await MySqlBaseSequenceDefinition.LoadAsync(catalog, db, "sq"))!;
		Assert.That(new[] { r.Start, r.Increment, r.MinValue, r.MaxValue, r.Cache }, Is.EqualTo(new long[] { 10, 5, 1, 1000, 0 }));
		Assert.That(r.IsCycle, Is.True);
		Assert.That(r.Comment, Is.EqualTo("test"));
		Assert.That(r.NextValue, Is.EqualTo(10));
		Assert.That(r.Clone().GetStatements(r), Is.Empty);

		MySqlBaseSequenceDefinition e = r.Clone();
		e.Name = "sq2";
		e.Increment = 2;
		e.IsCycle = false;
		e.Restart = 50;
		e.Comment = null;
		IReadOnlyList<string> sql = e.GetStatements(r);
		Assert.That(sql, Is.EqualTo(new[] { "RENAME TABLE " + db + ".sq TO " + db + ".sq2", "ALTER SEQUENCE " + db + ".sq2 INCREMENT BY 2 NOCYCLE RESTART WITH 50",
											"ALTER TABLE " + db + ".sq2 COMMENT=''" }));
		await catalog.ExecuteScriptAsync(sql);
		Assert.That(MySqlBaseCatalog._Long((await catalog._QueryAsync("SELECT NEXT VALUE FOR " + db + ".sq2", CancellationToken.None))[0][0]), Is.EqualTo(50));
		r = (await MySqlBaseSequenceDefinition.LoadAsync(catalog, db, "sq2"))!;
		Assert.That(r.Increment, Is.EqualTo(2));
		Assert.That(r.IsCycle, Is.False);
		Assert.That(r.Comment, Is.Null);

		MySqlBaseSequenceDefinition error(Action<MySqlBaseSequenceDefinition> change)
		{
			MySqlBaseSequenceDefinition rval = d.Clone();
			change(rval);
			return rval;
		}
		Assert.That(error(m => m.Name = "").GetError(null), Is.Not.Null);
		Assert.That(error(m => m.Increment = 0).GetError(null), Is.Not.Null);
		Assert.That(error(m => m.MinValue = 1000).GetError(null), Is.Not.Null);
		Assert.That(error(m => m.Start = 0).GetError(null), Is.Not.Null);
		Assert.That(error(m => m.Restart = 2000).GetError(null), Is.Not.Null);
		Assert.That(error(m => m.Cache = -1).GetError(null), Is.Not.Null);
	}
}
