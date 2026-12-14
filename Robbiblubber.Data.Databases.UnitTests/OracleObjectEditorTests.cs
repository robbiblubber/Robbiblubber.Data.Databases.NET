namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.Oracle.Controls;



/// <summary>This class tests the Oracle object editors and their commands. The tests need a database; its connection string is
///          read from the environment variable <c>RQOON_TEST_ORACLE</c>. The objects of a test have a prefix of their own and are
///          dropped afterwards.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class OracleObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ORACLE";

	/// <summary>Environment variable with the connection string of a user who may manage users, roles, profiles and tablespaces.</summary>
	private const string _ADMIN_VARIABLE = "RQOON_TEST_ORACLE_ADMIN";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private OracleProvider? _Provider = null;

	/// <summary>Prefix of the names of the objects of the test.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Session user.</summary>
	private string _User = string.Empty;

	/// <summary>Objects to drop after the test, as <c>DROP</c> statements.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and the commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OracleProviderDescriptor());
		CatalogCommands.Discover(typeof(OracleVisuals).Assembly);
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
				try { _Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync([i])); } catch(Exception) {}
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
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes statements.</summary>
	/// <param name="statements">Statements.</param>
	private void _Execute(params string[] statements)
	{
		_Wait(((CatalogBase) _Provider!.Catalog).ExecuteScriptAsync(statements));
	}


	/// <summary>Opens a provider for the test database with a table, a view, an index and a trigger, or ignores the test if no
	///          database is configured.</summary>
	/// <returns>Returns the schema item of the session user.</returns>
	private OracleSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the ODP.NET connection string of a test database."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		_User = _Wait(((OracleCatalog) _Provider.Catalog).GetCurrentSchemaAsync());
		_Drops.AddRange(["DROP VIEW " + _Prefix + "_V", "DROP TABLE " + _Prefix + "_T PURGE"]);
		_Execute("CREATE TABLE " + _Prefix + "_T (id NUMBER CONSTRAINT " + _Prefix + "_PK PRIMARY KEY, a VARCHAR2(10))",
				 "CREATE VIEW " + _Prefix + "_V AS SELECT id, a FROM " + _Prefix + "_T",
				 "CREATE INDEX " + _Prefix + "_I ON " + _Prefix + "_T (a)",
				 "CREATE TRIGGER " + _Prefix + "_G BEFORE INSERT ON " + _Prefix + "_T FOR EACH ROW BEGIN NULL; END;");

		return (OracleSchemaItem) _Child(_Provider.Catalog.Items[0], _User);
	}


	/// <summary>Opens a provider for the administrator of the test database, or ignores the test if none is configured.</summary>
	/// <remarks>The user needs <c>CREATE USER</c>, <c>ALTER USER</c>, <c>DROP USER</c>, <c>CREATE ROLE</c>, <c>DROP ANY ROLE</c>,
	///          <c>GRANT ANY ROLE</c>, <c>GRANT ANY PRIVILEGE</c>, <c>GRANT ANY OBJECT PRIVILEGE</c>, the privileges on profiles and
	///          tablespaces, <c>CREATE ANY TABLE</c>, <c>CREATE ANY SEQUENCE</c> and <c>SELECT_CATALOG_ROLE</c>.</remarks>
	private void _OpenAdmin()
	{
		string? cs = Environment.GetEnvironmentVariable(_ADMIN_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ADMIN_VARIABLE + " to the ODP.NET connection string of an administrator of the test database."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		_User = _Wait(((OracleCatalog) _Provider.Catalog).GetCurrentSchemaAsync());
	}


	/// <summary>Gets a folder of the server.</summary>
	/// <param name="kind">Kind of the objects of the folder.</param>
	/// <returns>Returns the folder.</returns>
	private CatalogFolder _ServerFolder(CatalogKind kind)
	{
		return _Provider!.Catalog.Items.OfType<CatalogFolder>().Single(m => (m.ContentKind == kind) && (m.Parent is null));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items have the commands of the editors.</summary>
	[Test]
	public void ObjectEditors_Commands()
	{
		OracleSchemaItem schema = _Open();
		ICatalogItem table = _Child(_Child(schema, "Tables"), _Prefix + "_T");
		ICatalogItem view = _Child(_Child(schema, "Views"), _Prefix + "_V");

		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.view", "new.mview", "new.sequence", "new.synonym", "new.function", "new.procedure", "new.package", "new.type" }));
		Assert.That(_Keys(_Child(schema, "Sequences"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.sequence" }));
		Assert.That(_Keys(_Child(schema, "Packages"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.package" }));
		Assert.That(_Keys(table, CatalogCommandKind.NEW), Is.SupersetOf(new[] { "new.index", "new.trigger", "new.column", "new.unique", "new.check", "new.foreignkey" }));
		Assert.That(_Keys(table, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.table" }));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.table" }));
		Assert.That(_Keys(_Child(table, "Columns"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.column" }));
		Assert.That(_Keys(_Child(_Child(table, "Columns"), "A"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.column" }));
		Assert.That(_Keys(_Child(table, "Constraints"), CatalogCommandKind.NEW), Is.EquivalentTo(new[] { "new.unique", "new.check", "new.foreignkey" }));
		Assert.That(_Keys(_Child(_Child(table, "Constraints"), _Prefix + "_PK"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.constraint" }));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Does.Not.Contain("new.column"));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Does.Contain("new.trigger").And.Not.Contain("new.index"));
		Assert.That(_Keys(view, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.view" }));
		Assert.That(_Keys(_Child(_Child(table, "Indexes"), _Prefix + "_I"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.index" }));
		Assert.That(_Keys(_Child(_Child(table, "Triggers"), _Prefix + "_G"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.trigger" }));

		ICatalogItem pub = _Child(_Provider!.Catalog.Items[0], OracleSchemaItem.PUBLIC);
		Assert.That(_Keys(pub, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.synonym" }));

		ICatalogItem sys = _Child(_Provider.Catalog.Items[0], "SYS");
		Assert.That(_Keys(sys, CatalogCommandKind.NEW), Is.Empty);
		Assert.That(_Keys(_Child(sys, "Views"), CatalogCommandKind.NEW), Is.Empty);
	}


	/// <summary>Tests creating and changing a sequence with the editor, with a name in lower case and a failing change.</summary>
	[Test]
	public void SequenceEditor_NewAndChange()
	{
		OracleSchemaItem schema = _Open();
		string s = _Prefix + "_S";
		_Drops.Insert(0, "DROP SEQUENCE " + s);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Sequences");

		using _SequenceEditor editor = new(schema.Catalog, _User, folder, [], null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(folder, null));
		Assert.That(editor.Title, Is.EqualTo("New Sequence"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("NEW_SEQUENCE"));
		Assert.That(editor._CacheBox.Text, Is.EqualTo("20"));

		editor._NameBox.Text = s.ToLowerInvariant();
		editor._IncrementBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("Increment is no whole number."));
		Assert.That(dialog._CanAccept, Is.False);
		editor._IncrementBox.Text = "5";
		editor._MaxBox.Text = "1000";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE SEQUENCE " + _User + "." + s + "\n    INCREMENT BY 5\n    MAXVALUE 1000" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(s));

		editor._RestartBox.Text = "2000";
		Assert.That(editor.Error, Does.Contain("restart"));
		editor._RestartBox.Text = "50";
		editor._CycleBox.Checked = true;
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(_Wait(OracleSequenceDefinition.LoadAsync(schema.Catalog, _User, s))!.Cycle, Is.True);
	}


	/// <summary>Tests creating a view with the editor and changing it; a change that fails because of a missing table leaves the
	///          view as it was, and the editor still offers the change.</summary>
	[Test]
	public void ViewEditor_NewAndChange()
	{
		OracleSchemaItem schema = _Open();
		string v = _Prefix + "_V2";
		_Drops.Insert(0, "DROP VIEW " + v);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Views");
		CatalogCommandContext context = new(folder, null);

		using _ViewEditor editor = new(schema.Catalog, _User, folder, [], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		editor._NameBox.Text = v;
		editor._QueryBox.Text = "SELECT id FROM " + _Prefix + "_T";
		editor._ReadOnlyBox.Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE OR REPLACE VIEW " + _User + "." + v + " AS\nSELECT id FROM " + _Prefix + "_T\nWITH READ ONLY" }));
		editor._CheckOptionBox.Checked = true;
		Assert.That(editor.Error, Does.Contain("read-only"));
		editor._CheckOptionBox.Checked = false;
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._QueryBox.Text = "SELECT nope FROM " + _Prefix + "_MISSING";
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);
		Assert.That(editor.GetStatements(), Has.Count.EqualTo(1));
		Assert.That(_Wait(OracleViewDefinition.LoadAsync(schema.Catalog, _User, v))!.Query, Is.EqualTo("SELECT id FROM " + _Prefix + "_T"));
	}


	/// <summary>Tests creating a trigger on a table and on a view with the editor.</summary>
	[Test]
	public void TriggerEditor_NewAndChange()
	{
		OracleSchemaItem schema = _Open();
		OracleTableItem table = (OracleTableItem) _Child(_Child(schema, "Tables"), _Prefix + "_T");
		CatalogFolder folder = (CatalogFolder) _Child(table, "Triggers");
		CatalogCommandContext context = new(folder, null);

		using _TriggerEditor editor = new(schema.Catalog, _User, table.Name, false, folder, [_Prefix + "_G"], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "BEFORE", "AFTER" }));
		editor._NameBox.Text = _Prefix + "_G2";
		editor._UpdateBox.Checked = true;
		editor._ColumnsBox.Text = "a";
		Assert.That(editor.GetStatements().Single(), Does.StartWith("CREATE OR REPLACE TRIGGER " + _User + "." + _Prefix + "_G2\nBEFORE INSERT OR UPDATE OF A ON "));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		editor._EnabledBox.Checked = false;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TRIGGER " + _User + "." + _Prefix + "_G2 DISABLE" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);

		using _TriggerEditor onView = new(schema.Catalog, _User, _Prefix + "_V", true, null, [], null, context);
		Assert.That(onView._TimingBox.Items.Cast<string>(), Is.EqualTo(new[] { "INSTEAD OF" }));
		Assert.That(onView.Error, Is.Null);
	}


	/// <summary>Tests the source editor with a new package: the name of the statement, the body, compilation errors and the read
	///          again unit.</summary>
	[Test]
	public void SourceEditor_Package()
	{
		OracleSchemaItem schema = _Open();
		string k = _Prefix + "_K";
		_Drops.Insert(0, "DROP PACKAGE " + k);
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Packages");
		CatalogCommandContext context = new(folder, null);

		using _SourceEditor editor = new(schema.Catalog, "PACKAGE", _User, folder, [], null, context);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That(editor.Title, Is.EqualTo("New Package"));
		Assert.That(editor.Pages, Has.Count.EqualTo(2));
		editor._SourceBox.Text = "CREATE OR REPLACE PACKAGE " + _User + "." + k + " IS\n  FUNCTION f RETURN NUMBER;\nEND;";
		Assert.That(editor.Error, Does.Contain("PACKAGE BODY"));
		editor._BodyBox!.Text = "CREATE OR REPLACE PACKAGE BODY " + _User + "." + k + " IS\n  FUNCTION f RETURN NUMBER IS BEGIN RETURN nope; END;\nEND;";
		Assert.That(editor.Error, Is.Null);
		Assert.That(_Wait(dialog._ApplyForTest()), Is.False);

		editor._BodyBox.Text = editor._BodyBox.Text.Replace("nope", "1");
		Assert.That(editor.GetStatements(), Has.Count.EqualTo(1));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo(k));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the table editor: a new table, a UNIQUE constraint on a renamed column, and the rows and pages that the
	///          commands of columns and constraints select.</summary>
	[Test]
	public void TableEditor_NewAndChange()
	{
		OracleSchemaItem schema = _Open();
		string t = _Prefix + "_T3";
		_Drops.Insert(0, "DROP TABLE " + t + " PURGE");
		CatalogFolder folder = (CatalogFolder) _Child(schema, "Tables");
		CatalogCommandContext context = new(folder, null);

		using _TableEditor editor = new(schema.Catalog, _User, folder, [], null);
		using CatalogObjectDialog dialog = new(editor, context);
		Assert.That((editor.Title, editor._NameBox.Text, editor._ColumnGrid.Rows.Count), Is.EqualTo(("New Table", "NEW_TABLE", 1)));
		Assert.That(editor._ColumnGrid.Rows[0].Cells[2].Value, Is.True);

		editor._NameBox.Text = t;
		editor._AddColumn(new OracleColumnDefinition("A", "VARCHAR2(10)"));
		editor._CommentBox.Text = "test";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"CREATE TABLE " + _User + "." + t + "\n(\n    ID NUMBER(10) NOT NULL,\n    A VARCHAR2(10),\n    PRIMARY KEY (ID)\n)",
			"COMMENT ON TABLE " + _User + "." + t + " IS 'test'"
		}));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);

		string pk = _Wait(OracleTableDefinition.LoadAsync(schema.Catalog, _User, t))!.PrimaryKey!.OriginalName!;
		editor._ColumnGrid.Rows[1].Cells[0].Value = "B";
		editor._AddConstraint(new OracleUniqueConstraint(["A"]));
		Assert.That(editor.Error, Does.Contain("column A"));
		editor._ConstraintGrid.Rows[0].Cells[2].Value = "b";
		editor._KeyNameBox.Text = t + "_PK";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[]
		{
			"ALTER TABLE " + _User + "." + t + " RENAME COLUMN A TO B",
			"ALTER TABLE " + _User + "." + t + " RENAME CONSTRAINT " + pk + " TO " + t + "_PK",
			"ALTER TABLE " + _User + "." + t + " ADD UNIQUE (B)"
		}));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		OracleTableDefinition l = _Wait(OracleTableDefinition.LoadAsync(schema.Catalog, _User, t))!;
		Assert.That((l.Columns[1].Name, l.Uniques.Single().Columns.Single(), l.PrimaryKey!.Name), Is.EqualTo(("B", "B", t + "_PK")));

		using _TableEditor column = new(schema.Catalog, _User, folder, [], l, column: "B");
		Assert.That((column._SelectedRow?.Index, column._GetPage("B", false, null, null)), Is.EqualTo(((int?) 1, _TableEditor._PAGE_COLUMNS)));
		using _TableEditor key = new(schema.Catalog, _User, folder, [], l, constraint: t + "_PK");
		Assert.That((key._SelectedRow?.DataGridView, key._GetPage(null, false, t + "_PK", null)), Is.EqualTo((key._ColumnGrid, _TableEditor._PAGE_COLUMNS)));
		using _TableEditor unique = new(schema.Catalog, _User, folder, [], l, constraint: l.Uniques[0].OriginalName);
		Assert.That(unique._GetPage(null, false, l.Uniques[0].OriginalName, null), Is.EqualTo(_TableEditor._PAGE_CONSTRAINTS));
		using _TableEditor fk = new(schema.Catalog, _User, folder, [], l, newConstraint: CatalogConstraintType.FOREIGN_KEY);
		Assert.That((fk._KeyGrid.Rows.Count, fk._GetPage(null, false, null, CatalogConstraintType.FOREIGN_KEY)), Is.EqualTo((1, _TableEditor._PAGE_KEYS)));
		Assert.That(fk.Error, Does.Contain("at least one column"));
		using _TableEditor added = new(schema.Catalog, _User, folder, [], l, newColumn: true);
		Assert.That(added.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE " + _User + "." + t + " ADD (COLUMN1 VARCHAR2(100))" }));
	}


	/// <summary>Tests the fields with auto completion: the prefixes of the trigger, index, synonym and table editors.</summary>
	[Test]
	public void ObjectEditors_CompletionFields()
	{
		OracleSchemaItem schema = _Open();
		string t = _User + "." + _Prefix + "_T";
		CatalogCommandContext context = new(schema, null);

		using _TriggerEditor trigger = new(schema.Catalog, _User, _Prefix + "_T", false, null, [], null, context);
		Assert.That(trigger._ColumnsBox, Is.InstanceOf<SqlTextField>());
		Assert.That(((SqlEditor) trigger._ColumnsBox).CompletionPrefix, Is.EqualTo("SELECT * FROM " + t + " WHERE "));

		using _SynonymEditor synonym = new(schema.Catalog, _User, null, [], null, context);
		synonym._TargetOwnerBox.Text = "hr";
		Assert.That(((SqlEditor) synonym._TargetBox).CompletionPrefix, Is.EqualTo("SELECT * FROM hr."));

		using _IndexEditor index = new(schema.Catalog, _User, _Prefix + "_T", null, [], null, context);
		Assert.That(((DataGridViewSqlColumn) index._ColumnGrid.Columns[0]).CompletionPrefix!(index._ColumnGrid.Rows[index._ColumnGrid.Rows.Add(string.Empty, false)]), Is.EqualTo("SELECT * FROM " + t + " WHERE "));

		using _TableEditor table = new(schema.Catalog, _User, null, [], null, context: context);
		table._NameBox.Text = "\"new t\"";
		table._AddColumn(new OracleColumnDefinition("Qty", "NUMBER"));
		DataGridViewSqlColumn definition = (DataGridViewSqlColumn) table._ConstraintGrid.Columns[2];
		Assert.That(definition.CompletionPrefix!(table._ColumnGrid.Rows[0]),
					Is.EqualTo("WITH \"new t\" AS (SELECT NULL AS ID, NULL AS \"Qty\" FROM DUAL) SELECT * FROM \"new t\" WHERE "));
		Assert.That(((DataGridViewSqlColumn) table._ColumnGrid.Columns[1]).CompletionPrefix!(table._ColumnGrid.Rows[0]), Is.EqualTo("CREATE TABLE T (C "));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR5                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the commands of users, roles, profiles, tablespaces, object privileges and the grant wizard.</summary>
	[Test]
	public void SecurityEditors_Commands()
	{
		_OpenAdmin();
		string u = _Prefix + "_U";
		_Drops.Add("DROP USER " + u + " CASCADE");
		_Execute("CREATE USER " + u + " IDENTIFIED BY \"Pw_12345\"", "CREATE TABLE " + u + ".T (id NUMBER)", "CREATE SEQUENCE " + u + ".S");

		foreach((CatalogKind kind, string key) in new[] { (CatalogKind.User, "user"), (CatalogKind.Role, "role"), (OracleKinds.Profile, "profile"), (OracleKinds.Tablespace, "tablespace") })
		{
			CatalogFolder folder = _ServerFolder(kind);
			Assert.That(_Keys(folder, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new." + key }), key);
			ICatalogItem first = _Wait(folder.GetChildrenAsync().AsTask()).First();
			Assert.That(_Keys(first, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties." + key }), key);
			Assert.That(_Keys(first, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new." + key }), key);
		}

		ICatalogItem schema = _Child(_Provider!.Catalog.Items[0], u);
		Assert.That(_Keys(schema, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		Assert.That(_Keys(_Child(_Child(schema, "Tables"), "T"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		Assert.That(_Keys(_Child(_Child(schema, "Sequences"), "S"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
		// the schema of the session is never a system schema, so another one is taken when the administrator is SYS
		Assert.That(_Keys(_Child(_Provider.Catalog.Items[0], ((_User == "SYS") ? "SYSTEM" : "SYS")), CatalogCommandKind.PRIVILEGES), Is.Empty);
	}


	/// <summary>Tests creating a user with the user editor, with a quota and a role, and changing it.</summary>
	[Test]
	public void UserEditor_NewAndChange()
	{
		_OpenAdmin();
		string u = _Prefix + "_U";
		_Drops.Add("DROP USER " + u + " CASCADE");
		CatalogFolder folder = _ServerFolder(CatalogKind.User);
		_SecurityLists lists = _Wait(_SecurityLists._LoadAsync(_Provider!.Catalog, CancellationToken.None));

		using _UserEditor editor = new(_Provider.Catalog, folder, [], lists, null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(folder, null));
		Assert.That(editor.Title, Is.EqualTo("New User"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("NEW_USER"));

		editor._NameBox.Text = u;
		editor._PasswordBox.Text = "Pw_12345";
		editor._ConfirmBox.Text = "Pw_1234";
		Assert.That(editor.Error, Is.EqualTo("The passwords do not match."));
		editor._ConfirmBox.Text = "Pw_12345";
		editor._QuotasGrid.Rows.Add("USERS", "10M");
		editor._GrantsPages._RolesGrid.Rows.Add("CONNECT", false, true);
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements()[0], Does.StartWith("CREATE USER " + u + "\n    IDENTIFIED BY \"Pw_12345\"").And.Contain("\n    QUOTA 10M ON USERS"));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._LockedBox.Checked = true;
		editor._QuotasGrid.Rows[0].Cells[1].Value = "UNLIMITED";
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER USER " + u + "\n    QUOTA UNLIMITED ON USERS\n    ACCOUNT LOCK" }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		OracleUserDefinition user = _Wait(OracleUserDefinition.LoadAsync(_Provider.Catalog, u))!;
		Assert.That(user.Locked, Is.True);
		Assert.That(user.Roles.Select(m => m.Role), Is.EqualTo(new[] { "CONNECT" }));
	}


	/// <summary>Tests the role, profile and tablespace editors.</summary>
	[Test]
	public void SecurityEditors_RoleProfileTablespace()
	{
		_OpenAdmin();
		string r = _Prefix + "_R", p = _Prefix + "_P", t = _Prefix + "_TS";
		_Drops.AddRange(["DROP ROLE " + r, "DROP PROFILE " + p, "DROP TABLESPACE " + t + " INCLUDING CONTENTS AND DATAFILES"]);
		_SecurityLists lists = _Wait(_SecurityLists._LoadAsync(_Provider!.Catalog, CancellationToken.None));

		using _RoleEditor role = new(_Provider.Catalog, _ServerFolder(CatalogKind.Role), [], lists, null);
		using CatalogObjectDialog roleDialog = new(role, new CatalogCommandContext(_ServerFolder(CatalogKind.Role), null));
		role._NameBox.Text = r;
		role._GrantsPages._PrivilegesGrid.Rows.Add("CREATE SESSION", false);
		Assert.That(role.GetStatements(), Is.EqualTo(new[] { "CREATE ROLE " + r, "GRANT CREATE SESSION TO " + r }));
		Assert.That(_Wait(roleDialog._ApplyForTest()), Is.True);

		OracleProfileDefinition template = _Wait(OracleProfileDefinition.CreateAsync(_Provider.Catalog, p));
		using _ProfileEditor profile = new(_Provider.Catalog, _ServerFolder(OracleKinds.Profile), template, null);
		using CatalogObjectDialog profileDialog = new(profile, new CatalogCommandContext(_ServerFolder(OracleKinds.Profile), null));
		DataGridViewRow attempts = profile._PasswordGrid.Rows.Cast<DataGridViewRow>().Single(m => (m.Cells[0].Value as string) == "FAILED_LOGIN_ATTEMPTS");
		attempts.Cells[1].Value = "x";
		Assert.That(profile.Error, Does.Contain("FAILED_LOGIN_ATTEMPTS"));
		attempts.Cells[1].Value = "5";
		Assert.That(profile.GetStatements(), Is.EqualTo(new[] { "CREATE PROFILE " + p + " LIMIT\n    FAILED_LOGIN_ATTEMPTS 5" }));
		Assert.That(_Wait(profileDialog._ApplyForTest()), Is.True);

		OracleTablespaceDefinition ts = _Wait(OracleTablespaceDefinition.CreateAsync(_Provider.Catalog, t));
		using _TablespaceEditor tablespace = new(_Provider.Catalog, _ServerFolder(OracleKinds.Tablespace), ts, null);
		using CatalogObjectDialog tablespaceDialog = new(tablespace, new CatalogCommandContext(_ServerFolder(OracleKinds.Tablespace), null));
		Assert.That(tablespace._FilesGrid.Rows.Count, Is.EqualTo(1));
		tablespace._FilesGrid.Rows[0].Cells[1].Value = "10M";
		tablespace._FilesGrid.Rows[0].Cells[3].Value = "1M";
		tablespace._FilesGrid.Rows[0].Cells[4].Value = "big";
		Assert.That(tablespace.Error, Is.EqualTo("big is no size such as 100M or 2G."));
		tablespace._FilesGrid.Rows[0].Cells[4].Value = "100M";
		Assert.That(tablespace.Error, Is.Null);
		Assert.That(_Wait(tablespaceDialog._ApplyForTest()), Is.True);
		tablespace._StatusBox.SelectedIndex = 2;
		Assert.That(tablespace.GetStatements(), Is.EqualTo(new[] { "ALTER TABLESPACE " + t + " READ ONLY" }));
		Assert.That(tablespace._ContentsBox.Enabled, Is.False);
	}


	/// <summary>Tests the editor of object privileges and the grant wizard.</summary>
	[Test]
	public void SecurityEditors_Privileges()
	{
		_OpenAdmin();
		string u = _Prefix + "_U", g = _Prefix + "_G";
		_Drops.AddRange(["DROP USER " + u + " CASCADE", "DROP ROLE " + g]);
		_Execute("CREATE USER " + u + " IDENTIFIED BY \"Pw_12345\"", "CREATE ROLE " + g, "CREATE TABLE " + u + ".T (id NUMBER)", "CREATE SEQUENCE " + u + ".S");
		ICatalogItem schema = _Child(_Provider!.Catalog.Items[0], u);

		OracleObjectPrivileges original = _Wait(OracleObjectPrivileges.LoadAsync(_Provider.Catalog, u, "T", OracleObjectPrivileges.TABLE));
		using _ObjectPrivilegesEditor privileges = new(_Provider.Catalog, [u, g], original);
		Assert.That(privileges._GrantGrid.Rows.Count, Is.EqualTo(0));
		// before the editor is put into the dialog: PerformClick() does nothing in a form that is not shown
		privileges._AddButton.PerformClick();
		using CatalogObjectDialog privilegesDialog = new(privileges, new CatalogCommandContext(schema, null));
		privileges._GrantGrid.Rows[0].Cells[0].Value = g;
		Assert.That(privileges.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON " + u + ".T TO " + g }));
		Assert.That(_Wait(privilegesDialog._ApplyForTest()), Is.True);
		Assert.That(privileges.GetStatements(), Is.Empty);
		Assert.That(privileges.GetResult().Changed, Is.False);

		OracleGrantWizard wizard = _Wait(OracleGrantWizard.LoadAsync(_Provider.Catalog, u));
		using _GrantWizardEditor editor = new(_Provider.Catalog, wizard, [u, g], OracleObjectPrivileges.SEQUENCE);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(schema, null));
		Assert.That(editor._Objects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => m.Cells[2].Value), Is.EqualTo(new[] { "S" }));
		Assert.That(editor._Grantees.Items.Cast<string>(), Does.Not.Contain(u));
		Assert.That(editor._GetPrivilegeBox("EXECUTE").Enabled, Is.False);
		editor._Grantees.SetItemChecked(editor._Grantees.Items.IndexOf(g), true);
		editor._GetPrivilegeBox("SELECT").Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON " + u + ".S TO " + g }));
		Assert.That(_Wait(dialog._ApplyForTest()), Is.True);
		Assert.That(editor._AppliedCount, Is.EqualTo(1));

		editor._Action.SelectedIndex = 1;
		editor._Objects.Rows.Cast<DataGridViewRow>().Single(m => (m.Cells[2].Value as string) == "T").Cells[0].Value = true;
		Assert.That(editor.GetStatements(), Is.EquivalentTo(new[] { "REVOKE SELECT ON " + u + ".T FROM " + g, "REVOKE SELECT ON " + u + ".S FROM " + g }));
	}
}
