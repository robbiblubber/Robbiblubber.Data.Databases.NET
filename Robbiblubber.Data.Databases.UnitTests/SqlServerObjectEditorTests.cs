namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.SqlServer;
using Robbiblubber.Data.Databases.SqlServer.Controls;



/// <summary>This class tests the SQL Server object editors and their commands. The tests need a database; its connection string
///          is read from the environment variable <c>RQOON_TEST_SQLSERVER</c>. The objects of a test have a prefix of their own
///          and are dropped afterwards.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SqlServerObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_SQLSERVER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private SqlServerProvider? _Provider = null;

	/// <summary>Prefix of the names of the objects of the test.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Objects to drop after the test, as <c>DROP</c> statements.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqlServerProviderDescriptor());
		CatalogCommands.Discover(typeof(SqlServerVisuals).Assembly);
	}


	/// <summary>Drops the objects of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			foreach(string i in _Drops)
			{
				try { _Wait(SqlServerDefinitions.ExecuteAsync(_Provider.Catalog, null, [i])); } catch(Exception) {}
			}
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
			_Provider = null;
			_Drops.Clear();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(30);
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


	/// <summary>Gets a child item by its name or display name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).First(m => (m.Name == name) || (m.DisplayName == name));
	}


	/// <summary>Gets the keys of the commands of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Command kind.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes statements in the database of the connection.</summary>
	/// <param name="statements">Statements.</param>
	private void _Execute(params string[] statements)
	{
		_Wait(SqlServerDefinitions.ExecuteAsync(_Provider!.Catalog, null, statements));
	}


	/// <summary>Opens a provider for the test database with a table, a view, an index, a trigger, a sequence, a synonym and a
	///          procedure, or ignores the test if no database is configured.</summary>
	/// <returns>Returns the item of the schema <c>dbo</c>.</returns>
	private SqlServerSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "rq" + Guid.NewGuid().ToString("N")[..8];
		_Drops.AddRange(["DROP PROCEDURE IF EXISTS dbo." + _Prefix + "_p", "DROP SYNONYM IF EXISTS dbo." + _Prefix + "_y", "DROP SEQUENCE IF EXISTS dbo." + _Prefix + "_s",
						 "DROP VIEW IF EXISTS dbo." + _Prefix + "_v", "DROP TABLE IF EXISTS dbo." + _Prefix + "_t"]);
		_Execute("CREATE TABLE dbo." + _Prefix + "_t (id int NOT NULL CONSTRAINT " + _Prefix + "_pk PRIMARY KEY, a nvarchar(10) NULL)",
				 "CREATE VIEW dbo." + _Prefix + "_v AS SELECT id, a FROM dbo." + _Prefix + "_t",
				 "CREATE INDEX " + _Prefix + "_i ON dbo." + _Prefix + "_t (a)",
				 "CREATE TRIGGER dbo." + _Prefix + "_g ON dbo." + _Prefix + "_t AFTER INSERT AS SET NOCOUNT ON",
				 "CREATE SEQUENCE dbo." + _Prefix + "_s",
				 "CREATE SYNONYM dbo." + _Prefix + "_y FOR dbo." + _Prefix + "_t",
				 "CREATE PROCEDURE dbo." + _Prefix + "_p AS SELECT 1");

		return (SqlServerSchemaItem) _Wait(_Provider.Catalog.FindAsync("dbo", CatalogKind.Schema).AsTask())!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands of the editors.</summary>
	[Test]
	public void ObjectEditors_Commands()
	{
		SqlServerSchemaItem schema = _Open();
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_t");
		ICatalogItem view = _Child(_Child(schema, "Views"), _Prefix + "_v");

		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.view", "new.sequence", "new.synonym", "new.function", "new.procedure" }));
		Assert.That(_Keys(schema, CatalogCommandKind.PROPERTIES), Does.Contain("properties.schema"));
		Assert.That(_Keys(_Child(schema, "Sequences"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.sequence" }));
		Assert.That(_Keys(_Child(schema, "Procedures"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.procedure" }));
		Assert.That(_Keys(schema.Database, CatalogCommandKind.NEW), Does.Contain("new.schema"));
		Assert.That(_Keys(table, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.index", "new.trigger" }));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.index", "new.trigger" }));
		Assert.That(_Keys(view, CatalogCommandKind.PROPERTIES), Does.Contain("properties.view"));
		Assert.That(_Keys(_Child(table, "Indexes"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.index" }));
		Assert.That(_Keys(_Child(_Child(table, "Indexes"), _Prefix + "_i"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.index"));
		Assert.That(_Keys(_Child(_Child(table, "Triggers"), _Prefix + "_g"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.trigger"));
		Assert.That(_Keys(_Child(_Child(schema, "Sequences"), _Prefix + "_s"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.sequence"));
		Assert.That(_Keys(_Child(_Child(schema, "Synonyms"), _Prefix + "_y"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.synonym"));
		Assert.That(_Keys(_Child(_Child(schema, "Procedures"), _Prefix + "_p"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.routine"));

		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Does.Contain("new.table"));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.table" }));
		Assert.That(_Keys(table, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.column", "new.foreignkey", "new.unique", "new.check" }));
		Assert.That(_Keys(table, CatalogCommandKind.PROPERTIES), Does.Contain("properties.table"));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Has.No.Member("new.column"));
		Assert.That(_Keys(_Child(table, "Columns"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(_Child(table, "Columns"), "a"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.column"));
		Assert.That(_Keys(_Child(_Child(table, "Constraints"), _Prefix + "_pk"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.constraint"));

		ICatalogItem sys = _Child(schema.Database, "sys");
		Assert.That(_Keys(sys, CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(sys, "Views"), CatalogCommandKind.NEW), Is.Empty);
	}


	/// <summary>Tests creating and changing a sequence with the editor.</summary>
	[Test]
	public void SequenceEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		string s = _Prefix + "_s2";
		_Drops.Insert(0, "DROP SEQUENCE IF EXISTS dbo." + s);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Sequences");

		using _SequenceEditor editor = new(schema.Catalog, null, "dbo", folder, [], null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(folder, null));
		Assert.That((editor.Title, editor._NameBox.Text, editor._TypeBox.Text), Is.EqualTo(("New Sequence", "NewSequence", "bigint")));

		editor._NameBox.Text = s;
		editor._TypeBox.Text = "int";
		editor._IncrementBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("Increment is no whole number."));
		Assert.That(dialog._CanAccept, Is.False);
		editor._IncrementBox.Text = "5";
		editor._MaxBox.Text = "1000";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE SEQUENCE dbo." + s + "\n    AS int").And.Contain("INCREMENT BY 5").And.Contain("MAXVALUE 1000"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(s));
		Assert.That(editor._TypeBox.Enabled, Is.False);

		editor._RestartBox.Text = "2000";
		Assert.That(editor.Error, Does.Contain("restart"));
		editor._RestartBox.Text = "50";
		editor._CycleBox.Checked = true;
		editor._CacheBox.Text = "0";
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		SqlServerSequenceDefinition loaded = _Wait(SqlServerSequenceDefinition.LoadAsync(schema.Catalog, null, "dbo", s))!;
		Assert.That((loaded.Cycle, loaded.Cache), Is.EqualTo((true, (int?) 0)));
	}


	/// <summary>Tests creating a synonym with the editor and changing its target.</summary>
	[Test]
	public void SynonymEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		string y = _Prefix + "_y2";
		_Drops.Insert(0, "DROP SYNONYM IF EXISTS dbo." + y);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Synonyms");
		CatalogCommandContext context = new(folder, null);

		using _SynonymEditor editor = new(schema.Catalog, null, "dbo", folder, [], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		editor._NameBox.Text = y;
		Assert.That(editor.Error, Does.Contain("target"));
		editor._TargetSchemaBox.Text = "dbo";
		editor._TargetBox.Text = _Prefix + "_t";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE SYNONYM dbo." + y + " FOR dbo." + _Prefix + "_t" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);

		editor._TargetBox.Text = _Prefix + "_v";
		Assert.That(editor.GetStatements(), Has.Count.EqualTo(2));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(_Wait(SqlServerSynonymDefinition.LoadAsync(schema.Catalog, null, "dbo", y))!.TargetObject, Is.EqualTo(_Prefix + "_v"));
	}


	/// <summary>Tests creating a view with the editor and changing it; a change that fails because of a missing table leaves the
	///          view as it was, and the editor still offers the change.</summary>
	[Test]
	public void ViewEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		string v = _Prefix + "_v2";
		_Drops.Insert(0, "DROP VIEW IF EXISTS dbo." + v);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Views");
		CatalogCommandContext context = new(folder, null);

		using _ViewEditor editor = new(schema.Catalog, null, "dbo", folder, [], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		editor._NameBox.Text = v;
		editor._QueryBox.Text = "SELECT id FROM dbo." + _Prefix + "_t";
		editor._CheckOptionBox.Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE VIEW dbo." + v + "\nAS\nSELECT id FROM dbo." + _Prefix + "_t\nWITH CHECK OPTION" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._QueryBox.Text = "SELECT nope FROM dbo." + _Prefix + "_missing";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE OR ALTER VIEW"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);
		Assert.That(editor.GetStatements(), Has.Count.EqualTo(1));
		Assert.That(_Wait(SqlServerViewDefinition.LoadAsync(schema.Catalog, null, "dbo", v))!.Query, Is.EqualTo("SELECT id FROM dbo." + _Prefix + "_t"));
	}


	/// <summary>Tests creating a trigger on a table with the editor, disabling it, and the timing of triggers of views.</summary>
	[Test]
	public void TriggerEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_t");
		CatalogFolder folder = (CatalogFolder) _Child(table, "Triggers");
		CatalogCommandContext context = new(folder, null);

		using _TriggerEditor editor = new(schema.Catalog, null, "dbo", _Prefix + "_t", false, folder, [_Prefix + "_g"], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "AFTER", "INSTEAD OF" }));
		editor._NameBox.Text = _Prefix + "_g2";
		editor._UpdateBox.Checked = true;
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE TRIGGER dbo." + _Prefix + "_g2 ON dbo." + _Prefix + "_t\nAFTER INSERT, UPDATE\nAS\n"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		editor._EnabledBox.Checked = false;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "DISABLE TRIGGER dbo." + _Prefix + "_g2 ON dbo." + _Prefix + "_t" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(_Wait(SqlServerTriggerDefinition.LoadAsync(schema.Catalog, null, "dbo", _Prefix + "_g2"))!.Enabled, Is.False);

		using _TriggerEditor onView = new(schema.Catalog, null, "dbo", _Prefix + "_v", true, null, [], null, context);
		Assert.That(onView._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "INSTEAD OF" }));
		Assert.That(onView.Error, Is.Null);
	}


	/// <summary>Tests the routine editor with a new function and with an existing procedure.</summary>
	[Test]
	public void RoutineEditor_FunctionAndProcedure()
	{
		SqlServerSchemaItem schema = _Open();
		string f = _Prefix + "_f";
		_Drops.Insert(0, "DROP FUNCTION IF EXISTS dbo." + f);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Functions");
		CatalogCommandContext context = new(folder, null);

		using _RoutineEditor editor = new(schema.Catalog, null, "dbo", SqlServerRoutineDefinition.FUNCTION, folder, [], null, ["public"], context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("New Function"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("NewFunction"));
		Assert.That(editor._ParameterGrid.Rows.Count, Is.EqualTo(1));
		Assert.That(editor._BodyBox.Text.ReplaceLineEndings("\n"), Is.EqualTo(SqlServerRoutineDefinition.GetTemplateBody(SqlServerRoutineDefinition.SCALAR)));
		Assert.That(editor.Error, Is.Null);

		editor._NameBox.Text = f;
		editor._TypeBox.SelectedIndex = 1;
		Assert.That(editor._BodyBox.Text.ReplaceLineEndings("\n"), Is.EqualTo(SqlServerRoutineDefinition.GetTemplateBody(SqlServerRoutineDefinition.INLINE)));
		editor._TypeBox.SelectedIndex = 0;
		editor._BodyBox.Text = "BEGIN\n    RETURN @value * 2;\nEND";
		editor._PermissionGrid.Rows.Add("public", "EXECUTE", SqlServerPermission.GRANT);
		IReadOnlyList<string> statements = editor.GetStatements();
		Assert.That(statements[0], Does.StartWith("CREATE FUNCTION dbo." + f + "\n(\n    @value int\n)\nRETURNS int\nAS\nBEGIN"));
		Assert.That(statements[1], Does.StartWith("GRANT EXECUTE ON ").And.Contains(f));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(f));
		Assert.That(editor.GetStatements(), Is.Empty);
		SqlServerRoutineDefinition created = _Wait(SqlServerRoutineDefinition.LoadAsync(schema.Catalog, null, "dbo", f))!;
		Assert.That(created.Permissions.Select(m => m.Principal + ":" + m.Permission), Is.EqualTo(new[] { "public:EXECUTE" }));

		editor._ParameterGrid.Rows.Add("value", "int", string.Empty, false, false);
		Assert.That(editor.Error, Is.Not.Null);
		editor._ParameterGrid.Rows.RemoveAt(1);
		Assert.That(editor.Error, Is.Null);

		SqlServerRoutineDefinition original = _Wait(SqlServerRoutineDefinition.LoadAsync(schema.Catalog, null, "dbo", _Prefix + "_p"))!;
		using _RoutineEditor procedure = new(schema.Catalog, null, "dbo", SqlServerRoutineDefinition.PROCEDURE, null, [], original, [], context);
		Assert.That(procedure._NameBox.Text, Is.EqualTo(_Prefix + "_p"));
		Assert.That(procedure._ParameterGrid.Columns[3].Visible, Is.True);
		Assert.That(procedure.GetStatements(), Is.Empty);
		procedure._RecompileBox.Checked = true;
		procedure._ParameterGrid.Rows.Add("@r", "int", string.Empty, true, false);
		Assert.That(procedure.GetStatements().Single(), Does.StartWith("CREATE OR ALTER PROCEDURE dbo." + _Prefix + "_p\n    @r int OUTPUT\nWITH RECOMPILE\nAS\n"));
		procedure._BodyBox.Text = "SELECT 1\nGO\nSELECT 2";
		Assert.That(procedure.Error, Does.Contain("GO"));
	}


	/// <summary>Tests creating a table with the editor and changing its columns, constraints and foreign keys.</summary>
	[Test]
	public void TableEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		string t = _Prefix + "_n";
		_Drops.Insert(0, "DROP TABLE IF EXISTS dbo." + t);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Tables");
		CatalogCommandContext context = new(folder, null);

		using _TableEditor editor = new(schema.Catalog, null, "dbo", folder, ["NewTable"], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("New Table"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("NewTable_2"));
		Assert.That(editor._ColumnsGrid.Rows[0].Cells.Cast<DataGridViewCell>().Take(6).Select(m => m.Value), Is.EqualTo(new object?[] { "id", "int", true, true, "", "1, 1" }));
		editor._NameBox.Text = t;
		editor._AddColumn(new SqlServerColumnDefinition("name", "nvarchar(40)"));
		editor._ColumnsGrid.Rows[1].Cells[2].Value = true;
		Assert.That(editor._ColumnsGrid.Rows[1].Cells[3].Value, Is.True, "A key column becomes NOT NULL.");
		editor._ColumnsGrid.Rows[1].Cells[2].Value = false;
		editor._ColumnsGrid.Rows[1].Cells[4].Value = "N'x'";
		editor._AddConstraint(new SqlServerCheckConstraint("len(name) > 0", "CK_" + t));
		DataGridViewRow fk = editor._AddKey(new SqlServerForeignKey([], string.Empty));
		Assert.That(editor.Error, Does.Contain("foreign key"));
		fk.Cells[1].Value = "id";
		fk.Cells[2].Value = "dbo." + _Prefix + "_t";
		fk.Cells[4].Value = "CASCADE";
		Assert.That(editor.Error, Does.Contain("identity column id"), "SQL Server rejects cascading foreign keys on identity columns.");
		fk.Cells[4].Value = string.Empty;
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE TABLE dbo." + t + "\n(\n    id int IDENTITY(1, 1) NOT NULL,\n    name nvarchar(40) NOT NULL DEFAULT N'x',\n" +
																"    PRIMARY KEY CLUSTERED (id),\n    CONSTRAINT CK_" + t + " CHECK (len(name) > 0),\n" +
																"    FOREIGN KEY (id) REFERENCES dbo." + _Prefix + "_t\n)"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(t));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.Title, Is.EqualTo("New Table"));

		SqlServerTableItem item = (SqlServerTableItem) _Child(folder, t);
		SqlServerTableDefinition original = _Wait(SqlServerTableDefinition.LoadAsync(schema.Catalog, null, "dbo", t))!;
		using _TableEditor change = new(schema.Catalog, null, "dbo", folder, [], original, context);
		Assert.That(change._ColumnsGrid.Rows.Count, Is.EqualTo(2));
		Assert.That(change._ConstraintsGrid.Rows[0].Cells[2].Value, Is.EqualTo("len([name])>(0)"));
		change._ColumnsGrid.Rows[1].Cells[0].Value = "title";
		change._ColumnsGrid.Rows[1].Cells[9].Value = "Title";
		change._AddColumn(new SqlServerColumnDefinition("n", "int"));
		change._ConstraintsGrid.Rows.RemoveAt(0);
		change._KeyNameBox.Text = "PK_" + t;
		IReadOnlyList<string> st = change.GetStatements();
		Assert.That(st, Has.Some.EqualTo("EXEC sp_rename N'dbo." + t + ".name', N'title', N'COLUMN'"));
		Assert.That(st, Has.Some.EqualTo("ALTER TABLE dbo." + t + " ADD n int NULL"));
		Assert.That(st, Has.Some.EqualTo("ALTER TABLE dbo." + t + " DROP CONSTRAINT CK_" + t));
		Assert.That(st, Has.Some.StartsWith("EXEC sys.sp_addextendedproperty N'MS_Description', N'Title'"));
		using CatalogObjectDialog changeDialog = new(change, context);
		Assert.That(_Wait(changeDialog._ApplyForTest()), Is.True, () => changeDialog._ErrorText);
		Assert.That(change.GetStatements(), Is.Empty);
		Assert.That(_Wait(SqlServerTableDefinition.LoadAsync(schema.Catalog, null, "dbo", t))!.Columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "title", "n" }));

		change._ColumnsGrid.Rows[2].Cells[5].Value = "1, 1";
		Assert.That(change.Error, Does.Contain("identity"));
		Assert.That(item.Name, Is.EqualTo(t));
	}


	/// <summary>Tests creating an index with the editor, rebuilding it and the index of the primary key.</summary>
	[Test]
	public void IndexEditor_NewAndChange()
	{
		SqlServerSchemaItem schema = _Open();
		SqlServerTableItem table = (SqlServerTableItem) _Child(_Child(schema, "Tables"), _Prefix + "_t");
		CatalogFolder folder = (CatalogFolder) _Child(table, "Indexes");
		CatalogCommandContext context = new(folder, null);
		SqlServerIndexDefinition columns = _Wait(SqlServerIndexDefinition.LoadAsync(schema.Catalog, null, "dbo", table.Name, null))!;

		using _IndexEditor editor = new(schema.Catalog, null, folder, [], columns, true, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor._NameBox.Text, Is.EqualTo("IX_" + table.Name));
		Assert.That(editor.Error, Does.Contain("column"));
		editor._NameBox.Text = _Prefix + "_i2";
		editor._ColumnGrid.Rows.Add("a", true);
		editor._IncludedGrid.Rows.Add("id");
		editor._FillFactorBox.Text = "80";
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE NONCLUSTERED INDEX " + _Prefix + "_i2 ON dbo." + table.Name + " (a DESC)\n    INCLUDE (id)\n    WITH (FILLFACTOR = 80)"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._FillFactorBox.Text = "90";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("ALTER INDEX " + _Prefix + "_i2 ON dbo." + table.Name + " REBUILD"));
		editor._UniqueBox.Checked = true;
		Assert.That(editor.GetStatements()[0], Does.Contain("DROP_EXISTING = ON"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(_Wait(SqlServerIndexDefinition.LoadAsync(schema.Catalog, null, "dbo", table.Name, _Prefix + "_i2"))!.Unique, Is.True);

		SqlServerIndexDefinition pk = _Wait(SqlServerIndexDefinition.LoadAsync(schema.Catalog, null, "dbo", table.Name, _Prefix + "_pk"))!;
		using _IndexEditor key = new(schema.Catalog, null, folder, [], pk, false, context);
		Assert.That((key._ColumnGrid.ReadOnly, key._UniqueBox.Enabled, key._FillFactorBox.ReadOnly), Is.EqualTo((true, false, false)));
	}


	/// <summary>Tests creating a schema with the editor and that existing schemas cannot be renamed.</summary>
	[Test]
	public void SchemaEditor_NewAndProperties()
	{
		SqlServerSchemaItem dbo = _Open();
		string name = _Prefix + "_schema";
		_Drops.Insert(0, "DROP SCHEMA IF EXISTS " + name);
		SqlServerSchemaDefinition principals = _Wait(SqlServerSchemaDefinition.LoadAsync(dbo.Catalog, null, null))!;

		using _SchemaEditor editor = new(dbo.Catalog, dbo.Database, ["NewSchema"], principals, true);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(dbo.Database, null));
		Assert.That((editor.Title, editor._NameBox.Text), Is.EqualTo(("New Schema", "NewSchema_2")));
		editor._NameBox.Text = name;
		editor._OwnerBox.Text = "dbo";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE SCHEMA " + name + " AUTHORIZATION dbo" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);

		SqlServerSchemaDefinition original = _Wait(SqlServerSchemaDefinition.LoadAsync(dbo.Catalog, null, name))!;
		using _SchemaEditor properties = new(dbo.Catalog, dbo.Database, [], original, false);
		Assert.That((properties._NameBox.ReadOnly, properties.IsReadOnly), Is.EqualTo((true, false)));

		SqlServerSchemaDefinition sys = _Wait(SqlServerSchemaDefinition.LoadAsync(dbo.Catalog, null, "sys"))!;
		using _SchemaEditor system = new(dbo.Catalog, dbo.Database, [], sys, false);
		Assert.That((system.IsReadOnly, system._OwnerBox.Enabled), Is.EqualTo((true, false)));
	}


	/// <summary>Tests which items have the commands of the security editors, the permissions and the grant wizard.</summary>
	[Test]
	public void SecurityEditors_Commands()
	{
		SqlServerSchemaItem schema = _Open();
		ICatalogItem server = _SqlServerEditors._GetOwnerServer(schema)!;
		ICatalogItem logins = _Child(server, "Logins"), serverRoles = _Child(server, "Server Roles");
		ICatalogItem security = _Child(schema.Database, "Security");
		ICatalogItem users = _Child(security, "Users"), roles = _Child(security, "Roles");

		Assert.That(_Keys(server, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.login", "new.serverrole" }));
		Assert.That(_Keys(logins, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.login" }));
		Assert.That(_Keys(serverRoles, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.serverrole" }));
		Assert.That(_Keys(_Child(logins, "sa"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.login"));
		Assert.That(_Keys(_Child(serverRoles, "sysadmin"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.role"));
		Assert.That(_Keys(schema.Database, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.user", "new.role" }));
		Assert.That(_Keys(users, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.user" }));
		Assert.That(_Keys(roles, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.role" }));
		Assert.That(_Keys(_Child(users, "dbo"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.user"));
		Assert.That(_Keys(_Child(roles, "db_datareader"), CatalogCommandKind.PROPERTIES), Does.Contain("properties.role"));

		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_t");
		foreach(ICatalogItem i in new[] { table, _Child(_Child(schema, "Views"), _Prefix + "_v"), _Child(_Child(schema, "Sequences"), _Prefix + "_s"),
										  _Child(_Child(schema, "Synonyms"), _Prefix + "_y"), _Child(_Child(schema, "Procedures"), _Prefix + "_p"), schema, schema.Database, server })
		{
			Assert.That(_Keys(i, CatalogCommandKind.PRIVILEGES), Does.Contain("permissions"), i.Name);
		}
		Assert.That(_Keys(schema, CatalogCommandKind.PRIVILEGES), Does.Contain("grantwizard"));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(table, CatalogCommandKind.PRIVILEGES), Has.No.Member("grantwizard"));
		Assert.That(_Keys(_Child(schema.Database, "sys"), CatalogCommandKind.PRIVILEGES), Is.Empty);
	}


	/// <summary>Tests creating a login with a user in the database, and the properties of a login of SQL Server.</summary>
	[Test]
	public void LoginEditor_NewAndProperties()
	{
		SqlServerSchemaItem schema = _Open();
		string l = _Prefix + "_login", password = "Rq#" + Guid.NewGuid().ToString("N");
		_Drops.InsertRange(0, ["DROP USER IF EXISTS " + l, "IF SUSER_ID('" + l + "') IS NOT NULL DROP LOGIN " + l]);
		SqlServerLoginDefinition lists = _Wait(SqlServerLoginDefinition.LoadAsync(schema.Catalog, null))!;
		ICatalogItem folder = _Child(_SqlServerEditors._GetOwnerServer(schema)!, "Logins");

		using _LoginEditor editor = new(schema.Catalog, folder, ["NewLogin"], lists, true);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(folder, null));
		Assert.That((editor.Title, editor._NameBox.Text, editor._TypeBox.SelectedIndex, editor._EnabledBox.Checked), Is.EqualTo(("New Login", "NewLogin_2", 0, true)));
		editor._NameBox.Text = l;
		Assert.That(editor.Error, Does.Contain("password"));
		editor._PasswordBox.Text = password;
		editor._ConfirmBox.Text = password + "x";
		Assert.That(editor.Error, Does.Contain("do not match"));
		editor._ConfirmBox.Text = password;
		editor._PolicyBox.Checked = false;
		Assert.That((editor._ExpirationBox.Enabled, editor._MustChangeBox.Enabled), Is.EqualTo((false, false)));
		editor._DatabaseBox.Text = schema.Database.Name;
		DataGridViewRow row = editor._MappingsGrid.Rows.Cast<DataGridViewRow>().First(m => (string) m.Tag! == schema.Database.Name);
		row.Cells[0].Value = true;
		Assert.That(row.Cells[2].Value, Is.EqualTo(l));
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Has.Count.EqualTo(2));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That((editor._PasswordBox.Text, editor._TypeBox.Enabled), Is.EqualTo((string.Empty, false)));

		SqlServerLoginDefinition loaded = _Wait(SqlServerLoginDefinition.LoadAsync(schema.Catalog, l))!;
		Assert.That((loaded.CheckPolicy, loaded.DefaultDatabase, loaded.Mappings.Single().User), Is.EqualTo((false, schema.Database.Name, l)));

		SqlServerLoginDefinition system = _Wait(SqlServerLoginDefinition.LoadAsync(schema.Catalog, "##MS_PolicyEventProcessingLogin##"))!;
		using _LoginEditor properties = new(schema.Catalog, folder, [], system, false);
		Assert.That((properties.IsReadOnly, properties._NameBox.Enabled, properties._RolesList.Enabled, properties.GetStatements().Count), Is.EqualTo((true, false, false, 0)));
	}


	/// <summary>Tests creating a user without login with a role, and the properties of <c>dbo</c>.</summary>
	[Test]
	public void UserEditor_NewAndProperties()
	{
		SqlServerSchemaItem schema = _Open();
		string u = _Prefix + "_user";
		_Drops.Insert(0, "DROP USER IF EXISTS " + u);
		SqlServerUserDefinition lists = _Wait(SqlServerUserDefinition.LoadAsync(schema.Catalog, null, null))!;

		using _UserEditor editor = new(schema.Catalog, schema.Database, null, [], lists, true);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(schema.Database, null));
		Assert.That((editor.Title, editor._NameBox.Text, editor._LoginBox.Enabled), Is.EqualTo(("New User", "NewUser", true)));
		Assert.That(editor.Error, Does.Contain("login"));
		editor._TypeBox.SelectedIndex = 1;
		Assert.That(editor._LoginBox.Enabled, Is.False);
		editor._NameBox.Text = u;
		editor._SchemaBox.Text = "dbo";
		editor._RolesList.SetItemChecked(editor._RolesList.Items.IndexOf("db_datareader"), true);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE USER " + u + " WITHOUT LOGIN WITH DEFAULT_SCHEMA = dbo", "ALTER ROLE db_datareader ADD MEMBER " + u }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(u));

		SqlServerUserDefinition dbo = _Wait(SqlServerUserDefinition.LoadAsync(schema.Catalog, null, "dbo"))!;
		using _UserEditor properties = new(schema.Catalog, schema.Database, null, [], dbo, false);
		Assert.That((properties.IsReadOnly, properties._NameBox.Enabled, properties._TypeBox.Enabled), Is.EqualTo((true, false, false)));
	}


	/// <summary>Tests creating a role of the database and a server role with members, and the properties of a fixed role.</summary>
	[Test]
	public void RoleEditor_NewAndProperties()
	{
		SqlServerSchemaItem schema = _Open();
		string r = _Prefix + "_role", u = _Prefix + "_member", s = _Prefix + "_srole";
		_Drops.InsertRange(0, ["DROP USER IF EXISTS " + u, "DROP ROLE IF EXISTS " + r,
							   "IF EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'" + s + "') DROP SERVER ROLE " + s]);
		_Execute("CREATE USER " + u + " WITHOUT LOGIN");

		SqlServerRoleDefinition lists = _Wait(SqlServerRoleDefinition.LoadAsync(schema.Catalog, null, null, false))!;
		using _RoleEditor editor = new(schema.Catalog, schema.Database, null, [], lists, true);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(schema.Database, null));
		Assert.That((editor.Title, editor._NameBox.Text), Is.EqualTo(("New Role", "NewRole")));
		editor._NameBox.Text = r;
		editor._OwnerBox.Text = "dbo";
		editor._MembersList.SetItemChecked(editor._MembersList.Items.IndexOf(u), true);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE ROLE " + r + " AUTHORIZATION dbo", "ALTER ROLE " + r + " ADD MEMBER " + u }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);

		SqlServerRoleDefinition server = _Wait(SqlServerRoleDefinition.LoadAsync(schema.Catalog, null, null, true))!;
		using _RoleEditor serverEditor = new(schema.Catalog, null, null, [], server, true);
		using CatalogObjectDialog serverDialog = new(serverEditor, new CatalogCommandContext(schema.Database, null));
		Assert.That((serverEditor.Title, serverEditor._NameBox.Text), Is.EqualTo(("New Server Role", "NewServerRole")));
		serverEditor._NameBox.Text = s;
		Assert.That(serverEditor.GetStatements(), Is.EqualTo(new[] { "CREATE SERVER ROLE " + s }));
		Assert.That(_Wait(serverDialog._ApplyForTest()), Is.True, () => serverDialog._ErrorText);

		SqlServerRoleDefinition fixedRole = _Wait(SqlServerRoleDefinition.LoadAsync(schema.Catalog, null, "db_datareader", false))!;
		using _RoleEditor properties = new(schema.Catalog, schema.Database, null, [], fixedRole, false);
		Assert.That((properties.IsReadOnly, properties._NameBox.ReadOnly, properties._OwnerBox.Enabled, properties._MembersList.Enabled), Is.EqualTo((false, true, false, true)));
	}


	/// <summary>Tests granting and revoking permissions on a table with the permissions editor.</summary>
	[Test]
	public void PermissionsEditor_Table()
	{
		SqlServerSchemaItem schema = _Open();
		string u = _Prefix + "_puser";
		_Drops.Insert(0, "DROP USER IF EXISTS " + u);
		_Execute("CREATE USER " + u + " WITHOUT LOGIN");
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_t");

		(SqlServerPermissionSet securable, string name) = _PermissionsCommand._GetTarget(table)!.Value;
		SqlServerPermissionSet original = _Wait(SqlServerPermissionSet.LoadAsync(schema.Catalog, securable))!;
		using _PermissionsEditor editor = new(schema.Catalog, name, original);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(table, null));
		Assert.That(editor.Title, Does.StartWith("Permissions: "));
		editor._AddPermission();
		DataGridViewRow row = editor._PermissionGrid.Rows[0];
		row.Cells[0].Value = u;
		row.Cells[1].Value = "SELECT";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON OBJECT::dbo." + _Prefix + "_t TO " + u }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().Changed, Is.False);

		editor._PermissionGrid.Rows[0].Selected = true;
		editor._RemovePermission();
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE SELECT ON OBJECT::dbo." + _Prefix + "_t FROM " + u }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(_Wait(SqlServerPermissionSet.LoadAsync(schema.Catalog, securable))!.Permissions, Is.Empty);
	}


	/// <summary>Tests the grant wizard: the objects of the folder are selected, only their permissions are enabled.</summary>
	[Test]
	public void GrantWizardEditor_Tables()
	{
		SqlServerSchemaItem schema = _Open();
		string u = _Prefix + "_guser";
		_Drops.Insert(0, "DROP USER IF EXISTS " + u);
		_Execute("CREATE USER " + u + " WITHOUT LOGIN");

		SqlServerGrantWizard wizard = _Wait(SqlServerGrantWizard.LoadAsync(schema.Catalog, null, "dbo"));
		using _GrantWizardEditor editor = new(schema.Catalog, wizard, CatalogKind.Table);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(schema, null));
		foreach(DataGridViewRow i in editor._Objects.Rows) { i.Cells[0].Value = ((SqlServerGrantObject) i.Tag!).Name == (_Prefix + "_t"); }
		Assert.That((editor._IsEnabled(SqlServerGrantWizard.TABLE), editor._IsEnabled(SqlServerGrantWizard.ROUTINE)), Is.EqualTo((true, false)));
		Assert.That(editor.Error, Does.Contain("user or role"));
		editor._Principals.SetItemChecked(editor._Principals.Items.IndexOf(u), true);
		editor._GetPermissionBox(SqlServerGrantWizard.TABLE, "SELECT").Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON OBJECT::dbo." + _Prefix + "_t TO " + u }));
		editor._Action.SelectedIndex = 1;
		Assert.That(editor._GrantOption.Enabled, Is.False);
		editor._Action.SelectedIndex = 0;
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True, () => dialog._ErrorText);
		Assert.That(editor._AppliedCount, Is.EqualTo(1));
		Assert.That(_Wait(SqlServerPermissionSet.LoadAsync(schema.Catalog, new SqlServerPermissionSet(null, SqlServerPermissionSet.OBJECT, "dbo", _Prefix + "_t", CatalogKind.Table)))!.Permissions,
					Is.EqualTo(new[] { new SqlServerPermission(u, "SELECT", SqlServerPermission.GRANT) }));
	}
}
