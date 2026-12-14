namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class tests partitioned tables and partitions of PostgreSQL: their definitions for the table editor, the
///          statements that create and change them, and attaching and detaching partitions.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string.
///          Each test works in a schema of its own, which is dropped afterwards.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlPartitionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script of the partitioned table <c>sale</c> with the partition <c>sale_2024</c>.</summary>
	private const string _SCRIPT = "CREATE TABLE sale (id int NOT NULL, sold date NOT NULL, amount numeric DEFAULT 0, note text, PRIMARY KEY (id, sold)) PARTITION BY RANGE (sold); " +
								   "CREATE TABLE sale_2024 PARTITION OF sale FOR VALUES FROM ('2024-01-01') TO ('2025-01-01'); " +
								   "INSERT INTO sale VALUES (1, '2024-03-01', 10, 'a'), (2, '2024-07-01', 20, NULL);";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
	}


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTestAsync()
	{
		if(_Provider is null) { return; }

		try { await _QueryAsync("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE"); }
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a child of an item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name or display name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = (children.FirstOrDefault(m => m.Name == name) ?? children.FirstOrDefault(m => m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " in " + item.Name);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server with a new schema, or ignores the test if no server is configured.</summary>
	/// <param name="script">Script that is run in the schema.</param>
	/// <returns>Returns the schema item.</returns>
	private async Task<PostgreSqlSchemaItem> _OpenAsync(string script = _SCRIPT)
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..10];
		await _QueryAsync("CREATE SCHEMA " + _Schema);
		if(script.Length > 0) { await _QueryAsync("SET search_path = " + _Schema + "; " + script); }

		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		await _Provider.OpenAsync();
		return (PostgreSqlSchemaItem) await _ChildAsync(await _ChildAsync(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Runs SQL on a connection of its own.</summary>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns the first column of the rows.</returns>
	private async Task<List<string?>> _QueryAsync(string sql)
	{
		await using NpgsqlConnection connection = new(_ConnectionString);
		await connection.OpenAsync();
		await using NpgsqlCommand cmd = new(sql, connection);
		await using NpgsqlDataReader re = await cmd.ExecuteReaderAsync();

		List<string?> rval = [];
		while(await re.ReadAsync()) { rval.Add(re.IsDBNull(0) ? null : Convert.ToString(re.GetValue(0), System.Globalization.CultureInfo.InvariantCulture)); }
		return rval;
	}


	/// <summary>Executes statements on the catalog connection.</summary>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private Task _ApplyAsync(IReadOnlyList<string> statements)
	{
		return ((CatalogBase) _Provider!.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Reads the definition of a table of the schema.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the definition.</returns>
	private async Task<PostgreSqlTableDefinition> _LoadAsync(string name)
	{
		PostgreSqlTableDefinition? rval = await PostgreSqlTableDefinition.LoadAsync(_Provider!.Catalog, _Schema, name);
		Assert.That(rval, Is.Not.Null, name);
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the bounds and their templates.</summary>
	[Test]
	public void Bounds()
	{
		Assert.Multiple(() =>
		{
			Assert.That(PostgreSqlTableDefinition.GetSqlBound("FROM (1) TO (5)"), Is.EqualTo("FOR VALUES FROM (1) TO (5)"));
			Assert.That(PostgreSqlTableDefinition.GetSqlBound(" for values in (1, 2) "), Is.EqualTo("for values in (1, 2)"));
			Assert.That(PostgreSqlTableDefinition.GetSqlBound("default"), Is.EqualTo("DEFAULT"));
			Assert.That(PostgreSqlTableDefinition.GetSqlBound("  "), Is.Empty);
			Assert.That(PostgreSqlTableDefinition.GetSqlBound(null), Is.Empty);
			Assert.That(PostgreSqlTableDefinition.GetBoundTemplate(PostgreSqlTableDefinition.RANGE), Is.EqualTo("FOR VALUES FROM () TO ()"));
			Assert.That(PostgreSqlTableDefinition.GetBoundTemplate(PostgreSqlTableDefinition.LIST), Is.EqualTo("FOR VALUES IN ()"));
			Assert.That(PostgreSqlTableDefinition.GetBoundTemplate(PostgreSqlTableDefinition.HASH), Is.EqualTo("FOR VALUES WITH (MODULUS 2, REMAINDER 0)"));
			Assert.That(PostgreSqlTableDefinition.GetBoundTemplate(null), Is.Empty);
		});
	}


	/// <summary>Tests a new partitioned table and changes of a partitioned table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task PartitionedTable()
	{
		await _OpenAsync(string.Empty);

		PostgreSqlTableDefinition created = new(_Schema, "measure") { PartitionStrategy = PostgreSqlTableDefinition.LIST };
		created.Columns.Add(new PostgreSqlColumnDefinition("region", "text") { IsNotNull = true });
		created.Columns.Add(new PostgreSqlColumnDefinition("value", "numeric"));
		Assert.That(created.GetError(null), Does.Contain("partition key"));
		created.PartitionKey = "lower(region)";
		Assert.That(created.GetError(null), Is.Null);
		Assert.That(created.GetStatements(null)[0], Does.EndWith("\n)\nPARTITION BY LIST (lower(region))"));
		await _ApplyAsync(created.GetStatements(null));

		PostgreSqlTableDefinition loaded = await _LoadAsync("measure");
		Assert.That((loaded.ReadOnlyReason, loaded.PartitionStrategy, loaded.PartitionKey, loaded.PartitionOf), Is.EqualTo(((string?) null, "LIST", "lower(region)", (string?) null)));

		PostgreSqlTableDefinition changed = loaded.Clone();
		changed.Columns.Add(new PostgreSqlColumnDefinition("unit", "text") { Default = "'kg'" });
		changed.Comment = "Measures";
		Assert.That(changed.GetStatements(loaded), Is.EqualTo(new[] { "ALTER TABLE " + _Schema + ".measure ADD COLUMN unit text DEFAULT 'kg'", "COMMENT ON TABLE " + _Schema + ".measure IS 'Measures'" }));
		await _ApplyAsync(changed.GetStatements(loaded));
		Assert.That((await _LoadAsync("measure")).Columns.Select(m => m.Name), Is.EqualTo(new[] { "region", "value", "unit" }));

		changed.PartitionStrategy = PostgreSqlTableDefinition.HASH;
		Assert.That(changed.GetError(loaded), Does.Contain("cannot change the partitioning"));
		changed.PartitionStrategy = PostgreSqlTableDefinition.LIST;
		changed.PartitionKey = "region";
		Assert.That(changed.GetError(loaded), Does.Contain("cannot change the partitioning"));
		changed.PartitionStrategy = "RANDOM";
		Assert.That(changed.GetError(null), Does.Contain("RANGE, LIST or HASH"));
	}


	/// <summary>Tests a new partition: the columns of the partitioned table, own defaults, constraints and comments.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task NewPartition()
	{
		await _OpenAsync();
		PostgreSqlTableDefinition parent = await _LoadAsync("sale");
		Assert.That((parent.PartitionStrategy, parent.PartitionKey, parent.ReadOnlyReason), Is.EqualTo(("RANGE", "sold", (string?) null)));
		PostgreSqlTableDefinition plain = await _LoadAsync("sale_2024");
		Assert.That(() => PostgreSqlTableDefinition.CreatePartition(plain, "x"), Throws.ArgumentException);

		PostgreSqlTableDefinition p = PostgreSqlTableDefinition.CreatePartition(parent, "sale_2025");
		string q = _Schema + ".sale_2025";
		Assert.That((p.PartitionOf, p.PartitionBound), Is.EqualTo((_Schema + ".sale", "FOR VALUES FROM () TO ()")));
		Assert.That(p.Columns.Select(m => (m.Name, m.IsInherited, m.IsExisting)), Is.EqualTo(new[] { ("id", true, false), ("sold", true, false), ("amount", true, false), ("note", true, false) }));
		Assert.That(p.PrimaryKey, Is.Empty, "The partition gets the primary key of the partitioned table.");

		p.PartitionBound = "FROM ('2025-01-01') TO ('2026-01-01')";
		p.Columns[2].Default = "1";
		p.Columns[3].IsNotNull = true;
		p.Columns[3].Comment = "Note";
		p.Checks.Add(new PostgreSqlCheckConstraint("amount >= 0", "sale_2025_amount"));
		p.Comment = "2025";
		Assert.That(p.GetError(null), Is.Null);
		Assert.That(p.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE TABLE " + q + " PARTITION OF " + _Schema + ".sale\n    FOR VALUES FROM ('2025-01-01') TO ('2026-01-01')",
			"ALTER TABLE " + q + " ALTER COLUMN amount DROP DEFAULT",
			"ALTER TABLE " + q + " ALTER COLUMN amount SET DEFAULT 1",
			"ALTER TABLE " + q + " ALTER COLUMN note SET NOT NULL",
			"ALTER TABLE " + q + " ADD CONSTRAINT sale_2025_amount CHECK (amount >= 0)",
			"COMMENT ON TABLE " + q + " IS '2025'",
			"COMMENT ON COLUMN " + q + ".note IS 'Note'"
		}));
		await _ApplyAsync(p.GetStatements(null));

		PostgreSqlTableDefinition loaded = await _LoadAsync("sale_2025");
		Assert.That((loaded.ReadOnlyReason, loaded.PartitionOf, loaded.PartitionBound), Is.EqualTo(((string?) null, _Schema + ".sale", "FOR VALUES FROM ('2025-01-01') TO ('2026-01-01')")));
		Assert.That(loaded.Columns.All(m => m.IsInherited), Is.True);
		Assert.That(loaded.Columns.Select(m => m.Default), Is.EqualTo(new[] { null, null, "1", null }));
		Assert.That(loaded.Columns[3].IsNotNull, Is.True);
		Assert.That(loaded.Checks.Select(m => m.Name), Is.EqualTo(new[] { "sale_2025_amount" }));
		Assert.That(loaded.OtherConstraints, Has.Count.EqualTo(1), "The inherited primary key is kept as it is.");
		Assert.That(loaded.Clone().GetStatements(loaded), Is.Empty);

		await _QueryAsync("INSERT INTO " + _Schema + ".sale (id, sold, note) VALUES (3, '2025-02-01', 'b')");
		Assert.That(await _QueryAsync("SELECT tableoid::regclass::text || ':' || amount FROM " + _Schema + ".sale WHERE id = 3"), Is.EqualTo(new[] { _Schema + ".sale_2025:0" }),
					"Rows inserted through the partitioned table get its defaults.");

		PostgreSqlTableDefinition wrong = PostgreSqlTableDefinition.CreatePartition(parent, "sale_x");
		Assert.That(wrong.GetError(null), Is.Null, "The template has a bound.");
		wrong.PartitionBound = " ";
		Assert.That(wrong.GetError(null), Does.Contain("needs a bound"));
		wrong.PartitionBound = "DEFAULT";
		wrong.Columns.Add(new PostgreSqlColumnDefinition("extra", "int"));
		Assert.That(wrong.GetError(null), Does.Contain("extra"));
		wrong.Columns.RemoveAt(4);
		wrong.RenameColumn(wrong.Columns[3], "remark");
		Assert.That(wrong.GetError(null), Does.Contain("belongs to the partitioned table"));
	}


	/// <summary>Tests changes of an existing partition: the bound, defaults, and the columns that cannot be changed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ChangePartition()
	{
		await _OpenAsync();
		PostgreSqlTableDefinition loaded = await _LoadAsync("sale_2024");
		string q = _Schema + ".sale_2024", parent = _Schema + ".sale";
		Assert.That(loaded.PartitionStrategy, Is.Null);

		PostgreSqlTableDefinition changed = loaded.Clone();
		changed.PartitionBound = "FROM ('2023-01-01') TO ('2025-01-01')";
		changed.Columns[3].Default = "'-'";
		changed.Name = "sale_2023_24";
		q = _Schema + ".sale_2023_24";
		Assert.That(changed.GetStatements(loaded), Is.EqualTo(new[]
		{
			"ALTER TABLE " + _Schema + ".sale_2024 RENAME TO sale_2023_24",
			"ALTER TABLE " + parent + " DETACH PARTITION " + q,
			"ALTER TABLE " + parent + " ATTACH PARTITION " + q + " FOR VALUES FROM ('2023-01-01') TO ('2025-01-01')",
			"ALTER TABLE " + q + " ALTER COLUMN note SET DEFAULT '-'"
		}));
		await _ApplyAsync(changed.GetStatements(loaded));
		PostgreSqlTableDefinition again = await _LoadAsync("sale_2023_24");
		Assert.That(again.PartitionBound, Is.EqualTo("FOR VALUES FROM ('2023-01-01') TO ('2025-01-01')"));
		Assert.That(await _QueryAsync("SELECT count(*) FROM " + parent), Is.EqualTo(new[] { "2" }));

		PostgreSqlTableDefinition narrow = again.Clone();
		narrow.PartitionBound = "FROM ('2024-06-01') TO ('2025-01-01')";
		await Assert.CatchAsync(() => _ApplyAsync(narrow.GetStatements(again)), "A row is outside the bound.");
		Assert.That((await _LoadAsync("sale_2023_24")).PartitionOf, Is.EqualTo(parent), "The transaction is rolled back.");

		PostgreSqlTableDefinition column = again.Clone();
		column.Columns[2].Type = "bigint";
		Assert.That(column.GetError(again), Does.Contain("amount").And.Contain("belongs to the partitioned table"));
		column = again.Clone();
		column.Columns.RemoveAt(3);
		Assert.That(column.GetError(again), Does.Contain("note"));
	}


	/// <summary>Tests sub-partitions, the default partition and hash partitions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SubPartitions()
	{
		await _OpenAsync();
		PostgreSqlTableDefinition parent = await _LoadAsync("sale");

		PostgreSqlTableDefinition sub = PostgreSqlTableDefinition.CreatePartition(parent, "sale_2026");
		sub.PartitionBound = "FROM ('2026-01-01') TO ('2027-01-01')";
		sub.PartitionStrategy = PostgreSqlTableDefinition.HASH;
		sub.PartitionKey = "id";
		Assert.That(sub.GetStatements(null)[0], Does.EndWith("FOR VALUES FROM ('2026-01-01') TO ('2027-01-01')\nPARTITION BY HASH (id)"));
		await _ApplyAsync(sub.GetStatements(null));

		PostgreSqlTableDefinition middle = await _LoadAsync("sale_2026");
		Assert.That((middle.PartitionOf, middle.PartitionStrategy, middle.PartitionKey), Is.EqualTo((_Schema + ".sale", "HASH", "id")));
		PostgreSqlTableDefinition h0 = PostgreSqlTableDefinition.CreatePartition(middle, "sale_2026_h0");
		Assert.That(h0.PartitionBound, Is.EqualTo("FOR VALUES WITH (MODULUS 2, REMAINDER 0)"));
		await _ApplyAsync(h0.GetStatements(null));
		Assert.That((await _LoadAsync("sale_2026_h0")).PartitionOf, Is.EqualTo(_Schema + ".sale_2026"));

		PostgreSqlTableDefinition rest = PostgreSqlTableDefinition.CreatePartition(parent, "sale_other");
		rest.PartitionBound = "default";
		await _ApplyAsync(rest.GetStatements(null));
		Assert.That((await _LoadAsync("sale_other")).PartitionBound, Is.EqualTo("DEFAULT"));
	}


	/// <summary>Tests the catalog: the partitioned table of a partition, detaching and the tables that can be attached.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task AttachDetach()
	{
		PostgreSqlSchemaItem schema = await _OpenAsync(_SCRIPT + " CREATE TABLE sale_old (id int NOT NULL, sold date NOT NULL, amount numeric, note text);");
		PostgreSqlTableItem sale = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(schema, "Tables"), "sale");
		PostgreSqlTableItem partition = (PostgreSqlTableItem) await _ChildAsync(await _ChildAsync(sale, "Partitions"), "sale_2024");
		Assert.That(partition.PartitionedTable, Is.SameAs(sale));
		Assert.That(sale.PartitionedTable, Is.Null);
		Assert.That(sale.Actions.Any(m => m.Key == "detach"), Is.False);

		CatalogSqlAction detach = partition.Actions.OfType<CatalogSqlAction>().Single(m => m.Key == "detach");
		Assert.That(detach.Options, Is.EqualTo(CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_OWNER));
		Assert.That(detach.GetSql(partition), Is.EqualTo("ALTER TABLE " + _Schema + ".sale DETACH PARTITION " + _Schema + ".sale_2024"));

		IReadOnlyList<(string QualifiedName, string Name)> tables = await sale.GetAttachableTablesAsync();
		Assert.That(tables.Where(m => m.QualifiedName.StartsWith(_Schema + ".", StringComparison.Ordinal)), Is.EqualTo(new[] { (_Schema + ".sale_old", "sale_old") }));

		await _ApplyAsync([detach.GetSql(partition)!]);
		Assert.That((await _LoadAsync("sale_2024")).PartitionOf, Is.Null);
		Assert.That((await sale.GetAttachableTablesAsync()).Select(m => m.Name), Does.Contain("sale_2024").And.Contain("sale_old"));

		await _ApplyAsync(["ALTER TABLE " + _Schema + ".sale ATTACH PARTITION " + _Schema + ".sale_old " + PostgreSqlTableDefinition.GetSqlBound("FROM ('2020-01-01') TO ('2024-01-01')")]);
		Assert.That((await _LoadAsync("sale_old")).PartitionOf, Is.EqualTo(_Schema + ".sale"));
	}
}
