namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL table editor and its commands. The tests need a PostgreSQL server; its connection
///          string is read from the environment variable <c>RQOON_TEST_POSTGRESQL</c>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlTableEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script that creates the test objects.</summary>
	private const string _SCRIPT = """
		CREATE TABLE article (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name text NOT NULL UNIQUE,
							  price numeric(10, 2) DEFAULT 0 CONSTRAINT price_positive CHECK (price >= 0));
		CREATE TABLE "Order Item" (id serial PRIMARY KEY, article_id int REFERENCES article (id) ON DELETE CASCADE, note text);
		CREATE TABLE measure (id int, day date) PARTITION BY RANGE (day);
		CREATE TABLE measure_2024 PARTITION OF measure FOR VALUES FROM ('2024-01-01') TO ('2025-01-01');
		CREATE TABLE measure_old (id int, day date);
		CREATE VIEW article_names AS SELECT name FROM article;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		CatalogCommands.Discover(typeof(PostgreSqlVisuals).Assembly);
	}


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Execute("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(20);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		task.GetAwaiter().GetResult();
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}


	/// <summary>Gets a child item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
	}


	/// <summary>Gets the keys of the commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Command kind.</param>
	/// <returns>Returns the keys, without the commands for rules and policies, which the security tests check.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => (m.Kind == kind) && m.Key is not ("new.rule" or "new.policy")).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and checks that it has no errors.</summary>
	/// <param name="script">Script.</param>
	private void _Execute(string script)
	{
		SqlRun run = new(script);
		_Wait(run.CollectAsync(_Provider!.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script)));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty, script);
	}


	/// <summary>Opens a provider for the test server with the test objects in a new schema, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the schema item.</returns>
	private PostgreSqlSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		_Wait(_Provider.OpenAsync());
		_Execute("CREATE SCHEMA " + _Schema);
		_Execute(_SCRIPT);

		return (PostgreSqlSchemaItem) _Child(_Child(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Gets a table of the test schema.</summary>
	/// <param name="schema">Schema item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the table.</returns>
	private static PostgreSqlTableItem _Table(ICatalogItem schema, string name)
	{
		return (PostgreSqlTableItem) _Child(_Child(schema, "Tables"), name);
	}


	/// <summary>Creates an editor for an existing table.</summary>
	/// <param name="table">Table.</param>
	/// <param name="column">Column that is selected, NULL for none.</param>
	/// <param name="newColumn">Determines if a column is added.</param>
	/// <param name="constraint">Name of the constraint that is selected, NULL for none.</param>
	/// <param name="newConstraint">Type of a constraint that is added, NULL for none.</param>
	/// <returns>Returns the editor.</returns>
	private _TableEditor _Editor(PostgreSqlTableItem table, string? column = null, bool newColumn = false, string? constraint = null, CatalogConstraintType? newConstraint = null)
	{
		PostgreSqlTableDefinition original = _Wait(table.GetTableDefinitionAsync())!;
		return new(table.Catalog, _Schema, (CatalogFolder) table.Parent!, ["article", "Order Item", "measure"], original, column, newColumn, constraint, newConstraint);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands of the table editor.</summary>
	[Test]
	public void TableEditor_Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem tables = _Child(schema, "Tables");
		PostgreSqlTableItem article = _Table(schema, "article");

		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Does.Contain("new.table"));
		Assert.That(_Keys(tables, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.table" }));
		Assert.That(_Keys(article, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column", "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger" }));
		Assert.That(_Keys(article, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.table" }));
		Assert.That(_Keys(_Child(article, "Columns"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(article, "Constraints"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.foreignkey", "new.unique", "new.check" }));
		Assert.That(_Keys(_Child(_Child(article, "Columns"), "name"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.column" }));
		Assert.That(_Keys(_Child(_Child(article, "Constraints"), "price_positive"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.constraint" }));

		PostgreSqlTableItem measure = _Table(schema, "measure");
		Assert.That(_Keys(measure, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.table" }));
		Assert.That(_Keys(measure, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.partition", "new.attachpartition", "new.column", "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger" }));
		Assert.That(_Keys(_Child(measure, "Partitions"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.partition", "new.attachpartition" }));
		PostgreSqlTableItem partition = (PostgreSqlTableItem) _Child(_Child(measure, "Partitions"), "measure_2024");
		Assert.That(_Keys(partition, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.foreignkey", "new.unique", "new.check", "new.index", "new.trigger" }), "Partitions have no columns of their own.");
		Assert.That(_Keys(_Child(partition, "Columns"), CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(partition, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.table" }));
		Assert.That(partition.Actions.Select(m => m.Key), Does.Contain("detach"));
		Assert.That(_Keys(_Child(_Child(schema, "Views"), "article_names"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));

		ICatalogItem system = _Child(_Child(_Provider!.Catalog.Items[0], "Schemas"), "pg_catalog");
		Assert.That(_Keys(system, CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(_Child(system, "Tables"), "pg_class"), CatalogCommandKind.PROPERTIES), Is.Empty);
	}


	/// <summary>Tests creating a table with the editor.</summary>
	[Test]
	public void TableEditor_New()
	{
		PostgreSqlSchemaItem schema = _Open();
		CatalogFolder tables = (CatalogFolder) _Child(schema, "Tables");

		using _TableEditor editor = new(schema.Catalog, _Schema, tables, ["article", "new_table"], null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(tables, null));

		Assert.That(editor.Title, Is.EqualTo("New Table"));
		Assert.That(editor.IsReadOnly, Is.False);
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_table_2"));
		Assert.That(editor._CanMoveColumns, Is.True);
		Assert.That(editor._ColumnsGrid.Rows.Count, Is.EqualTo(1));
		Assert.That(editor._ColumnsGrid.Rows[0].Cells[2].Value, Is.True);
		Assert.That(editor._ColumnsGrid.Rows[0].Cells[5].Value, Is.EqualTo("ALWAYS"));
		Assert.That(editor.Error, Is.Null);

		editor._NameBox.Text = "Order";
		editor._CommentBox.Text = "Orders";
		DataGridViewRow row = editor._AddColumnForTest("article_id", "integer");
		row.Cells[3].Value = true;
		row.Cells[8].Value = "The article";
		editor._AddKeyForTest(new PostgreSqlForeignKey(["article_id"], _Schema + ".article") { OnDelete = "CASCADE" });
		editor._AddConstraintForTest(new PostgreSqlCheckConstraint("article_id > 0"));
		Assert.That(editor._KeysGrid.Rows[0].Cells[4].Value, Is.EqualTo("CASCADE"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"CREATE TABLE " + _Schema + ".\"Order\" (\n    id bigint GENERATED ALWAYS AS IDENTITY,\n    article_id integer NOT NULL,\n    PRIMARY KEY (id),\n" +
			"    CHECK (article_id > 0),\n    FOREIGN KEY (article_id) REFERENCES " + _Schema + ".article ON DELETE CASCADE\n)",
			"COMMENT ON TABLE " + _Schema + ".\"Order\" IS 'Orders'",
			"COMMENT ON COLUMN " + _Schema + ".\"Order\".article_id IS 'The article'"
		}));

		row.Cells[4].Value = "1";
		editor._ColumnsGrid.Rows[0].Cells[4].Value = "0";
		Assert.That(editor.Error, Is.EqualTo("The identity column id cannot have a default."));
		Assert.That(dialog._CanAccept, Is.False);
		editor._ColumnsGrid.Rows[0].Cells[4].Value = string.Empty;

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._CanMoveColumns, Is.False);
		Assert.That(editor._KeyNameBox.Text, Is.EqualTo("Order_pkey"));
		Assert.That(editor._Definition.Columns[1].Default, Is.EqualTo("1"));

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(tables));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.Table));
		Assert.That(result.SelectName, Is.EqualTo("Order"));
	}


	/// <summary>Tests changing a table with the editor.</summary>
	[Test]
	public void TableEditor_Properties()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = _Table(schema, "article");

		using _TableEditor editor = _Editor(article, "name");
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(article, null));

		Assert.That(editor.Title, Is.EqualTo("Table Properties: article"));
		Assert.That(editor._SelectedRow?.Index, Is.EqualTo(1));
		Assert.That(editor._CanMoveColumns, Is.False);
		Assert.That(editor._KeyNameBox.Text, Is.EqualTo("article_pkey"));
		Assert.That(editor._ConstraintsGrid.Rows[0].Cells[2].Value, Is.EqualTo("name"));
		Assert.That(editor.GetStatements(), Is.Empty);

		using(_TableEditor constraint = _Editor(article, constraint: "price_positive"))
		{
			Assert.That(constraint._SelectedRow?.DataGridView, Is.SameAs(constraint._ConstraintsGrid));
			Assert.That(constraint._SelectedRow?.Index, Is.EqualTo(1));
		}
		using(_TableEditor key = _Editor(_Table(schema, "Order Item"), constraint: "Order Item_article_id_fkey"))
		{
			Assert.That(key._SelectedRow?.DataGridView, Is.SameAs(key._KeysGrid));
			Assert.That(key._KeysGrid.Rows[0].Cells[2].Value, Is.EqualTo(_Schema + ".article"));
		}
		using(_TableEditor unique = _Editor(article, newConstraint: CatalogConstraintType.UNIQUE))
		{
			Assert.That(unique._SelectedRow?.DataGridView, Is.SameAs(unique._ConstraintsGrid));
			Assert.That(unique._Definition.Uniques, Has.Count.EqualTo(2));
			Assert.That(unique.Error, Is.EqualTo("A UNIQUE constraint needs columns."));
		}

		editor._ColumnsGrid.Rows[1].Cells[0].Value = "title";
		Assert.That(editor._ConstraintsGrid.Rows[0].Cells[2].Value, Is.EqualTo("title"));
		editor._ColumnsGrid.Rows[0].Cells[5].Value = "BY DEFAULT";
		editor._ColumnsGrid.Rows[2].Cells[1].Value = "numeric(12,2)";
		editor._ConstraintsGrid.Rows[0].Cells[1].Value = "article_title";
		string s = _Schema;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"ALTER TABLE " + s + ".article RENAME COLUMN name TO title",
			"ALTER TABLE " + s + ".article RENAME CONSTRAINT article_name_key TO article_title",
			"ALTER TABLE " + s + ".article ALTER COLUMN id SET GENERATED BY DEFAULT",
			"ALTER TABLE " + s + ".article ALTER COLUMN price DROP DEFAULT",
			"ALTER TABLE " + s + ".article ALTER COLUMN price TYPE numeric(12,2) USING price::numeric(12,2)",
			"ALTER TABLE " + s + ".article ALTER COLUMN price SET DEFAULT 0"
		}));

		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._ColumnsGrid.Rows[0].Cells[5].Value, Is.EqualTo("BY DEFAULT"));
		Assert.That(editor._ColumnsGrid.Rows[2].Cells[1].Value, Is.EqualTo("numeric(12,2)"));

		editor._RemoveColumnForTest(1);
		Assert.That(editor.Error, Does.StartWith("A UNIQUE constraint refers to the column title"));
		editor._AddColumnForTest("stock", "integer");
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);
	}


	/// <summary>Tests the editor as New › Column… opens it, and read-only tables.</summary>
	[Test]
	public void TableEditor_NewColumnAndReadOnly()
	{
		PostgreSqlSchemaItem schema = _Open();

		using(_TableEditor editor = _Editor(_Table(schema, "article"), newColumn: true))
		{
			Assert.That(editor._SelectedRow?.Index, Is.EqualTo(3));
			Assert.That(editor._ColumnsGrid.Rows[3].Cells[0].Value, Is.EqualTo("column1"));
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE " + _Schema + ".article ADD COLUMN column1 text" }));
			editor._MoveColumnForTest(3, -1);
			Assert.That(editor.Error, Does.StartWith("PostgreSQL cannot change the order of columns"));
		}

		using(_TableEditor editor = _Editor(_Table(schema, "measure"), newColumn: true))
		{
			Assert.That(editor.IsReadOnly, Is.False, "Partitioned tables can be changed (PG12).");
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE " + _Schema + ".measure ADD COLUMN column1 text" }));
			Assert.That((editor._StrategyBox.SelectedItem, editor._StrategyBox.Enabled, editor._PartitionKeyBox.Text, editor._PartitionKeyBox.ReadOnly), Is.EqualTo(("RANGE", false, "day", true)));
		}
	}


	/// <summary>Tests a new partitioned table with the editor.</summary>
	[Test]
	public void TableEditor_NewPartitioned()
	{
		PostgreSqlSchemaItem schema = _Open();
		CatalogFolder tables = (CatalogFolder) _Child(schema, "Tables");

		using _TableEditor editor = new(schema.Catalog, _Schema, tables, ["article"], null);
		Assert.That((editor._StrategyBox.SelectedIndex, editor._StrategyBox.Enabled, editor._PartitionKeyBox.ReadOnly), Is.EqualTo((0, true, true)));
		editor._NameBox.Text = "event";
		editor._AddColumnForTest("happened", "timestamptz");
		editor._StrategyBox.SelectedItem = "RANGE";
		Assert.That(editor._PartitionKeyBox.ReadOnly, Is.False);
		Assert.That(editor.Error, Does.Contain("partition key"));
		editor._PartitionKeyBox.Text = "happened";
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements()[0], Does.EndWith("\n)\nPARTITION BY RANGE (happened)"));
		editor._StrategyBox.SelectedIndex = 0;
		Assert.That(editor.GetStatements()[0], Does.EndWith("\n)"));
	}


	/// <summary>Tests a new partition and the properties of a partition with the editor.</summary>
	[Test]
	public void TableEditor_Partition()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem measure = _Table(schema, "measure");
		PostgreSqlTableDefinition parent = _Wait(measure.GetTableDefinitionAsync())!;
		CatalogFolder partitions = (CatalogFolder) _Child(measure, "Partitions");

		using(_TableEditor editor = new(schema.Catalog, _Schema, partitions, ["measure", "measure_2024"], null, partition: PostgreSqlTableDefinition.CreatePartition(parent, "measure_2025")))
		{
			Assert.That(editor.Title, Is.EqualTo("New Partition of " + _Schema + ".measure"));
			Assert.That((editor._PartitionOfBox.Text, editor._BoundBox.Text, editor._BoundBox.ReadOnly), Is.EqualTo((_Schema + ".measure", "FOR VALUES FROM () TO ()", false)));
			Assert.That((editor._CanAddColumns, editor._CanMoveColumns, editor._StrategyBox.Enabled), Is.EqualTo((false, false, true)));
			Assert.That(editor._ColumnsGrid.Rows[0].Cells[0].ReadOnly && editor._ColumnsGrid.Rows[0].Cells[1].ReadOnly && (!editor._ColumnsGrid.Rows[0].Cells[4].ReadOnly), Is.True,
						"Name and type belong to the partitioned table, the default can be changed.");

			editor._BoundBox.Text = "FROM ('2025-01-01') TO ('2026-01-01')";
			editor._ColumnsGrid.Rows[0].Cells[4].Value = "0";
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor.GetStatements(), Is.EqualTo(new[]
			{
				"CREATE TABLE " + _Schema + ".measure_2025 PARTITION OF " + _Schema + ".measure\n    FOR VALUES FROM ('2025-01-01') TO ('2026-01-01')",
				"ALTER TABLE " + _Schema + ".measure_2025 ALTER COLUMN id SET DEFAULT 0"
			}));
			_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
			editor.Applied();
			Assert.That(editor.GetStatements(), Is.Empty);
			Assert.That(editor._StrategyBox.Enabled, Is.False);
		}

		PostgreSqlTableItem p2024 = (PostgreSqlTableItem) _Child(partitions, "measure_2024");
		using(_TableEditor editor = new(schema.Catalog, _Schema, partitions, ["measure_2024"], _Wait(p2024.GetTableDefinitionAsync())!))
		{
			Assert.That((editor.IsReadOnly, editor._BoundBox.Text), Is.EqualTo((false, "FOR VALUES FROM ('2024-01-01') TO ('2025-01-01')")));
			editor._BoundBox.Text = "FROM ('2023-01-01') TO ('2025-01-01')";
			Assert.That(editor.GetStatements(), Is.EqualTo(new[]
			{
				"ALTER TABLE " + _Schema + ".measure DETACH PARTITION " + _Schema + ".measure_2024",
				"ALTER TABLE " + _Schema + ".measure ATTACH PARTITION " + _Schema + ".measure_2024 FOR VALUES FROM ('2023-01-01') TO ('2025-01-01')"
			}));
		}
	}


	/// <summary>Tests the window "Partition from Existing Table…".</summary>
	[Test]
	public void AttachPartitionEditor()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem measure = _Table(schema, "measure");
		CatalogFolder partitions = (CatalogFolder) _Child(measure, "Partitions");

		using _AttachPartitionEditor editor = new(schema.Catalog, measure.QualifiedName, "RANGE", partitions, _Wait(measure.GetAttachableTablesAsync()));
		Assert.That(editor._TableBox.Items.Cast<string>().Where(m => m.StartsWith(_Schema + ".", StringComparison.Ordinal)),
					Is.EquivalentTo(new[] { _Schema + ".article", _Schema + ".measure_old", _Schema + ".\"Order Item\"" }));
		Assert.That(editor._BoundBox.Text, Is.EqualTo("FOR VALUES FROM () TO ()"));

		editor._TableBox.SelectedItem = _Schema + ".measure_old";
		editor._BoundBox.Text = "";
		Assert.That(editor.Error, Does.Contain("bound"));
		Assert.That(editor.GetStatements(), Is.Empty);
		editor._BoundBox.Text = "FROM ('2000-01-01') TO ('2024-01-01')";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE " + _Schema + ".measure ATTACH PARTITION " + _Schema + ".measure_old FOR VALUES FROM ('2000-01-01') TO ('2024-01-01')" }));

		_Wait(editor.ApplyAsync(editor.GetStatements(), CancellationToken.None));
		editor.Applied();
		Assert.That((editor.IsReadOnly, editor.GetStatements().Count), Is.EqualTo((true, 0)));
		CatalogCommandResult result = editor.GetResult();
		Assert.That((result.Changed, result.SelectParent, result.SelectName), Is.EqualTo((true, (ICatalogItem) partitions, "measure_old")));
	}
}
